# UI and preset performance audit — 2026-11-03

Code findings and fixes; no in-game profiler capture was taken. The fixes remove identifiable work and a pixel-alignment transition, but do not establish measured FPS gains or prove that every reported hitch has the same cause.

| Area | Identified path | Change |
| --- | --- | --- |
| Pixel Perfect | MainWindow.Moving/Update disabled pixelPerfect during movement and restored it after 0.25 s, changing text alignment and invalidating canvas geometry again | Keep the user's pixelPerfect setting stable; align window dragging to physical screen pixels at fractional scale |
| Preset load | MainWindow.LoadPreset serialized the scene objects through WritePreset, then read those objects again; ObjectModule.ReadObject refreshed the object list per object | Plugin.LoadLook takes a globals-only snapshot for filters and reads only global sections. No object enumeration, BeginRead or ReadObject on this path; scene save/load/import retain full object handling |
| Preset page | Clicking a preset recreated the list, and Enabled changes could trigger another complete cache drop next Update | Refresh selected row/name in place; invalidate only pages containing changed modules |
| Lights/probes tab | Object-list version changes dropped all cached pages | Invalidate only pages containing that object module |
| Tab/layout changes | Global Canvas.ForceUpdateCanvases flushed unrelated canvases; page layout ran before window dimensions were applied | Size window first, rebuild only page layout; restore scroll after layout |
| Icons, color wheels/curves | Dimension-change notifications could retessellate an unchanged graphic | Skip redraw when dimensions and canvas scale match; explicit value/color redraw remains |
| Cubemap/file gallery | Thumbnail queue consumed up to 12 ms before yielding | Start more thumbnail loads only within a 2 ms budget. A single synchronous image decode can still exceed this budget |
| Anti-aliasing tab (earlier fix in this working tree) | UI Notice queried VR detection during UI refresh | Notice reads fallback state computed by Apply |
| Switches (earlier fix in this working tree) | Unchanged states wrote UI properties during polling | Cache displayed state |

Validation: HS2 Release build succeeded with 0 errors and 13 pre-existing warnings; git diff --check passed. Seven standalone checks run against the actual Preset.cs and GraphicsPresets.cs cover globals-only snapshots, filters, object preservation, read-state cleanup, normal scene read/write, and imported object rekeying. Unity/module dependencies are stubbed, so these checks do not validate rendering or effect application.

Pending Studio validation: compare idle/scroll/drag at Pixel Perfect on/off and fractional UI scales; switch presets in a scene with many lights/probes; revisit cached tabs; change AA modes; open cubemap gallery with cold and warm thumbnails. Verify layout/selection and scene save/load/import. Shader compilation, texture decode and effect reallocation on preset changes remain possible sources of hitches and require a runtime profile before further changes.

## Follow-up: idle jitter below 100% scale

The user still observed jitter at rest, especially below 100% UI scale. The first fix was insufficient. Added StableText for both Kit labels/input text and Paint labels: preferred height is measured using the same unrounded width as text rendering; pixel-perfect mesh translation is calculated from the unrounded glyph origin, with a 0.001-screen-pixel tolerance at rounding ties. This keeps pixel-perfect enabled and preserves fractional UI scale. It does not modify RectTransforms during rendering. The custom mesh adjustment runs only for pixel-perfect overlay canvases.

Reference: [Unity uGUI Text implementation](https://github.com/Unity-Technologies/uGUI/blob/main/com.unity.ugui/Runtime/UGUI/UI/Core/Text.cs), preferredHeight vs OnPopulateMesh. This identifies an inconsistent measurement path and a rounding boundary to stabilize; it is not runtime confirmation of the user's exact cause. Release build passes. Studio verification at the user's scale is still needed, including wrapped notices, input fields, and idle/scroll behavior.

## Follow-up: selecting a light

Selecting a list item previously marked the object-list version changed, rebuilt all cached UI pages, and left the module dirty after pulling the selected object's parameters. That could cause an unnecessary Push of light, shadow, cookie and volumetric settings. Studio selection also refreshed the entire scene light list even if the selected light was already known.

Selection now preserves the previous Dirty state while pulling, ignores repeated selection, and does not invalidate list structure. The UI updates the selected row, controls and list scroll in place. Only opening a collapsed folder requires rebuilding the affected module page. Studio auto-navigation requests the target cached tab instead of dropping all pages; unknown lights still trigger a scene refresh. Existing pending module work is preserved.

Validation: Release build 0 errors / 13 existing warnings; 6 regression checks against production ObjectModule.cs with minimal Unity/module stubs pass (`dotnet run --project tools/object-selection-regression/SelectionRegression.csproj -c Release`). Checks cover selection read/dirty state, repeat selection, switching/clearing, pending work, and structural invalidation. No in-game timing capture; the reported 1–2 seconds cannot yet be attributed wholly to these paths. Validate selecting across light types, collapsed folders, Studio sync and subsequent parameter edits.

## 2026-11-04: stale object rows and frame jitter

The reported ObjectOn ArgumentOutOfRangeException occurs when BuildObjectList's first refresher changes the object list and schedules page invalidation, but subsequent switch refreshers still run with indices captured from the previous list. All row reads, writes and selections now check the captured list version; old rows also stop selection/scroll updates. This prevents an in-range stale index from toggling a different light after a reorder. ObjectModule additionally handles negative, removed and dead-object indices safely for name/on getters and on setters.

Added three regression checks for stale reads, ignored stale writes, and replacement-list invalidation (9 checks total). Release build passes with 0 errors and 13 existing warnings.

The user confirmed text jitter resolved but occasional frame jitter remains. StableImage now remaps rectangular background/border mesh bounds to screen pixels using the same stable rounding as StableText, without changing layout transforms. Covers Kit.Box, Kit.Ring and the resize marker; textured previews retain their original rendering. This is a targeted correction of the remaining pixel-rounding path, not a runtime confirmation that frame jitter is eliminated. Verify stationary UI below 100% scale, rounded borders, resizing and list changes in Studio.

## 2026-11-04: camera FOV follows game/scene

CameraRendering held an independent default Fov=23 and never pulled the current host FOV. SetFov/preset loads and camera changes could replay this stale value. The FOV slider is now always visible and reads Studio.CameraControl.fieldOfView when active, otherwise Camera.fieldOfView. UI edits write once through the existing host camera setter. Reads preserve module Dirty state and do not schedule a write. A camera replacement or look reset cancels pending FOV edits.

Fov is an editable Mirror: scene/default/preset Graphics payloads no longer reset, serialize or apply it, including legacy SetFov/Fov entries. The host scene camera is authoritative; Graphics look presets no longer transfer FOV. The old Set Field of View switch was removed. Studio's own scene/camera saving stores camera edits. This also avoids applying an old camera's FOV to a newly active camera.

Validation: Release build and 10 parser/filter regression checks (including mirror FOV compatibility) pass. Unity camera behavior still needs an in-game check: load scenes with different FOV, use Studio camera controls/saved cameras, edit the Graphics FOV slider, and switch presets without changing the view.
