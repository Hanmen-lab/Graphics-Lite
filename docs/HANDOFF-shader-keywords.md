# Handoff: shader keyword limit and remaining work (HS2PostProcessing)

Tasks 1–3 are the shader keyword limit, tasks 4–8 are everything else that's left. Do them in order.

Repo: `itsnttt/HS2PostProcessing` (branch `main`). It is a BepInEx plugin for Honey Select 2 Studio
(Unity **2018.4.11**). It replaces the old "Graphics" mod with its own copy of Post Processing v2
**3.0.3**, ported into the namespace `HS2PostProcessing.Rendering`. The game's own PPv2 (~2.1) is
`UnityEngine.Rendering.PostProcessing` and stays loaded beside it.

## Rules for this repo

- **Never** add a `Co-Authored-By: Claude` line to commits. The owner removes it every time.
- Never use numpad keys as hotkeys or defaults.
- Never rename a module `Id` or param key once it has shipped; saved scenes and presets use them.
- `src/HS2PostProcessing/Diag.cs` and any line marked `DIAG` are a local test harness. If they show
  up, don't commit them.
- The sandbox cannot run the game or Unity. Only the owner can test in Studio, so say exactly what
  needs checking in game.

## Already fixed (commit 9681125), for context only

Colour grading looked wrong (ACES too dark and over-saturated). The cause was that
`unity/PPSBundle` (the Unity project that builds `Resources/pps303.unity3d`) was set to **Gamma**
colour space. PPv2 3.x takes `UNITY_COLORSPACE_GAMMA` from the project setting at compile time, so
the uber/DoF/AO shaders had the gamma branch baked in. The project is now **Linear**, and
`BuildBundle` uses `ForceRebuildAssetBundle`. With identical settings, our output now matches the
game's own PPv2 exactly. **Keep that project Linear.**

## The problem to fix

Unity 2018 has a hard limit of **256 global shader keywords**. A shader claims a slot for each keyword
it *declares* as soon as it **loads**, whether or not the keyword is ever switched on. When the table
is full, Unity logs:

```
Maximum number (256) of shader keywords exceeded, keyword X will be ignored.
```

When that happens, every `EnableKeyword("X")` does nothing and the shader renders its keyword-less
variant. Whoever loads last loses. The game, its mods and character/map content already use most of
the 256.

How the plugin handles this today: `Core/Bundles.cs` has `PreloadShaders()`, called from
`Plugin.cs` before `new RenderContext`. It loads the bundles in the `Early` list at startup so their
keywords get slots first:

```csharp
private static readonly string[] Early =
{
    "sss", "profile.unity3d",
    "hssss-pass.unity3d", "hssss-deferred.unity3d", "hssss-deferredstandard.unity3d",
    "hanmendeferred.unity3d", "ngss.unity3d", "ngssdeferred.unity3d",
};
```

A past attempt to preload **every** bundle stole keywords from hair and emission shaders, so it was
reverted. Preloading is a trade-off, not a free fix.

### Measured on the owner's test scene (Halloween scene, both plugins)

Keywords dropped in a run with **this plugin**:

```
BEAUTIFY_ANAMORPHIC_FLARES_USE_DEPTH BEAUTIFY_BLOOM BEAUTIFY_BLOOM_USE_DEPTH BEAUTIFY_DIRT
FFX_FSR3UPSCALER_OPTION_APPLY_SHARPENING FFX_FSR3UPSCALER_OPTION_HDR_COLOR_INPUT
FFX_FSR3UPSCALER_OPTION_INVERTED_DEPTH FFX_FSR3UPSCALER_OPTION_LOW_RESOLUTION_MOTION_VECTORS
HEIGHT_FOG NOISE MULTI_TERRAIN_DECAL UNITY_FSR_TEXTURE2D_X_ARRAY USE_BG_LUT
VL_AREA_DISC VL_AREA_RECT VL_BLUENOISE VL_CAST_DIRECT_LIGHT_ADDITIVE VL_CAST_DIRECT_LIGHT_BLEND
VL_NOISE VL_PHYSICAL_ATTEN VL_POINT VL_SHADOWS VL_SHADOWS_CUBEMAP VL_SHADOWS_TRANSLUCENCY
VL_SPOT VL_SPOT_COOKIE _FLIPBOOKBLENDING_OFF _LIGHTMAPPING_STATIC_LIGHTMAPS _RIM_ON
```

The old **Graphics** mod drops the same BEAUTIFY_* and VL_* keywords. It *also* drops the game
material keywords that this plugin keeps: `_EMISSIONMAP _DETAIL_ON _PARALLAX_ON _DETAILMODE_MULX2
_UVSEC_UV0 _RIMTEXUV_UV0 _LIGHTMAPPING_NONE/REALTIME`, plus the NGSS ones (`NGSS_FAST_BLUR
NGSS_USE_DITHERING NGSS_DEFERRED_OPTIMIZATION`). So in materials, ours is the more correct render.
Do **not** try to copy Graphics' losses.

### Where these keywords come from

| Keywords | Bundle (in `src/HS2PostProcessing/Resources/Graphics/`) | Code |
|---|---|---|
| `VL_*` | `volumetriclights2.unity3d` | `Effects/VolumetricLights2/` (`VLResources.cs`, `VolumetricLight.ShaderParams.cs`) |
| `HEIGHT_FOG`, `NOISE` | `ultrafog.unity3d` (`ScreenSpaceHeightFog.shader`); `HEIGHT_FOG` is also used by `volumetrics.unity3d` | `Modules/AtmosphericFog.cs`, `Effects/VolumetricLights/VolumetricLight.cs` |
| `BEAUTIFY_*` | `beautifybloom.unity3d` | `Modules/Bloom.cs` (`sheet.EnableKeyword("BEAUTIFY_BLOOM")` etc.) |
| `FFX_FSR3UPSCALER_OPTION_*` | `pps303.unity3d` (`unity/PPSBundle/Assets/FSR/*.compute`) | FSR3 code in `PostProcessing/Runtime/Effects/Upscaling*` / `FidelityFX/` |

The `*.unity3d` files under `Resources/Graphics/` are **prebuilt** bundles copied from Graphics. Their
shader sources are **not** in this repo; they live on the owner's machine. Only `pps303.unity3d` is
built here (`unity/PPSBundle`, Unity 2018.4.11f1, `Assets/Editor/BuildBundle.cs`).

## Tasks

### 1. Height fog (do this first; code only)

Height fog is the one feature where we lose a keyword Graphics keeps, and the owner's scene uses it.

- Add `"ultrafog.unity3d"` to `Bundles.Early` so `HEIGHT_FOG` and `NOISE` are registered at startup.
  Keep the comment style of that list (one short comment per group).
- Check whether `volumetrics.unity3d` (VolumetricLight v1) needs to be early too for its `HEIGHT_FOG`.
  It is the same keyword name, so registering it once is enough.
- That costs 2 slots, which will come from whatever loads last; today that is game content such as
  `_RIM_ON`, which is already lost. Say so in the commit message.

### 2. Stop wasting slots on FSR3 options (pps303 bundle, needs a local Unity rebuild)

Unity 2018 compute shaders cannot use keywords (they arrived in 2020.1), and the FSR code already
hard-defines what it needs in `unity/PPSBundle/Assets/FSR/ffx_fsr_unity_common.cginc`
(`LOW_RESOLUTION_MOTION_VECTORS`, `HDR_COLOR_INPUT`). Still:

- Find where the C# side enables `FFX_FSR3UPSCALER_OPTION_*` / `UNITY_FSR_TEXTURE2D_X_ARRAY` as
  keywords (global or command-buffer `EnableShaderKeyword`). Remove those calls if they have no effect
  on 2018, or replace them with defines/uniforms.
- Remove the `#pragma multi_compile` lines for options that are constant for HS2 from the `.compute`
  files, and hard-define the values instead. Keep a comment saying why (the 256 limit and no compute
  keywords in 2018).
- Rebuilding `pps303.unity3d` needs the owner's Unity 2018.4.11 (command in `BuildBundle.cs`). List
  the exact command for the owner to run, and don't commit a stale bundle.

### 3. Volumetric lights and Beautify bloom (bigger; needs shader sources from the owner)

Both are broken in Graphics and in ours, so they currently render their default variant. The fix is to
cut their keyword usage so they fit:

- Replace `multi_compile`/`shader_feature` keywords that are per-material choices with
  **float uniforms and dynamic branches** (`UNITY_BRANCH if (_VlSpot > 0.5)`) or with separate passes.
  Then update the C# so it sets the uniform instead of calling `EnableKeyword`
  (`VolumetricLight.ShaderParams.cs` and `Bloom.cs`).
- The C# changes can be prepared here, but the shaders and bundles must be rebuilt by the owner. Ask
  the owner for the shader sources (`VolumetricLights2` by Kronnect, `BeautifyPPS` bloom), or write a
  patch file plus clear rebuild steps.
- Keep C# and shader changes in sync: a C# change that sets a uniform the old bundle doesn't read
  breaks the effect. Gate on the new bundle, or ship both together.

### How to check (owner, in Studio)

Load the test scene, then search `BepInEx/LogOutput.log` for `will be ignored`. Success means
`HEIGHT_FOG`/`NOISE` (task 1), the `FFX_*` ones (task 2) and the `VL_*`/`BEAUTIFY_*` ones (task 3)
are gone from that list, and the game material keywords (`_EMISSIONMAP`, `_DETAIL_ON`,
`_PARALLAX_ON`, hair) are still *not* in it.

## Remaining work after the keyword tasks

Every feature from the Graphics UI spec (`design/playground/spec.js`, 57 modules) has a module in
`src/HS2PostProcessing/Modules/`, except **SSGI, which the owner dropped on purpose; don't port
it**. What's left is bugs, checks and cleanup. Work through them in this order. Each needs an
in-game check by the owner, so end each one with exactly what to look at.

### 4. Blood decals missing on face/chest

- Symptom: on the Halloween test scene, the blood decal items (`Decal Blood Smallsplatter 02`,
  `Decal Blood Fingerprints 02`, `Decal Cracks Concrete Big 05` in the Studio workspace) don't show on
  the character's face and chest. With Graphics they do.
- Lead: a log of the camera's components on that scene showed
  `Knife.DeferredDecals.DeferredDecalsSystem enabled=False`. Find out why the system is disabled:
  the module's Enabled default, the Graphics scene import (`Core/GraphicsImport.cs` → DeferredDecals
  section), or the component being disabled when the camera changes.
- Code: `Modules/DeferredDecals.cs`. The compat assembly `src/HS2Graphics/` (assembly name
  `HS2Graphics`, namespace `Knife.DeferredDecals`) exists because the decal mod's prefabs bind their
  scripts by assembly + namespace + class. Don't rename anything there.
- Also check the exclusion mask (`CustomDecalExclusionMaskRenderer.cs`): character renderers may be
  masked out, which would hide decals on skin specifically.

### 5. Chromatic aberration strength vs Graphics

- Ours looks different in strength from Graphics with the same scene value. Compare
  `Modules/Lens.cs` (`class ChromaticAberration`, Id `ChromaticAberration`) and its import in
  `Core/GraphicsImport.cs` (section `ChromaticAberration`, spectral LUT index → `Spectra`) with
  how Graphics/the game's PPv2 apply `intensity`. Possible causes: a different scale or remap, the
  spectral LUT texture, or the 3.0.3 uber's `DISTORT`/`CHROMATIC_ABERRATION_LOW` path (fast mode)
  being chosen where Graphics used the full one.

### 6. Performance

- Test scene at 2560x1440: ours 67.7 ms/frame, Graphics 66.2 ms. Earlier, with the plugin window
  open, it was ~86 ms, so the uGUI window costs a lot. Profile what the window rebuilds every frame
  (`UI/`), and check module `Update()` loops that run every frame even when nothing changed.

### 7. Screenshot engine, FSR3 captures, and the FSR3 image itself

- `Capture/` (CaptureEngine, ScreencapHooks, LoadingOverlay) and `Modules/Screenshot.cs` were
  ported but have barely been tested in game. That covers warm-up renders, Hi-Res toggles, CTAA
  supersampling, video sub-passes and the alpha/character mask. Add nothing new here; write a short
  test checklist for the owner.
- FSR3 capture path (`tools/patches/fsr3b-capture.diff`): when a render has a `targetTexture` it
  falls back to SMAA. Not verified in game yet.
- The owner still has to judge FSR3's own image quality.

### 8. Cleanup before release

- Remove `src/HS2PostProcessing/Diag.cs` and the `DIAG` lines in `Plugin.cs`,
  `HS2PostProcessing.csproj` and `Core/SceneData.cs`. They are local-only; check they are not in
  the GitHub copy at all.
- Remove `docs/HANDOFF-shader-keywords.md` (this file) once its tasks are done, or move what's
  still true into the README.
