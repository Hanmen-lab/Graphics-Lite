# Timeline integration — 2026-11-04

Implemented on the current stable checkout after checkpoint e16a009. UI design: T next to the value. Build/test status below does not constitute in-game validation.

## Using it

1. Install/enable Timeline in Studio and use the new Graphics DLL.
2. Press **T** beside a parameter. In Timeline, the add-property list offers that Graphics property; add the track and keys there. This button selects the property, it does not insert a key automatically.
3. Use **T...** on the effect header for all its eligible parameters, including disabled-mode/advanced/hidden text values. Wheel color and level each have T; the curves panel's T follows its selected curve. Enabled and each object's On/Off also have T.
4. For an object property, select the desired light/probe/volume before pressing T. After track creation, selecting another object does not retarget it.
5. **Settings > Window > Show Timeline Buttons** hides/shows every T and T... button. This preference is saved in the UI config and does not disable existing tracks or playback.
6. Without Timeline the bridge does not call its registration API; T controls are disabled. Main game does not register tracks.

## Data and interpolation

- Registry comes from live Module.AllParams, not from UI drawing/reflection over renderer internals. IDs use `GraphicsStable` owner and `v1.<Module.Id>.<Param.Key>`. Per-object On uses `ObjectOn`. Studio-owned variants have `.studio` suffix.
- Float, opaque HDR RGB color and Vector2/3 parameters interpolate without UI text rounding. Float range limits still apply. Format `0` is not treated as proof that a float represents an integer; downstream modules retain their own sample-count rounding.
- Enum, bool, mask, string/name, curve, file and list selectors hold the left key. Curves store the full point string. File and list selectors store names/paths, not transient dropdown indices. Text/XML escaping is handled by XmlTextWriter.
- Numeric XML is invariant and round-trip precision. Color does not pass through preset RGB hex. Non-finite numeric XML values are rejected.
- Unchanged string/curve values are serialized once per Param revision. Global edits are batched for one Apply per module per Timeline flush, in the plugin's LateUpdate after Timeline's before-interpolation Update. A normal UI Apply may also occur that frame.
- Object tracks batch by module + object key, Pull/Push once per batch, and restore the selected object's display params without changing Selected. Missing targets skip writes with throttled logging; valid bindings are retained because Timeline can delete tracks when integrity returns false. Reading/recording a missing target fails instead of sampling a different selected object.
- Playback stops with the last applied value; there is no automatic restore-to-pre-play snapshot.

## Coverage

The refreshed source catalogue has 1,203 entries: 1,145 candidates, 22 special adapter entries, 35 exclusions and one alias. The bridge's policies cover the declared Param types; the 22 curve/file/list/name/text cases use lossless serialized step values. The expected maximum is 1,167 canonical property types, before scene-object instances and optional module availability. This is a source count, not an observed live registry count; the plugin logs the actual registered target count in Studio.

UI/capture configuration, object rename fields and Color Grading's mixer-channel UI selector are excluded. All nine mixer values remain targets. Sky.AmbientIntensity selects Ambient.Intensity's canonical track. Camera.Fov is included despite being a live mirror.

## Compatibility and limits

- New tracks save/load using these IDs. **Graphics-full's old `Graphics/postFloat`, etc. IDs are not migrated automatically.** A validated mapping/fixture is needed before promising old-track compatibility.
- Lights keyed `studio <id>` use Timeline's OCI ownership; XML reads use the destination OCI's current key, so Timeline's import/copy remapping is respected. Tested via the API contract, not an actual Studio import.
- Map probes, map lights and volumes using hierarchy paths keep those paths. Renaming/reparenting or importing a second copy of that hierarchy is not automatically remapped. Name-based effect references also retain their names.
- Conditional settings remain available but only affect rendering when their engine/mode is active. FocusDistance needs manual focus. FOV writes the live camera; do not simultaneously animate the same camera FOV with a separate competing track. The temporary setup DOF toggle is excluded.
- Switching a texture/cubemap/engine is discrete and avoids repeating the change every frame. This does **not** preload all assets: first-use decode, async sky loading, shader compilation and buffer recreation can still hitch or finish later than the key boundary. Resource-heavy quality parameters are not guaranteed smooth animation.
- Missing optional effects cannot register their models until that effect is installed at startup. No runtime hot-unload/reload of Timeline is supported.

## Validation

- HS2 Release build: 0 errors, 13 existing warnings.
- 31 standalone Timeline checks link production Param, Module, ObjectModule, TimelineValue and TimelineIntegration with minimal Unity/KKAPI/Studio stubs. Cover optional absence, stable model selection, batching, float/vector/HDR color XML, step bool/enum/mask/curve, cache invalidation, immutable object targeting, remapped Studio keys, delayed/missing targets, and stop/scene-change behavior.
- Object selection regression: 9 checks pass. Source inventory regenerated; git diff --check passes.
- Not yet verified in Studio: T layout at small UI scales, saved scene playback, real copy/import, camera ordering/capture, 1/10/100-track frame time or allocations. Compare a light A track while B is selected; save/reload and import it; then test manual DOF, color wheels and a curve/file step track.
