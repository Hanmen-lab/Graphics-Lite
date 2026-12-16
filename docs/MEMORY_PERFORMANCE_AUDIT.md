# Memory and performance audit — 2026-11-04

Static audit of UI/file caches, image loading, sky loading, SSS/SEGI teardown, and sampled CTAA/SSR/FidelityFX resource release paths. This is not a complete proof of all engine/plugin lifetimes. No live allocation/VRAM capture or before/after FPS measurement was taken.

## Confirmed issues corrected

| Area / source | Before | Change |
| --- | --- | --- |
| Core/FileParam.cs, Modules/Bloom.cs, Modules/FrostFx.cs | Static full-resolution texture cache retained every visited path for the session. Bloom/Frost also resolved disk paths in rendering. | Each module owns one TextureSlot; replacing the path or disabling releases its texture. Render uses the already-loaded texture. CPU pixel storage is discarded after upload. Linear/color loads cannot incorrectly share one cache entry. |
| Core/Thumbnails.cs, UI/MainWindow.cs | Unbounded preview cache; CPU pixel copies retained. Conversion exceptions could leave temporary RT active and leak textures. | After gallery close, retain displayed previews plus up to 128 spare cache entries. Discard CPU pixels after PNG encoding. Always restore active RT and release temporary/full/failed-output textures in finally. Disk-cache write failures retain the valid preview. |
| Core/Bundles.cs, Modules/Lights.cs | Failed image decode or file IO could abandon allocated native textures. | Destroy failed images; read file before creating texture; cookie conversion cleans source in finally unless ownership transfers to the result. |
| Effects/Skin/SSS.cs | Cleanup used DestroyImmediate on textures allocated with RenderTexture.GetTemporary. | Return the six owned temporary render textures through ReleaseTemporary, including optional profile textures. |
| Effects/SEGI/SEGI.cs | Cleanup left a HideAndDontSave/DontDestroyOnLoad material alive; partial initialization could dereference a null volume array during cleanup. | Destroy owned material and guard null volume array. Re-enable creates its material again through the existing null check. |
| Modules/Sky.cs | Async cubemap loads discarded after a newer choice used Unload(false), retaining unused assets. A failed old request could clear a newer request's state. | Discarded or invalid-material bundles use Unload(true); stale requests do not clear unrelated pending loads. Recheck current selection before adopting assets. |

## Remaining findings / runtime follow-up

- **High priority — previously used cubemaps:** successful loads still call Unload(false). Switching/hiding drops the old material references without explicitly releasing loaded textures or GroundProjection material clones. There is no controlled ownership teardown here. Unity may reclaim unused bundle assets later, but the code does not guarantee when. Track owned sky resources and consumers before changing this path; indiscriminate unload/destroy can break active background/reflection users.
- **High priority — light cookie cache:** Cookie._cache retains every converted 2D/cubemap cookie indefinitely. A light can keep using a cached texture independently of selection, so ordinary LRU eviction would invalidate live lights. This needs owner/reference tracking across lights and scene destruction, then release unused cookies.
- **Gallery cold-load hitch:** a 2 ms queue budget cannot interrupt a single synchronous full-resolution PNG/JPEG decode, readback or PNG encode. While a gallery remains open, all of its displayed thumbnail objects remain resident; trimming runs when it closes. Disk thumbnails reduce repeat work but do not remove first-use stalls.
- **Sky refresh cost:** Sky.Update invokes DynamicGI.UpdateEnvironment and ReflectionProbes.RenderAll after changes. Scenes with many probes can spike from actual recapture work; no timing profile establishes how much of the user's lag this explains.
- **Other persistent resources:** Bundles intentionally keeps shared shader/texture assets; Kit keeps a small set of generated border sprites; cached UI pages keep their controls. These are retention by design, not automatically a leak. Oklab/probe gizmo materials and static event lifetime deserve teardown review if the plugin/UI can be recreated within a game session.
- **Sampled rendering paths:** CTAA.Release destroys histories/materials; StochasticSsr.Release calls CleanTextures; FSR context/resources contain buffer/pass/RT teardown. Existence of these routines does not prove every mode switch reaches them. Verify with runtime counters before claiming no VRAM retention.

## Validation and practical limits

HS2 Release build: 0 errors, 13 pre-existing warnings. git diff --check passed. Six tests execute the current production TextureSlot implementation against stubbed Unity allocations: same-path reuse, replacing a texture, disabled release, color-space replacement, failed decode cleanup and decoder-exception cleanup. These test ownership logic, not real GPU allocation or Unity rendering.

Suggested Studio measurement: warm up once, then repeat Lens Dirt/Frost swaps and enable/disable 20 times; open/close a large gallery; toggle SSS/SEGI; cycle cubemaps and cookies separately. Compare native Texture/RenderTexture/Material counts and memory after returning to the same scene/settings. Account for Unity's temporary RT pool and driver caches: resident VRAM not immediately dropping is not by itself proof of a leak. Validate rendering after changing/disabling effects before deploying broadly.
