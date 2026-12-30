# Graphics parity: what is left

The effects themselves are all ported (see the README's status). This is the work *around* them that
Graphics had and this plugin does not yet. Graphics' source paths are under `Shared/` in
itsnttt/Graphics-Full. Ordered by how much a Graphics user is likely to miss it.

## To do

### 2.9 scenes: lights turned and volumetrics changed (2026-11-25, 3.0.1)

Three causes, found by reading Graphics 2.9's `SceneController`/`PerLightSettings` against the import;
not yet measured in game on a reporter's scene.

- **Pitch clamped to -90..90.** A light whose Euler pitch was past 90 (a Studio guide at x = 150)
  was clamped to 90 on every read and pushed back, so it pointed elsewhere - native 3.0 saves too.
  `SceneLight.Canonical` now reads such a rotation in its equivalent form (pitch mirrored, yaw and
  roll half a turn on), and the import writes it that way.
- **Volumetric values left out.** The import skipped a 0 or missing volumetric value, so the light
  kept what it already had - on a map that stays loaded, the previous scene's. Graphics wrote all of
  them to every light; the import now writes Graphics' value (0 height scale is 1.0, as Graphics set).
- **The "studio 0" fallback claimed Studio object 0 for map lights** whose light had not appeared
  yet, and the map light never got its record; an area volume's fallback also pointed at the light's
  main volume. The fallback now needs the Studio light to be at the record's path
  (`ObjectModule.FallbackFits`), as Graphics matched dicKey and path first, and an area volume falls
  back to "studio N area".

Full key sweep of the import against Graphics 2.9 (same day): every member of every Graphics
settings class was checked against what the import reads, and every "override off" fallback
(`if (x.overrideState) ... else CONST`) against this plugin's default for the key it maps to -
90 of 90 match. The keys the import does not read are ones Graphics itself never applies (commented
out in its Load methods: Aura's quality block, CTAA anti-shimmer, Amplify's filter downsample, NGSS
shadow resolution, SSSR's unity-motion flag, HSSSS micro details), debug/view switches, or the
modules not ported (SSGI, Dithered and Frustum Shadows). One real gap, now closed:

- **NGSS on point and spot lights.** `NGSSSettings.LoadLocal` gave local lights fallbacks of their
  own for every value whose override was off (16 samples, filter 64, 200 m, contact hardening 0 to
  0.3); this plugin fed them the directional ones (24, 128, 120 m, 0.125 to 1). New Advanced values
  under NGSS > Point and spot (`LocalSeparate` and five `Local*` keys), off by default so a 3.0 look
  is unchanged; a Graphics scene switches them on with Graphics' values.

- **Ambient intensity of a Skybox-ambient scene.** The import skipped the whole Ambient section
  when the scene's ambient mode was Skybox, so the map's own intensity (often 1.0) stayed in force;
  Graphics' LightingSettings wrote `RenderSettings.ambientIntensity` on read whatever the mode. A
  2.9 scene saved at 0.26 came out with about four times the fill light - shadows lifted, the
  picture flat and paler. The import now writes Ambient on, source Sky, with the saved intensity.
  Checked in game by the owner on that scene: close to 2.9 afterwards.
- **The sky of an older scene.** Graphics swapped every plain `Skybox/Cubemap` sky for its
  ground-projection shader as it loaded (`SkyboxManager.LoadTexture` -> `ReplaceShader`); here that
  is the Enhanced Sky Shader switch, which a scene with no `groundProjectionSkybox` block left off,
  so the sky kept the bundle's shader (often a cut-down copy without `_Exposure`) and the saved
  exposure never reached it. The import now switches Enhanced on for a scene with a cubemap.
  (Graphics 2.9's own shader was tried in place of the LUT one: no difference.)
- **Probe refresh mode.** A probe record saved before the field existed read as 0 in Graphics,
  OnAwake, and that is what the probe got; the import now writes OnAwake for it too.
- **SEGI.** With SEGI off, that scene matched 2.9 within 6%; with it on, SEGI's share was nil.
  Graphics 2.9 compiles `SEGINEW.cs` (not `SEGI.cs`), and its final blend is the camera target
  onto itself; 07f2cfc had blended from a copy taken at the start of the apply buffer, which left
  the GI out entirely - restored. `SS_SEGI` is now also set as the global float 2.9 set (it was
  a keyword only). After both, SEGI's share was still half of 2.9's while the GI buffer (Debug: GI)
  measured the same in both, the shader bundle is byte-identical and 2.9 runs one SEGI only; with
  the gain doubled the frame matched 2.9 (96-103%; SEGI's share 1.00 in the shadowed areas, the
  2.9 probe being unsteady near the wall gap). So the import doubles a Graphics scene's GI Gain,
  and GI Gain now reaches 8 (slider to 4). Where 2.9's second share comes from is not known.

Left as Graphics 2.9 does it: an older scene's single `skyboxSetting` union. 2.9's ApplyParameters
forward-ports it and then overwrites the result with the (null) per-kind fields, so 2.9 shows the
sky material's own values; the import does the same rather than look better than 2.9.

Not handled: Graphics' own Timeline tracks (owner "Graphics": postFloat/Int/Bool/Color/Vector,
Focus, GTAO, Amplify, SSR, fog, frost, the volumetric renderer, LuxWater). This plugin registers
owner "GraphicsStable", so those keyframes do not play; see TIMELINE_INTEGRATION_AUDIT.md for why
no migration is written without a real scene to test it on.

Not carried yet: a light's own colour temperature (applies only with Color Temperature on) and
Unity's per-light shadow resolution preset (`ShadowResolutionType`); the oldest records without
a hierarchy path, which Graphics applied in list order.

### From the "first load looks different" hunt (2026-10-08)

**Solved - and the cause was none of the values.** A scene's lights render with the linear/non-linear
light mode that was in force when **each light's properties were last pushed to the engine**, not with
the mode at the current frame. Graphics sets the flag and then pushes its lights again (`LightManager
.Light()`, and `OCILight.SetIntensity(..., _force: true)` in Studio's own refresh). This plugin set
`GraphicsSettings.lightsUseLinearIntensity` and pushed nothing, so a scene kept the lights it had
pushed before the look set the flag - the first load lit differently from a reload while every value
this plugin holds was identical, and while switching its whole stack off changed nothing, because the
lights are the engine's. The clue was the owner's own observation: toggling the flag does nothing until
a light is touched by hand. Fixed by `RenderQuality.ForceLightPush()` (Modules/CameraRendering.cs),
called after the look is applied and whenever the end-of-frame assert has to put the flag back.

It has to push **every** light in the scene, not only Studio's objects. The warm `volumetric_char_*`
lights that light a character in the owner's scene come from HooahPlugins, are not Studio objects, and
so were never pushed - which left skin darker and less warm on the first load (red 27 lower, green
identical) while hair, shaded through another shader, matched. Graphics reaches those lights its own
way: it depends on `HooahUtility` (`IllusionLibs.Hooh.HS2.HooahUtility`, and
`[BepInDependency(HooahComponents.Utility.PluginConstant.GUID)]` in `Shared/Graphics.cs`) and patches
`HooahComponents.Hooks.Hooks.OnSelectStudioItem`/`OnDeselectStudioItem` in `Shared/Hooks/StudioReset.cs`.
This plugin needs none of that, because walking the scene's own lights reaches them anyway.

**Ruled out, so they are not chased again** (all measured, not argued):

- the look's own values: a dump of every value every module holds came to 5,262 keys with **zero**
  differences between the two loads;
- the linear flag being *overwritten*: the end-of-frame assert never once found it wrong;
- the post-processing stack and its shaders: with the whole stack switched off the difference was
  unchanged, and every FSR3-side state (context, exposure) was reset per load with no effect;
- reflection probes: the map's `OnAwake` probe is now re-rendered after a load (Sky.Update,
  Plugin.OnMapLoaded) - correct to do, and Graphics does it, but it moved nothing;
- Studio's intensity clamp and the map's post-process volume: both patched now (Core/StudioPanelHook.cs)
  and both are real bugs of their own, but neither caused this.

**Still to do from this hunt:**

1. ~~Apply the look once.~~ **Done 2026-10-11: the hold is gone.** The look used to be put back once
   a second for two minutes after a load (`Plugin.OnLookRead`/`SceneData.Reapply`, with
   `ApplyingLook` and `WatchEdits` to tell its own writes from edits). Measured on the owner's scene
   with the hold on and with it off: the map's lights and its own sky/ambient land at 46-48 s, the
   scene callback - and with it the look - at 71 s, so the look is read *after* the map, not before;
   the lighting state at the end of a first load and of a reload was identical either way, and so
   were the pictures. What made the first load differ was the light push above, not the moment.
   Now: the look is read at the scene callback and once more two seconds later (`SceneData.AfterLoad`),
   each module keeps its own engine globals each frame (ambient, sky, the linear flags), and a map
   changed by hand makes every module apply the values it holds again (`Plugin.OnMapLoaded`).
   The sky no longer switches the ambient source when it is merely shown again (`Sky.Show(picked)`):
   only the second read of the look had been hiding that.
2. **Own the default reflection probe**, as `SkyboxManager.SetupDefaultReflectionProbe` does: build the
   cubemap and assign it, rather than asking Unity for the mode again. (Not the cause of the two-load
   bug - see above - but a Graphics behaviour this plugin lacks.)
   *(2026-10-12, "reflection probes come right only on a second load": Unity captures no realtime
   probe while `QualitySettings.realtimeReflectionProbes` is off, not one asked for by script either -
   measured with a probe that clears to a colour: asked to capture green with the setting off it
   stayed red, and turned green the frame the setting came back. With Realtime off in the look, every
   capture this plugin asked for (after a probe's values are pushed, at the map event, after the sky
   changes, "Capture Again") was left waiting. All of them now go through `ReflectionProbes.Render`
   / `RenderAll`, and `ReflectionProbes.Update` opens the setting for 20 frames and closes it again.
   Checked in Studio on a scene whose look has Realtime off: the default probe, switched on, has a
   captured cubemap and the setting is off again afterwards. The reporter's own scene was not
   available, so that it cures their case is not shown.)*
3. **Per-light values again after the map's lights appear.** `Lights` matches the look's `[Light @ key]`
   sections to the scene's lights when the look is applied; a light that arrives later keeps the map's
   values. Apply the per-light records at the map event, and re-apply when the light set changes.
4. **Volumetric lights 2: capture shadow and translucency after the light settings**, as Graphics does
   ("Runs after the light settings so the area volumes exist before their shadow and translucency maps
   are recaptured", `SceneController.DoLoad`).


1. **Timeline** (owner: later). Graphics registers interpolables (owner "Graphics": postFloat/Int/Bool/Color/Vector2-4 for every
   PP value, plus Focus, GTAO, Amplify, SSR, Fog, Frost, Volumetrics, LuxWater) in
   `TimelinePostProcessingCompatibility.cs`, and "T" buttons per value (`GUIUtility.cs:30-55`,
   config `UI / Show Timeline Buttons`). Scenes with Graphics keyframes lose them until this exists.
   Plan: register one interpolable per Param through `KKAPI.Utilities.TimelineCompatibility`, plus
   Graphics' owner and ids for the common values so old keyframes resolve.
2. **Studio scene thumbnail and Maker card capture** (`Hooks/CreatePngScreenController.cs`):
   supersampled capture with HSSSS mirrored onto the capture camera and HDR kept. Without it,
   thumbnails and cards may show wrong (white) skin. Graphics also disables HDSaveCard's CreatePng
   hook and BetterAA (`StudioReset.cs:37-53`).
   *(Done 2026-10-12: `Capture/ThumbnailHooks.cs`. A scene's thumbnail is rendered at twice its size,
   16 frames of the main camera, and brought down; its size is the new `Screenshot / Scene Thumbnail`
   setting (the game's own, 320 x 180, 640 x 360 as Graphics had it, or 1280 x 720). Only a request
   smaller than the screen is taken over, so Studio's own full-size screenshot stays the game's. The
   Maker's card is Graphics' rewrite - 2x supersampled, 504 x 704 - behind `Screenshot / Maker Card`,
   and the camera's HDR is left on for it always, not only with SSS. Measured in Studio: 150 ms for
   320 x 180, 220 ms for 640 x 360, 540-690 ms for 1280 x 720 on the owner's scene, and a real save
   writes a 640 x 360 PNG. The card half has not been run in the Maker yet. Not carried: breaking
   HDSaveCard's hook and BetterAA - the card's postfix replaces whatever picture came before it, and
   BetterAA drives the game's own layer, which this plugin does not use.)*
   *(Order of the injected passes, 2026-10-12: it was the order of the source files. `Core/EffectOrder.cs`
   now fixes the places that matter, as Hanmen set them out for AgX: before the stack CTAA's resolve
   and then the AgX pre-correction come first; after the stack the AgX post-correction is first and
   Show Clipping last. The others keep the place they had, which is not Graphics' in every case -
   Graphics ran its depth of field before Beautify Bloom, this plugin after.)*
   *(AgX remade, 2026-10-12, at the owner's and Hanmen's word that Graphics' AgX was not right. What
   was measured first: the look tables in agx.unity3d are the LUTs of meenphie/AgX-Tonemapping-Unity
   (mean difference 1.4e-4 over the 32,768 texels of Base Contrast), and External mode applied them
   as that repository does. What was wrong was around it: External mode takes no grading, so Graphics
   graded in two full-screen passes whose shaders exist only compiled (userlut.unity3d). Now AgX is a
   tone mapper of the HDR grading LUT - `Tonemapper.AgX` and the `KGenLut3D_AgXTonemap` kernel in
   Assets/Grading/Lut3DBaker.compute, which samples the look at the end of the grade - so it takes
   PPv2's own grading like ACES does and costs no pass. The bake runs on a 32 grid for it, the look's
   size: on PPv2's 33 the bake is an interpolation of the table, up to 24 steps of 255 off in the
   shadows. Measured on an HDR chart in Studio (grey, magenta, cyan and red from 0.003 to 1.44): the
   neutral AgX picture is the repository's table to within 1 step of 255 on all 40 patches. The
   game's own tone curves stay out of AgX - Studio's luminance-vs-saturation curve lifts a saturated
   colour by a third before the transform. Looks saved with the old AgX load with their values in
   PPv2's grading: close, not the same; vibrance, the perceptual amount, brightness and the CDL values
   have no place there and are dropped for AgX. The two passes remain only as Graphics' "final colour
   pass" and background LUT, off unless a look switches them on.)*
   *(One grade, 2026-10-12. Colour was graded in three places: PPv2's LUT, Graphics' Oklab pass
   before the stack, and its two colour layers around the stack ("final colour pass", shaders
   compiled only) - three contrasts and saturations, two passes a frame, and nothing of PPv2's after
   the tone mapper. The HDR bake (Assets/Grading/Lut3DBaker.compute) now has three parts: the scene's
   light (the Oklab grade first, then PPv2's own with ASC CDL and vibrance added), the tone mapper,
   and the finished picture (brightness, contrast, wheels, saturation with PPv2's LDR functions).
   The modules set the additions on the compute shader itself, each behind a flag, so an untouched
   baker is PPv2's. The Oklab pass still runs where there is no HDR bake (LDR mode, grading off).
   The two colour layers, the background LUT and userlut.unity3d are gone; their keys carry on -
   AgxOffset/Power/Slope are the CDL, Vibrance is back, PreSaturation/PreBrightness/PreContrast and
   PostLift/Gamma/Gain are the grade after the mapper. Left out of an old look: the first layer's
   second white balance, hue and mixer, its perceptual amount and exposure, and the background LUT.
   LDR mode is PPv2's own LDR path, untouched.
   Measured on an HDR chart in Studio against each stage's formula, worst patch of 40 in steps of
   255: None 1, AgX 1, CDL 3, vibrance 2, the display grade 1 (3 after AgX), Oklab in the bake 1 and
   through the pass 1. Not measured: the display wheels, and the ACES kernel with the Oklab grade.
   With auto exposure on, the Oklab contrast pivots after that exposure instead of before it.
   Later the same day, from a before/after run of the chart on both builds (commit 03efa9a against
   the working tree, UI hidden through HideAllUI's toggle, which is what Space is in Studio):
   None 0, ACES 1, AgX neutral 1 (so Graphics' two layers were the identity at their defaults),
   AgX with a CDL 2 (the CDL here is the old shader's), ACES with the Oklab grade 7-11 on one cyan
   patch and under 2 elsewhere.
   - Vibrance. Graphics' ColorBoost was measured on a saturation sweep (four hues, three levels):
     the factor is 1 + 3 * boost * (1 - S), S being HSV saturation, applied around Rec.601 luma and
     around the largest channel and mixed by "perceptual"; negative boosts turn dull colours to
     their complement. The owner asked for the common form instead, so vibrance is the one SweetFX /
     ReShade write - saturation around luma scaled by 1 + amount * (1 - S), 1 + amount * (1 + S)
     for a negative amount - and a scene's ColorBoost is imported as three times itself, clamped to
     the slider. Its perceptual amount has no counterpart. Chart against that formula: 1.
   - Lift/Gamma/Gain or ASC CDL, one or the other (`ColorBalanceMode`), as Blender's Color Balance
     node has it: they are two ways to write one correction, and Graphics had both only because one
     came from PPv2 and the other from its own layer. A look from before the choice that carries a
     CDL and untouched wheels is taken to mean the CDL. An imported AgX scene gets the CDL as its
     balance and its wheels after the tone mapper, where they were. Chart: each mode ignores the
     other's values (1), and the CDL is the old build's (2).
   - The HDR bake is 65 a side instead of PPv2's 33, and 63 for AgX (every other texel a texel of
     the look, so a neutral bake is still the look). On 33 a steep grade was up to 41 steps off
     between the texels. Frame time with the 65 bake in an empty Studio at 2560x1440: 5.1 ms.
   - AgX against Blender itself (5.2, headless, the same chart through its colour management): the
     plain sRGB path was Blender's to 1 step, but AgX was not - 2.3 on average and 12.9 at worst for
     Base Contrast, 18.5 for Very Low Contrast. The plugin was true to its tables (1 step); the
     tables, the 32^3 LUTs of meenphie/AgX-Tonemapping-Unity, were not true to Blender (on 40,000
     random colours: 1.6 on average, 7.6 at the 99th percentile, 19.1 at worst). `tools/agx_looks.py`
     now has Blender write the nine looks itself, 65 a side (0.18 on average, 0.8 at the 99th
     percentile, 4.3 at worst; 33 a side gave 0.5 / 2.0 / 10.8), and `BuildBundle.BuildAgx` makes
     agx.unity3d from them (8.6 MB, was 1.4). In the game against Blender on the chart: Base Contrast
     0.5 on average and 1.3 at worst, Punchy 2.2, High Contrast 1.9, Very Low Contrast 2.4. The
     tables are not in the repository, only the bundle and the script: Blender is not part of the
     bundle workflow.)*
3. **CTAA inside the stack, and fix it there.** Today CTAA is not a post-processing effect at all:
   `Modules/AntiAliasing.cs` sets the layer's anti-aliasing to `None` and puts Graphics' own `CTAA_PC`
   component on the camera (`ApplyCtaa`), so it sits outside the stack. Everything that follows from
   that is a bug waiting: it cannot use the context's depth and normals, it is not part of a capture's
   warm-up or supersampling (a capture has to special-case it - `AntiAliasing.Capture` forces CTAA to
   `STANDARD` because its supersampling takes the camera's target away from the capture engine, which
   is what made CTAA supersampled screenshots come out black), and switching between FSR3, CTAA and TAA
   leaves a viewport and a target to put back by hand.
   *(Done 2026-10-08 - the account below is kept for the reasoning, the record at the end of this item
   says what was written and what is left. The bundle rebuild it needed is done, so the only thing
   still open is in-game checking - and one of the checks below is answered rather than left to do:
   supersampling a CTAA capture is the engine's, because CTAA's own never added detail.)*
   Plan: make CTAA a PPv2 effect driven by the stack (its own pass, its history and jitter in the
   context), so depth/normals, capture scopes and the mode hand-over all come for free; keep the AMD
   shader. Fix what it needs on the way - the `Dimensions of color surface does not match dimensions of
   depth surface` mismatch when the viewport is shrunk, the jitter and history reset on a camera change,
   and the temporary `CaptureTarget` guard in `Modules/AntiAliasing.cs` and
   `Capture/CaptureEngine.cs`, which should fall away once a capture can let CTAA supersample safely.
   Check in game: CTAA at Soft/Ultra captures a picture rather than black, the viewport is stable, and
   FSR3 → CTAA → TAA and back leaves no stale target or viewport.

   **Where this starts (2026-10-08).** The four shaders are in `unity/PPSBundle/Assets/CTAA/`:
   `CTAA_PC.shader` (the accumulating pass) and `CTAA_Enhance_PC.shader` (the sharpen/anti-shimmer pass),
   plus `RawTextureCopy.compute` and `CharMaskPassReplacement.shader`, kept for the capture warm-up.
   Two things were settled by reading, so they do not have to be worked out again:

   - The bundle list is `tools/patches.js` -> `module.exports.extraBundleAssets`, and it already carries
     the two CTAA shaders (`Assets/CTAA/...`). `tools/port.js` copies that list into
     `unity/PPSBundle/Assets/Editor/bundle_assets.txt`, and `BuildBundle` throws on a path it cannot
     load, so a wrong path fails the build instead of shipping a bundle without the shader. The assets
     listed there are loaded **by path** (`ResourceLoader.cs`), so no `ResourceMap.g.cs` entry is needed.
   - The ported runtime finds effect types by reflection over every assembly
     (`RuntimeUtilities.GetTypesDerivedFrom<T>` -> `GetAllAssemblyTypes`), so a `PostProcessEffectSettings`
     of our own is picked up from the plugin's assembly. `Effects/CTAA.cs` therefore lives outside
     `PostProcessing/Runtime/` and needs no `port.js` change and no runtime diff to be registered.

   What is left to read before writing it: how `PostProcessLayer` jitters the projection for its AA
   modes, which decides whether a second runtime diff is needed at all. The shaders need one small
   change - `sampler2D_half` is a PPv2 macro and they include only `UnityCG.cginc` - and little else:
   the `_Motion0` block in the Enhance pass is commented out already and both passes read
   `_CameraMotionVectorsTexture`, which the context supplies. The uniforms the old component used to
   set (`_ControlParams`, `_delValues`, `_AntiShimmer`, `_CamMotion`, `_motionDelta`, `_AdaptiveResolve`)
   have to be derived in the renderer; the reference is `Standard Image Effects/CTAA/CTAA_PC.cs`
   (around lines 456-519) in Graphics-full.

   **Written 2026-10-08: `Effects/CTAA.cs`, and the old component is gone.** The projection jitter
   needs no runtime diff: `PostProcessLayer` jitters only for TAA and FSR3, and neither is the CTAA
   mode, so the pass is a `ModuleEffect` of its own (AfterStack) and the jitter stays on the camera -
   now a bare `CtaaJitter` in the same file, added and removed by the module, with no buffers or
   resolve left in it. Everything else moved into the pass: the two history buffers (created at the
   context's size and format, so a capture's warm-up frames accumulate into it by themselves), the
   uniforms listed above, and the pre-enhance pass. `Modules/AntiAliasing.cs` reads the look into
   `Ctaa.Values` and registers the pass; `Capture/CaptureEngine.cs` only calls `ResetHistory()`, and
   `Effects/CTAA/CTAA_PC.cs` and `RenderPostCTAA.cs` are deleted. A recording's extra sub-passes are
   gone too, since the pass accumulates the frames VideoExport renders anyway.

   **CTAA's supersampling, and where it lives now.** The first attempt at it here was wrong in both
   directions and is worth keeping as the trap it was. `Ctaa.Scale` sized the accumulation buffers at
   twice the context, which does nothing but sample up a frame that was already drawn (bilinear), so
   it added no detail while the pre-enhance read those smoothed neighbours as real samples - a softer
   picture for the same cost. And `CtaaSupersamples` was answering the screenshot tab's switch with
   `true`, which does not hand the supersampling to CTAA as intended: `CaptureEngine` reads it as "the
   engine need not supersample" and sets its own multiplier to 1, so the one supersampling that ever
   worked was switched off.

   What is true is narrower, and it is what Graphics did: the camera's render size decides everything,
   a pass inside the stack cannot change it, and supersampling a capture is the engine's. Graphics'
   screenshot switch (`screenshot.enableCTAASuperSampling`, screenshotted in
   `design/inventory/graphics-ui.json`: "Enable Supersampling", card Screenshot, tab Anti-Aliasing)
   put its component into a CINA mode; its FSR3 side says so outright - "FSR3 has no internal
   supersample mode, so this stands in for CTAA's CINA modes" (`fsr3Settings.CaptureSupersampling`,
   a 1-4 slider). So here the switch and the look's own `CtaaSupersample` mode ask the engine for a
   twice-size capture through `AntiAliasing.CtaaSupersamples` -> `CaptureEngine.Begin` (raised, never
   lowered, so Screencap's own Downscaling Rate stays the floor), and the pass reports the state it
   actually resolves at through `Ctaa.Supersampling` / `Ctaa.SupersampleMode` - Soft while something
   renders larger, the look's own value otherwise. `Ctaa.RenderWidth` is the context's width, always:
   the buffers follow the context, so a larger render gets larger buffers without asking for them.
   The pre-enhance radius is scaled by `OutputWidth / context` for the same reason - half a texel at
   twice the size is a whole pixel of the picture, which softens instead of sharpening.

   **How it really works, now that Graphics' own PPv2 code has been read** (`Shared/PostProcessingStack
   /CTAAV3PPSV2/`, `CTAA_PC_PPv2.cs` and `CTAA_PC_Helper.cs` - a source tree that was on this machine
   all along and should have been the first thing read here). Two myths died on it, both of which had
   already cost work:

   - **The PPv2 path never touches the camera's target or its viewport.** `CTAA_PC_Helper` has no
     `targetTexture`, no `rect`, no `SetRT`: the target juggling belongs to the *image-effect*
     component (`Shared/Standard Image Effects/CTAA/CTAA_PC.cs`), which the PPv2 path replaces. So
     "switching Off/Soft/Ultra moves the viewport" is not something Graphics does either, and looking
     for a viewport change is looking for the wrong thing.
   - **`SupersampleMode` is not a screen setting and not a capture setting either.** In the PPv2 path
     its only reader is `CTAA_PC_Helper.PostProcessRender`, and with `const int resizeDownFactor = 1`
     both modes come out the same size (`srcWidth / 1`). What it names is the *accumulation buffer's*
     size, and it is Graphics' screenshot tab switch that gives it a job: `TemporalScreenshotTool`
     forces `SupersampleMode = CINA_ULTRA` for the length of a capture when
     `enableCTAASuperSampling` is on (and back to `STANDARD` afterwards). That is exactly what the
     owner said, twice.

   The renderer itself is four lines and worth keeping in view, because the sizes are the whole story:
   pre-enhance into a **Point**-filtered temp at the context's size, then
   `Blit(ctx.source, rtAccum1, ctaaMat)` with `_Accum` set to `rtAccum0`, then
   `Blit(ctaa.rtAccum1, ctx.destination)` - the resolve goes **straight into the destination**, which
   is the render's size, so the blit's own scaling is the only one and Soft's smaller resolve is
   stretched to it by that single step. This plugin had been writing the resolve into a destination of
   the resolve's own size and scaling that up again: two resamplings where Graphics does one. Two
   screenshots of the same frame showed the cost - the face lost 6.5x its high-frequency energy and a
   sleeve 4.9x, while the dark hair and body kept theirs to within 0.4%, because dark pixels clip to
   the same value under a bilinear resample. That fingerprint is worth remembering: **a softness that
   hides in the shadows is a size being changed, not a filter being wrong.**

   What replaces the myths here: `Ctaa.BufferScale` sizes the accumulation (1 for Soft, 2 for Ultra -
   the real distinction the source shows the modes name), the resolve lands in the destination at the
   render's size, the pre-enhance temp is Point like Graphics', and the screenshot tab's switch is a
   capture-only request that forces Ultra through `CtaaSupersamples`. `CtaaSupersampling` (the doubled
   camera target) is this plugin's own addition and is what makes Ultra mean more than Soft *on the
   screen* - it is a real 2x render rather than a 2x accumulation of a 1x frame, which is what the
   Soft/Ultra distinction reduces to in Graphics' PPv2 path. Graphics' Ultra's four times is not
   offered, and `ScalableBufferManager` cannot stand in for any of it: Unity caps its scale at 1.0 (see
   its ResizeBuffers page), so dynamic resolution only ever renders smaller.

   The one place this had to be paid for is the layer's final copy. With a camera target set, Unity
   does not put the picture on screen by itself, and PPv2's `OnRenderImage` blits to `dst` - which is
   that doubled target - so the frame would end up written into the texture it came from and the
   screen would show nothing. `PostProcessLayer.OnRenderImage` therefore detects the pass's target
   (`CtaaSupersampling.Owns`) and, when no capture is running, copies it to the backbuffer instead.
   This is the second patch to that method, next to FSR3's shrunken viewport, and the rule they share
   is: a capture engine's target is never touched. `CtaaSupersampling` stands aside for the whole of a
   capture (the old component's mistake was not doing that), so a capture keeps rendering and reading
   back exactly as it did.

   That copy is **one blit, straight down**, and the first version of it was not: it went through a
   screen-sized temporary, which filters twice (doubled source to screen-sized, then to the
   backbuffer) and came out visibly softer than Graphics - measured against a Graphics render of the
   same frame, about 5% of perceived sharpness with supersampling on and nothing to see with it off,
   which is what pointed here. Graphics' own copy was the single step from its doubled target. The
   lesson is worth keeping: an identical pass says nothing about the wiring, and a supersampled
   picture is exactly the case where one extra bilinear step shows.

   The two CTAA shaders were checked against the originals line by line (comments, BOM and the
   `sampler2D_half` block aside): identical. A difference in the look is therefore never the
   shader's - which is why the sharpness gap had to be in the wiring.

   **The `Dimensions of color surface does not match dimensions of depth surface` error, and why it is
   the same class as FSR3's.** Two separate wrongs, both about the size the camera believes it has:

   1. The doubled target was sized from `Screen.width/height` - the desktop. In a window (which is how
      Studio runs for this owner) the play area is not the desktop's size, so the target and the
      camera's idea of the screen had different aspects, and Unity allocated colour and depth for the
      two different aspects. The play area's size is what it has to be built from - kept from the frame
      before the target goes on, because `Screen` then reports the target's size.
   2. The target was put on the camera in `OnPreCull`, which is at least a frame too late for surfaces
      Unity has already sized - exactly what FSR3's patch ran into, and fixed by moving its viewport
      change to `LateUpdate`: *"Shrunk in OnPreCull (as the fork does), Unity 2018.4 has already sized
      part of the camera's surfaces for the full viewport and logs a colour/depth size mismatch every
      frame."* So this does it in `LateUpdate` too, and the layer takes the target off at the end of
      the frame.

   The shape of that bug is worth remembering: the camera's *size* is the fragile thing here, in
   whichever direction it is changed - FSR3 shrinks it, CTAA doubles it, and Unity has an opinion
   about when it may change.

   **2026-10-11: why it flickered, and the end of supersampling on the screen.** Measured rather than
   argued, with time stopped and the camera still: the mean change between two frames was 0.52 with
   no AA, 0.51 with TAA and **2.92 with CTAA** (6.7% of pixels moving by more than 8 per channel), in
   a pattern that repeated every 16 frames - the jitter table, on screen. Counters in the pass showed
   both history buffers being rebuilt on every frame. `CheckHistory` compared the buffer's own
   `format` with the context's, and a RenderTexture made with `DefaultHDR` reports `ARGBHalf`: a
   change found every frame, so the history was reseeded from the current frame and nothing was ever
   accumulated. The format asked for is kept and compared now (`_historyFormat`); CTAA measures 0.55.
   The motion vectors were zero throughout and the layer never overwrote the unjittered matrix, so
   neither was the cause - the `OnPreRender` guard on `CtaaJitter` stays as insurance only.

   **Supersampling, as the owner wants it (Graphics' two controls):** the look's **Soft/Ultra is the
   viewport's** - the camera renders at twice the size - and the tab's button (`CtaaSupersampleScreen`,
   key kept, now labelled "Supersample Captures") is **a capture's only**, Graphics' "Enable
   Supersampling"; it reaches `AntiAliasing.CtaaSupersamples` and never the viewport.

   The doubled viewport had a fault of its own, also found by counting: the layer's `OnRenderImage`
   took the target off the camera in the middle of the frame, which turned it into a screen camera
   while Unity was still rendering, and **Unity rendered it a second time** at the screen's size. The
   picture on screen was that second, unsupersampled render; the pass was built twice a frame, at
   3840x2160 and at 1920x1080, so it rebuilt its history twice a frame (Soft measured 1.99 and Ultra
   2.44 against 0.55), and with Soft the second build resolved at half the screen - the "blurry after
   a toggle". Now the target stays on the camera for the whole frame, a camera of its own puts it on
   screen (`CtaaPresenter`, depth +1, draws nothing - Graphics' LayerRenderCam), and the target comes
   off at `WaitForEndOfFrame`, so Studio's mouse picking still meets a camera of the screen's size.
   Soft and Ultra measure 0.28 with one render per frame. The layer has no CTAA branch any more, and
   its `tools/patches.js` entry (whose anchor no longer existed) is gone. `Ctaa.SupersampleMode`
   reported the mode from the buffers it sized, so a change from Soft to Ultra never arrived;
   `Ctaa.LookMode` is what sizes them now.

   Not yet checked in game: mouse picking and gizmos with Soft/Ultra on, other cameras that draw on
   top of the main one, a capture taken while Soft/Ultra is on, and how the sharpness compares with
   Graphics itself (the doubled picture is cleaner than 1x here, but measures softer in fine detail).

   Still to do here, besides the in-game checks:

   - The two CTAA shaders are now in `pps303.unity3d` (the pass loads them from `Assets/CTAA/...`):
     `unity/PPSBundle/Assets/Editor/bundle_assets.txt` was regenerated by hand - it had never been
     redone after the shaders were added to the Unity project, and without the `.meta` files Unity
     writes on import, `BuildBundle`'s `LoadAssetAtPath` could not have found them - and the bundle
     was rebuilt with Unity 2018.4.11f1. That needed the `sampler2D_half` fix the two shaders were
     waiting for (they include only `UnityCG.cginc`, and PPv2 3.0.3 defines no such macro), otherwise
     they would not have compiled and the build would have thrown on them. `ctaav3.unity3d` is no
     longer loaded by anything.
   - CTAA is still held off in VR (`AntiAliasing.Apply` falls back to SMAA), and orthographic
     cameras get no CTAA at all - a projection matrix has no sub-pixel offset to give them, and a
     temporal resolve without jitter is only a blur over frames.
   - The screen supersampling renders at twice the size and nowhere else: Graphics' Ultra (four times)
     is not offered, and a window resized mid-mode rebuilds the target on the next frame rather than on
     a switch.
   - What must not come back is a second camera holding the main one's target. The layer's copy is
     where that is now handled, and it works for one reason only: the copy is the last thing in the
     frame, after everything has drawn into the doubled target.
   - A black screen with the switch on is the one failure the shape of this makes hard to see, so
     `CtaaSupersampling` logs once when the target goes on the camera and once when the layer copies it
     down (sizes included). If it ever reports again, those two lines say which half did not happen.
4. **Default preset per game mode** (Studio / main game / title / Maker / VR), loaded on every scene
   change outside Studio, keeping the FOV (NightPool FOV 40) — `HS2Graphics/Graphics.cs:12-90`,
   `PresetManager.cs` (LoadDefault / RestoreDefault, factory `.default` files). Now there is one
   default, loaded once at startup.
   *(Done 2026-10-10: `Plugin.cs` binds `Default Main Game` / `Default Maker` / `Default Title` /
   `Default VR` (each a preset name, empty = the single `Default`), and `SceneManager.sceneLoaded`
   outside Studio loads `LoadDefaultForGameMode()` - VR by XRSettings, Maker by game mode, NightPool
   by scene name - once the scene and its camera are up. Studio is skipped because its scenes carry
   their own look. Not carried: the NightPool FOV 40 hardcode, and the window buttons that set each
   mode's default (the config is set by hand for now).)*
5. **Map light presets** outside Studio: Save / Load / Reset of lights and probes per scene+map,
   auto-loaded on scene load, "-original" saved first (`MapLightPreset.cs`, `HS2Graphics/Graphics.cs:92-101`).
   *(Done 2026-10-10: `Core/MapLightPreset.cs` writes only the object sections via the new
   `Preset.WriteObjects`, one `mapLightPresets/<scene>[-<map>][-original].light` file beside the
   presets folder, keyed by scene name and H-scene map (Graphics' `Manager.HSceneManager`/
   `BaseMap` naming). The Presets page has Save/Load/Reset buttons, and `ApplyModeDefault` outside
   Studio loads the preset then saves `-original` once if there was none - Graphics' exact flow.
   Not carried: the "-original" is the map's lights at the camera-ready point, not a later map
   event, and there is no per-map listing of saved presets yet.)*
7. **Two-way light selection**: a click in the list selects the light in Studio's workspace
   (`LightManager.cs:71`, `LightInspector.cs:1535`); a Studio selection switches the window to the
   Lights tab (`Inspector.cs:185`). Config `Studio / Sync Light Selection with Studio` (here it is
   always on and one-way) and `Auto-Expand Light Selection`.
   *(Done 2026-10-10: both directions now. `Lights.SelectInStudio` (via the new `IObjectModule
   .SelectInStudio`, a no-op on non-light lists) selects the clicked light in Studio's tree, and
   `FollowStudioSelection` follows a Studio selection back; both are gated by the new `Studio / Sync
   Light Selection` config (default on). 2026-10-11: a light picked in Studio now brings the window to
   its list - the Lights tab and the sub-tab of its type, Graphics' RequestLightsTab - and opens the
   folder it sits in (`Lights.StudioPicked`, config `Studio / Auto-Expand Light Selection`).)*
8. **Light list folders and markers**: grouped by Studio folder in tree order, collapsible;
   ☀ sun, ☢ volumetric, [aura], [cam]; auto-scroll to the selection (`LightInspector.cs:1249, 1295-1519`).
   *(Done 2026-10-10, markers only: `Lights.Markers` appends " [aura] ☢ ☀ [cam]" to each light's
   name in the list, from its AuraLight/VolumetricLight components, `RenderSettings.sun`, and the
   CameraFollower/cam-light. 2026-10-11: Studio's lights come in the workspace tree's order
   (`SceneLight.TreeOrder`), a run of lights in one folder gets a header that opens and closes
   (`MainWindow.BuildObjectList`, `IObjectModule.FolderOf`), and a new selection is scrolled into
   view. Not carried: nesting - a folder inside a folder shows as its own flat group.)*
9. **Studio's light panel intensity 0–8** (`Patch/Studio.cs:19-60`, MPLightCtrl), and the window's
   intensity slider growing past 8 (`GUIUtility.cs:161`). The clamp half is now fixed on our side:
   `Modules/Lights.cs` capped `Intensity` and `Indirect` at 8, and because the module fills its
   parameter from the light itself when it meets one and writes it back, any light over 8 lost its
   real value - the owner reproduced a light leak on a first load just by touching a light's angle and
   range. Both are `0..1000` now. Scripts and scenes that saved a value over 8 were being clamped on
   read as well, so this changes what an old preset loads to - in the right direction. The slider half
   (non-linear track and a max that grows) is still to do.
   *(Done 2026-10-10, the max-that-grows half: `FloatParam` has a `SoftMax`/`DisplayMax`; `Intensity`
   and `Indirect` start the slider at 8 and it grows when a larger value is typed or with a + button,
   shrinking back with - (down to the value, at least 8). The value itself still clamps to 0..1000, so
   no old preset loses a high value. The Studio panel clamp half (MPLightCtrl) is not carried - that
   is Studio's own UI patch.)*
10. **Preset filters** editable in the window and applied to this plugin's presets too. Now they
    are read from `ore.graphics.cfg` and apply to Graphics' `.preset` files only.
    *(Done 2026-10-10: the filters are now this plugin's own config (`Preset Filters|...`, defaulted to
    Graphics' defaults), editable as toggles in a "Preset filters" card on the Presets page.
    `GraphicsPresets.ApplyFilters` (extracted from `Load`) applies them to the plugin's own presets in
    `LoadPreset` too, not only to Graphics' `.preset` files.)*
11. **Preset list**: subfolders and a search field.
    *(Done 2026-10-10: `PresetStore.List()` walks subfolders and returns "Subfolder/Name", and `Save`
    creates the subdirectory; the Presets page has a filter field above the list. Search is a filter
    on end-edit, not live-as-you-type.)*
12. **SSS on mirror cameras** (MirrorReflection, NiceMirror, MonPlane: `SSSMirrorHooks.cs`) and on
    Hooah smartphone cameras (`HoohSmartphoneScanner.cs`). Now only our planar reflection camera.
    *(Done 2026-10-10: `Effects/Skin/SSSMirrorHooks.cs` patches MirrorReflection/NiceMirror
    CreateMirrorObjects and MonPlane.Start to add the screen-space `SSS` (MirrorSSS on mirrors), and
    `Effects/Skin/SmartphoneSSSScanner.cs` scans "camera_colorable" for Hooah phones. `SkinScattering
    .ApplyMirrors` drives each instance's values and on/off, pruned when the mirror dies. GTAO/VAO are
    not added on the mirror cameras here - those engines' own mirror handling is separate.)*
13. **Additional Cam Light** for spot lights and non-Studio lights.
    *(Done 2026-10-10: the `FollowCamera` param in `Modules/Lights.cs` moved out of the directional-only
    block so directional and spot lights both carry it, and the Studio-only `.When` gate is gone, so the
    map's own lights can turn with the camera too. `CameraFollower` already handled the non-Studio and
    spot cases.)*
14. Smaller:
    - ~~LuxWater planar reflection material fix (`Patch/Studio.cs:113-122`)~~ *(done: `Core/LuxWaterFix.cs`
      re-fetches `m_SharedMaterial` the frame after OnEnable)*
    - custom lights outside Studio (`LightInspector.cs:310-317`)
    - ~~window width setting~~ *(done: `WindowSettings.Width` param, and `MainWindow.Width`/`PageWidth`
      read it so the page reflows)*
    - ~~the old F5 hotkey (here F7)~~ *(done 2026-10-13 with the config, below)*
    - whether to run in HoneySelect2VR.exe
    - the diagnostics added here (below) are permanent logging, not the owner's local `DIAG` harness:
      `Tone:`, the `let go of the previous scene's values` lines and `Volumetric lights:` should be
      dropped or made change-gated before release (task 8 of the handoff), or they cost time on every
      apply (task 6).

## Done in this round

- **Graphics scenes: a Studio light with dicKey 0 gets its settings again (2026-11-25)**: Graphics
  stored a Studio light's dicKey in the record's `LightId`, and the first Studio object's dicKey is
  0 - the same 0 a map light's record keeps. The import keyed such a record by the light's path
  alone, which a Studio light never answers to here (its key is `studio N`), so its section matched
  nothing and the light kept the game's own values - the owner's NEO "Whole Light (Map)" lost its
  volumetrics, shadow detail and sun source this way (every other light of the scene, keyed by a real
  path, applied). The converted section now carries `StudioKey = studio N` beside the path key, and
  `ObjectModule` falls back to it when the path matches nothing; the path is tried first, so a map
  light's record never reaches the fallback and its 0 cannot claim a Studio object.

- **Graphics scenes: AgX's post-grade lands after the tone mapper (2026-11-27)**: Graphics saved both
  AgX layers into one `AgxColor` block, and its saturation, brightness and contrast were the post
  pass's (AgXColorPost, AfterStack - on the finished picture). The External-mode import wrote them
  into the plain Saturation/Contrast (the pre-mapper grade) and dropped brightness outright, so an
  AgX look's tone was graded twice removed from where the scene had it. They now go to the display
  grade (`PreSaturation`/`PreBrightness`/`PreContrast`, the "After tone mapping" group), where the
  post pass's wheels already went. Non-External scenes are untouched: their ColorGrading values were
  PPv2's own and stay in the plain params.

- **Graphics scenes: duplicate light records and map-light directions (2026-11-25)**: a scene saved
  again over an import can hold one light's record twice, with the light changed in between (the
  owner's kitchen scene had its map point light on with 2.23 in the first record, off with 1.27 in
  the second). Graphics' `FirstOrDefault` matched the FIRST record; the import wrote a section per
  record, the sections merged, and the later record's values won - the light came out off. The import
  now writes one section per light key, from the first record, as Graphics matched it. And Graphics
  set every light's saved rotation on load (but the camera's own), while the import wrote Pitch/Yaw
  only for Studio lights, so a map sun Graphics had turned kept the map bundle's direction (46.98
  instead of the saved 41.04). Pitch/Yaw are now written for map lights too, skipping only the
  camera's children (Cam Light, Sky Dummy Light), as Graphics did.

- **The window moves, and its sub-tabs can be arranged (2026-10-11)**: the window fades in and out and
  rises a few pixels into place, popups fade in, a switch's knob slides, a card's body folds and
  unfolds by its height - all between 0.09 and 0.16 s, and all off with `Window / Animations`. The
  sub-tabs beside the window take sub-tabs of the user's own (the + under them; a card is moved with a
  right click on its title, an added sub-tab removed with a right click on it; kept in the config as
  `Window / Sub-tab Layout`, see `UI/SubTabLayout.cs`), and can be tucked under the window's edge
  with a third showing, stacked, where a click brings them out (`Window / Tuck Sub-tabs Away`).

- **AgX in the tone mapper list (2026-10-11)**: the window's Mode is HDR or LDR, and AgX is one of
  HDR's tone mappings beside ACES and PBR Neutral (`ColorGrading.ToneMapping`; PPv2's own enum is not
  touched, AgX still runs through External mode with its two passes). A look that saved `Mode=AgX`
  loads as HDR with AgX (`ChoiceParam.Legacy`), and the Graphics import writes it that way. Checked
  against Graphics' sources on the way: PBR Neutral is the same function at the same point of the
  LUT bake as its `Lut3DBakerPBRNeutral.compute`, and Oklab runs before the stack as its did.

- **Sliders (2026-10-11)**: "no soft maximum" was 0, which lies inside every range that spans zero, so
  exposure, contrast and the rest got the light intensity's growing track (from their minimum to
  zero) and its - and + buttons. It is NaN now, asked through `FloatParam.HasSoftMax`; only a light's
  Intensity and Indirect Multiplier grow, as in Graphics.
- **Gallery previews (2026-10-11)**: `Core/Thumbnails.cs` makes a preview once (256 px at most, kept in
  BepInEx/cache) and releases the full picture. Before, a gallery decoded and kept every picture at
  full size - 83 lens dirts up to 4500x3000 - which stalled on opening and held gigabytes afterwards.
  First open of the lens dirts: 13.9 s spread over frames, +12 MB; after that 0.15 s. Cells take the
  shape of the folder's previews (`FileParam.PreviewAspect`: square for skies and cookies) and show
  each picture whole.
- **CTAA before the stack (2026-10-11)**: `CtaaStage` (advanced, "Resolve"), default After as in
  Graphics. Measured still: both steady (0.54 and 0.56). After is sharper (detail 11.6 against 9.5)
  and shifts the colour a little; Before looks and measures like TAA. Motion was not measured.

- **Default preset per game mode**: `Plugin.cs` binds `Default Main Game` / `Default Maker` /
  `Default Title` / `Default VR`, and `SceneManager.sceneLoaded` outside Studio loads the one that
  matches (VR by XRSettings, Maker by game mode, NightPool by scene name), falling back to the single
  `Default`. Studio is skipped - its scenes carry their own look.
- **Preset list subfolders + search**: `PresetStore.List()` walks subfolders and returns
  "Subfolder/Name", `Save` creates the subdirectory, and the Presets page has a filter field.
- **Map light presets**: `Core/MapLightPreset.cs` + `Preset.WriteObjects` save/load/reset the map's
  lights and reflection probes (`mapLightPresets/<scene>[-<map>].light`), auto-loaded outside Studio
  with `-original` saved on first entry; Save/Load/Reset buttons on the Presets page.
- **SSS on mirror + smartphone cameras**: `Effects/Skin/SSSMirrorHooks.cs` (MirrorReflection,
  NiceMirror, MonPlane) and `Effects/Skin/SmartphoneSSSScanner.cs` (Hooah "camera_colorable") add the
  screen-space SSS, driven and pruned by `SkinScattering.ApplyMirrors`.
- **Additional Cam Light** (spot + non-Studio): the `FollowCamera` param moved out of the
  directional-only block and lost its Studio-only gate, so directional and spot lights, and the map's
  own lights, can turn with the camera.
- **Two-way light selection**: `Lights.SelectInStudio` selects a clicked light in Studio's tree, and
  `FollowStudioSelection` follows a Studio selection back; both gated by the new `Studio / Sync Light
  Selection` config (default on).
- **Light list markers**: `Lights.Markers` appends " [aura] ☢ ☀ [cam]" to each light's name in the
  list (AuraLight/VolumetricLight components, `RenderSettings.sun`, CameraFollower/cam-light).
- **Growing intensity slider**: `FloatParam.SoftMax`/`DisplayMax` lets `Intensity` and `Indirect`
  start the slider at 8 and grow it (typed value or + button) and shrink it (- button), while the
  value still clamps to 0..1000.
- **Preset filters editable + applied to plugin presets**: the filters live in this plugin's config
  now, are toggleable in a "Preset filters" card, and `GraphicsPresets.ApplyFilters` applies them in
  `LoadPreset` too, not only to Graphics' `.preset` files.
- **Window width setting**: `WindowSettings.Width` param, and `MainWindow.Width`/`PageWidth` read it so
  the page reflows.
- **LuxWater planar reflection material fix**: `Core/LuxWaterFix.cs` re-fetches `m_SharedMaterial` the
  frame after `LuxWater_PlanarReflection.OnEnable`.

- FSR3's context is reset once per scene load (`Upscaling.ResetContext`, called from
  `SceneData.AfterLoad`). It carries temporal accumulation and the auto exposure, so without it a
  scene loaded a second time reused what the first load left behind: the same look came out as two
  pictures - measured, the whole frame 13% brighter and the hair 67% brighter on the first load with
  every value the look holds identical. Once per load, never per re-apply.
- The window's confidence in `RenderSettings`/`QualitySettings`: the look is put back on top while the
  map is still writing, and stops once the map has reported itself loaded and nothing has moved for
  ten seconds - so a switch the user turns off (the linear light intensity among them) stays off.
- CTAA is an effect of the stack at last, and the old component is gone: the history, the resolve, the
  pre-enhance and the buffers live in `Effects/CTAA.cs`, driven by `Modules/AntiAliasing.cs`, and the
  camera keeps only what a command buffer cannot do - the sub-pixel jitter (`CtaaJitter`) and, when the
  new `Supersampling` switch asks for it, a target of twice the screen that the layer's final copy
  scales back down (`CtaaSupersampling`). That is CTAA's own supersampling as Graphics had it, and what
  the look's `Soft`/`Ultra` no longer do alone: a pass cannot resize the camera, so `CtaaSupersample`
  asks the screenshot engine for a twice-size capture instead. See item 3.
  `ScalableBufferManager` was tried for the screen and cannot work - its scale is capped at 1.0.
  A capture no longer special-cases CTAA: `CaptureEngine` calls `ResetHistory()`, and a recording's
  extra sub-passes are gone. **To check in game**: with the switch on, the picture is finer and the
  frame rate drops as it should, the screen is not black (the layer's copy is what puts it up), a
  capture still comes out clean, the viewport never moves, and FSR3 → CTAA → TAA and back leaves no
  stale target or viewport.
- Studio toolbar buttons (window, DoF)
- Ctrl+D depth of field switch
- Graphics `.preset` files with its Preset Filters
- cursor unlocked while the window is open
- lens dirt previews
- a copied Studio light keeps its settings (SceneData.OnObjectsCopied)
- DoF before the FSR3 upscaler
- the hand-over fixes from the game's stack
- AO at captures larger than the screen, Graphics' AmbientOcclusionResolutionFix, in our own source:
  MSVO runs at the screen's resolution and filters its AO up (`tools/patches.js`, MultiScaleVO), and
  ScalableAO uses Graphics' shader (`unity/PPSBundle/Assets/AO`), whose blur is scaled by
  `_AOReferenceScale`. To check in game: a 2x/4x screenshot's AO should match the viewport

## Deliberately not carried over

- SSGI
- Dithered and Frustum Shadows (Graphics never rendered them)
- Alloy area lights (commented out in Graphics)
- Graphics' own Korean, Japanese and Chinese strings (the window has its own now: `Core/Lang.cs`,
  `Resources/Graphics/lang.tsv`)

## Config: Graphics' file and names (2026-10-13)

3.0.0 opened a config file of its own (`HS2PostProcessing.cfg`), so nothing of the plugin was in F1:
ConfigurationManager lists a plugin's own `Config` only, which stayed empty. The plugin now uses that
`Config` - `ore.graphics.cfg`, Graphics' file - under Graphics' sections and names:

| Graphics | here |
|---|---|
| `Keybind`: Keyboard Shortcut (F5), DoF Toggle Shortcut | the same names; the first is a KeyboardShortcut now (a KeyCode's text reads as one). Compare With Game (Ctrl+F7) is added |
| `Folders Config`: Preset Location, Cubemap path, Lens dirt texture path, FrostFX texture path, Cookie Texture Path | the same names. Localization path is not used (the translations are in the DLL) |
| `Screenshot Settings` (13) | the same names and types - the two enums carry Graphics' member names. Warmup Frames, Scene Thumbnail and Maker Card are added |
| `Preset Filters` (12) | the same names, less SSGI (not ported) |
| `DoF Settings`: Enable DoF on Start | the same name, and Graphics' default again (off; 3.0.0 had on) |
| `Studio`: the two light selection switches | the same names |
| `UI`: Language | the same name; the enum has Graphics' member names plus Auto |
| `UI`: UI Scale (the UI branch) | the same name and meaning |
| `UI`: Font Size, Window Width / Height / Offsets, Light Manager Tab Height, Sidebar Width... | not used: that was another window. This one's are Width, Height, Theme and the rest, in `UI` too |
| `UI`: Show Timeline Buttons | missing with Timeline (gap 1) |
| `Graphics`: DoF Sample Count | the Samples slider of Depth of Field, part of the look |

Entries Graphics had and this plugin does not bind stay in the file untouched (BepInEx keeps what it
does not know), so going back to Graphics 2.x finds them.

The config modules (Screenshot, Window) are bound as entries of their own type (`ParamConfig`), not
as text, so F1 draws a tick box, a slider or a list, and an edit made there reaches the window.

What `HS2PostProcessing.cfg` (or `itsnt.hs2postprocessing.cfg` before it) held is carried over once
(`FormerConfig`): each entry takes its former value when it is bound, over what Graphics' file had,
and the former files are renamed `.old`.

Checked outside the game (the binding code run on copies of a real install's files: both files
present, Graphics' file alone, no file) and in Studio on this install: F1 lists Graphics 3.0.0 with 58
entries in eight sections, the former file's values arrive (the theme's colours among them) and the
former files are set aside.

## Window: what Graphics had, 2026-10-14

- **The sky's Intensity** is in the Skybox card again, where Graphics had it beside Exposure. It is
  Environment Lighting's Intensity shown a second time (`Param.Mirror`: drawn, not stored, left alone
  by a reset); moving it with Environment Lighting off switches that on with the sky as its source.
- **Background Opacity** (Settings > Window, Graphics' UI-branch name and 0.3 - 1 scale): the window's
  background, head, rail and cards let the scene through; text, controls, popups and the tooltip stay
  solid. The column of sub-tabs is clipped at the window's edge so it does not show through when tucked.
- **Sub-tabs under their tab** (Settings > Window > Sub-tabs): the vertical list in the rail Graphics'
  UI branch had, as a choice beside the column next to the window. The rail does not scroll, so a
  window at its smallest height cuts a long list off.
- **Colours as red, green, blue** (0 - 255) in the row and in the picker, in place of the hex code.
  Presets still store `#RRGGBB`.
- **Color Balance could not be switched** to Lift / Gamma / Gain once a CDL value was set: the guess
  made for looks older than the choice ran on every apply. It runs once now, for a look that has no
  line for the choice (`Param.Stated`).
