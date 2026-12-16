# Graphics Lite (HS2 Post Processing base)

Graphics Lite rebuilt on the HS2 Post Processing code: the same module system, new UI and
Post Processing Stack v2 3.0.3 compiled into the plugin (`HS2PostProcessing.Rendering`, shaders in an
embedded bundle), with only the features Graphics Lite has - plus HSSSS and the first volumetric
lights engine.

Kept:

- Lights (directional, point, spot; cookies, shadow resolution), shadow quality
- Volumetric Lights (engine 1) and Aura 2 (when its plugin is installed)
- Sky (cubemaps, ground projection, Enhanced Sky Shader), environment lighting and reflections, Global Fog
- Deferred decals (HS2), underwater (LuxWater)
- Ambient occlusion: PPv2, Amplify, GTAO
- SEGI
- Reflection probes, screen space reflections (PPv2)
- Color grading (LDR, HDR, AgX), show clipping, auto exposure, bloom (PPv2 + lens dirt),
  depth of field (PPv2, manual / target focus), vignette, chromatic aberration (spectral LUTs),
  grain, motion blur, Sun Shafts HDR
- Anti-aliasing: FXAA, SMAA, TAA, CTAA, FSR3, MSAA
- Subsurface scattering: screen space SSS and **HSSSS**, skin settings
- Camera rendering, render quality, screenshot engine, presets, Studio scene saving

Removed from HS2 Post Processing: NGSS, contact shadows, Volumetric Lights 2 and its volumes,
atmospheric fog, rain / raindrops / frost, Radiant GI, planar reflection, Stochastic and Shiny SSR,
Beautify bloom and sun flares, Advanced DoF, Oklab grading, lens distortion, chromatic distortion,
sharpen, the stylize and glitch effects, and the Optimize tab.

## Replacing Graphics

The plugin uses Graphics' GUID, `ore.graphics`. A Studio scene files a plugin's data under the GUID
that saved it, so this is what lets Graphics' scenes reach this plugin: `Core/GraphicsImport.cs`
reads the look Graphics stored (its MessagePack `Preset`, keyed by member name, so no Graphics
assembly is needed) and turns it into this plugin's preset text, for every feature both have. The rest
of Graphics' scene data is kept and written back on save, so the scene still opens in
Graphics as it was.

The plugin also keeps Graphics' assembly name: it builds to **`HS2Graphics.dll`**. Decal items (the
Hanmen and Conquestus decal packs) have their scripts bound to that assembly by name, so the decal
scripts (Knife.DeferredDecals, in `src/HS2PostProcessing/Decals`) live in it under their original
namespace. The code itself stays in the `HS2PostProcessing` namespace.

The two cannot be installed together: BepInEx loads one plugin per GUID, and the DLLs share a name -
this one replaces Graphics' `HS2Graphics.dll`. The config is Graphics' own,
`BepInEx/config/ore.graphics.cfg`, under the sections and names Graphics gave its settings (so they
are in F1, ConfigurationManager, as before, and an install keeps its hotkeys, folders, preset filters
and screenshot settings); what is new is added beside them. 3.0.0 kept a file of its own,
`HS2PostProcessing.cfg`: its values are carried over at the first start and the file is renamed
`.old`.

## Layout

| Path | What |
|---|---|
| `src/HS2PostProcessing/Plugin.cs` | The composition root: builds the stack, the module list, presets and the window, and runs them. |
| `src/HS2PostProcessing/Core/` | The framework. `Param` (a value: float, bool or choice), `Module` (a feature), `RenderContext` (the PPv2 stack on `Camera.main`), `Preset` (the look as text, and the presets folder), `SceneData` (the look in a Studio scene). |
| `src/HS2PostProcessing/Modules/` | One file per feature. |
| `src/HS2PostProcessing/Decals/` | Decal Master's deferred decal scripts (Knife.DeferredDecals), which decal mods' prefabs bind to by assembly, namespace and class. |
| `src/HS2PostProcessing/UI/` | The window, generated from the modules. `UI/Kit` is Timeline 2.0's UI kit (MIT). |
| `src/HS2PostProcessing/PostProcessing/Runtime/` | PPv2 3.0.3 runtime, **generated** by `tools/port.js`. Do not hand-edit; change the script and re-run it. |
| `src/HS2PostProcessing/ResourceMap.g.cs` | Field-by-field `PostProcessResources` map, **generated** from the package's `.asset`. |
| `unity/PPSBundle/` | Unity 2018.4.11f1 project that builds the shader bundle. `Assets/DOF` is our Depth of Field shader (see below). |
| `tools/port.js` | Ports the package into the places above. |
| `tools/patches.js` | Our small changes to the ported runtime, and resources taken from this repo instead of the package. |
| `tools/patches/*.diff` | Our larger changes to the ported runtime (FSR3), applied by `port.js` with `git apply`. |
| `src/HS2PostProcessing/PostProcessing/Upscaling/` | FSR3 inside PPv2, from Nico de Poel's FSR3Unity fork (MIT), adapted to Unity 2018.4. |
| `src/HS2PostProcessing/FidelityFX/` | The FSR3 upscaler library (fidelityfx.fsr 1.0.1, MIT) as adapted to Unity 2018.4 in Graphics. |

## Changing the PPv2 runtime

The runtime is generated, so it is never edited by hand - and never patched at run time with Harmony
either. A fix is an entry in `tools/patches.js`: a file, an exact piece of upstream text that must
occur once, and what it becomes. `port.js` applies them and stops if one no longer matches, so a
package upgrade cannot silently drop a fix. A resource can also be swapped for our own version
(`resourceOverrides`), which the bundle then ships instead of the package's.

Depth of Field uses both. Its shader is the one Graphics ships as `defaultdof.unity3d` (Vogel disk
with a runtime sample count, dark-outline and bokeh-firefly fixes), renamed to
`Hidden/HS2PostProcessing/DepthOfField`. The runtime patches add the `sampleCount` setting, feed the
shader its inputs, and express the lens and the CoC cap at a 1080 reference height, so a blur covers
the same share of the frame at 1080p and 4K. The DoF buffers stay at the real resolution.

Color Grading's **PBR Neutral** tone mapper is the other override: `Assets/Grading/Lut3DBaker.compute`
is the package's LUT baker with one more kernel (Khronos PBR Neutral), and the runtime patches add
`Tonemapper.PBRNeutral` and pick that kernel, so it is baked into the HDR LUT like ACES and Neutral.

### FSR3

FSR3 is an anti-aliasing mode of the layer (`AdvancedUpscaling`), integrated the way Nico de Poel's
FSR3Unity fork of com.unity.postprocessing 3.4.0 does it: the camera renders a shrunken viewport,
everything before the upscaler runs at that render size, FSR3 reconstructs the display size, and
everything after it (bloom, grading) runs at full resolution. The hooks into the layer and the
context are `tools/patches/fsr3.diff`. Depth of field is the exception
(`tools/patches/fsr3c-dof-before-upscale.diff`): it runs before the upscaler, at the render size, because
its CoC comes from the camera's depth, which is at that size and jittered like the picture before
upscaling. After the upscaler the two no longer line up and the blur stops short of hair and other
fine edges. Graphics ran FSR3 after its whole stack, so its DoF was before the upscaler too.

Unity 2018.4 needed four things the fork does not:

- **OnRenderImage on 2018.4.** PPv2 3.0.3 only compiles it on 2019+. Without it Unity's own copy to
  the screen would cut the full-size image down to the shrunken viewport.
- **The viewport is shrunk in LateUpdate, not only in OnPreCull**, and the camera's
  `forceIntoRenderTexture` is off while upscaling. Shrunk in OnPreCull, Unity 2018.4 has already sized
  part of the camera's surfaces for the full viewport and logs "Dimensions of color surface does not
  match dimensions of depth surface" every frame.
- **The FSR3 shader options are fixed in `Assets/FSR/ffx_fsr_unity_common.cginc`.** Compute shader
  keywords only arrived in Unity 2020.1, so every `#pragma multi_compile` in the `.compute` files is
  ignored and only the keyword-less variant is built. That variant reads display-resolution motion
  vectors the library never binds; Unity then skips the accumulate pass and the output is black.
- **Depth is the camera's depth texture** (`BuiltinRenderTextureType.Depth`): 2018.4 cannot bind the
  depth half of the camera target.

FSR3 is switched to SMAA while VR is active: it owns the camera's viewport and target, which a VR
camera's eye textures cannot share.

Captures are rendered natively too (`tools/patches/fsr3b-capture.diff`). Screencap exports a PNG by
rendering the camera once into a texture of the export size; for FSR3 that is one frame with no
history, and DoF has no CoC history either, so hair and DoF edges come out torn. A render that finds
a target texture on the camera in OnPreCull runs with SMAA at full size instead, and the screen keeps
its FSR3 context. Keeping FSR3 in captures would take several warm-up renders at the export size,
with the jitter advancing per render rather than per frame: the Screenshot module's job.

## How it fits together

A **module** is everything one feature needs: it declares its params and implements `Apply`.

```csharp
internal sealed class Vignette : Module
{
    public override string Id => "Vignette";        // its section in presets and scenes
    public override string Name => "Vignette";      // its title in the window
    public override Tab Tab => Tab.PostProcessing;  // which tab it is listed under

    private readonly FloatParam _intensity;

    public Vignette()
    {
        Switch(false);                                              // an on/off switch, off by default
        _intensity = Add(new FloatParam("Intensity", 0.3f, 0f, 1f)); // key, default, min, max
    }

    public override void Apply(RenderContext context)
    {
        var s = context.Get<HS2PostProcessing.Rendering.Vignette>();
        s.enabled.Override(Enabled.Value);
        s.intensity.Override(_intensity.Value);
    }
}
```

From those params alone the window draws the section (slider, value field, reset on double-click),
presets and scenes save and load it, and `Apply` runs at most once a frame, only after a value
changed. **Adding a feature is one new file plus one line in `Plugin.cs`'s module list**; no window,
preset or scene code changes. A tab appears in the window once a module lives in it.

The **look** lives in presets and scenes, not in BepInEx config. A preset is plain text, one INI
section per module:

```ini
[Bloom]
Enabled = true
Intensity = 1.5
```

Keys a build does not know are skipped and keys a preset leaves out fall back to their defaults, so
presets survive params being added or removed. A Studio scene stores the same text. BepInEx config
only holds preferences of the install: hotkeys, the window, the presets folder and the default preset.

**Never rename a module `Id` or a param key once it has shipped**: presets and scenes find values by them.

## Building

Requires Unity **2018.4.11f1** (the game's version), Node.js and MSBuild / Visual Studio.

1. Port the package (only needed when it changes):

   ```
   tar -xzf com.unity.postprocessing-3.0.3.tgz
   node tools/port.js package
   ```

   The tarball is the official one from `https://download.packages.unity.com/com.unity.postprocessing/-/com.unity.postprocessing-3.0.3.tgz`.
   This also recreates `unity/PPSBundle/Packages/com.unity.postprocessing`, which is gitignored.

2. Build the shader bundles (writes `src/HS2PostProcessing/Resources/pps303.unity3d`, and
   `Resources/Graphics/vlights2.unity3d`: Volumetric Lights 2's light and dust shaders without
   keywords, from `Assets/VL2KeywordFree`):

   ```
   Unity.exe -batchmode -quit -projectPath unity/PPSBundle -executeMethod BuildBundle.Build -logFile -
   ```

   The project must stay in **Linear** colour space, as HS2 is: `UNITY_COLORSPACE_GAMMA` is a
   compile-time define, so a bundle built in Gamma bakes PPv2's gamma branches into every shader
   (the uber pass decodes sRGB on the way in and encodes it on the way out, AO and DoF encode
   too), and the whole frame comes out washed out.

   Unity 2018 has room for 256 shader keywords in all and a heavy scene fills it; a shader loaded
   after that loses its keywords and runs its first variant. Shaders built here should choose
   their options with uniforms rather than keywords where they can, as `VL2KeywordFree` does.

3. Build the plugin:

   ```
   msbuild src/HS2PostProcessing/HS2PostProcessing.csproj -t:Restore
   msbuild src/HS2PostProcessing/HS2PostProcessing.csproj -p:Configuration=Release
   ```

   Copy `bin/Release/net48/HS2Graphics.dll` into `BepInEx/plugins`, replacing Graphics' (and any older `HS2PostProcessing.dll`). It needs KKAPI (1.43 or later).

### AI-Shoujo

`src/AIGraphics/AIGraphics.csproj` builds the same sources and resources against AI-Shoujo's libraries
(Unity 2018.2.21) into **`AIGraphics.dll`**, Graphics' assembly name in that game:

```
msbuild src/AIGraphics/AIGraphics.csproj -t:Restore
msbuild src/AIGraphics/AIGraphics.csproj -p:Configuration=Release
```

The project sets the `AI` symbol, which marks the few places the two games differ (`#if AI`): the game's
process name, no H-map name for map light presets, time stopped in the main game while the window is
open, the capture sound, no deferred decals (Graphics never started them there), and the rain's
sub-emitter probability, which is a Unity 2018.3 API. Three of this plugin's types share a name with
types AI-Shoujo keeps outside any namespace (`VolumetricLight`, `VolumetricLightRenderer`,
`AmplifyOcclusionEffect`); the files that use them from another namespace alias them inside their own.

**The AI-Shoujo build compiles but has not been run in the game yet.**

## CI and releases

`.github/workflows/build.yml` builds the plugin on every push and pull request and attaches the DLL to
the run. It has no Unity, so it uses the committed `pps303.unity3d` and fails if it is missing.

`.github/workflows/bundles.yml` builds the shader bundles with Unity 2018.4.11f1 (GameCI's editor
image) whenever `unity/PPSBundle`, `tools/port.js` or the patches change, or when run by hand
(Actions > Bundles > Run workflow). It commits the bundles back to the branch when they changed and
then starts the plugin build on that commit. It needs a Unity licence in the repository's secrets:
`UNITY_LICENSE` (the contents of `Unity_lic.ulf`) for a Personal licence, or `UNITY_SERIAL` for Pro,
plus `UNITY_EMAIL` and `UNITY_PASSWORD`; see https://game.ci/docs/github/activation.

To release, bump `Version` in `src/HS2PostProcessing/Plugin.cs`, commit, then push a matching tag
(`git tag v0.2.0 && git push origin v0.2.0`). The workflow refuses a tag that does not match `Version`.

## Using it

**F5** opens the window (Graphics' key; `Keybind / Keyboard Shortcut` in the config). The rail on the left holds the tabs, with Presets and Settings at its foot;
the open tab's sub-tabs are a column beside the window, or a list under their tab in the rail as
Graphics had them (Settings > Window > Sub-tabs), and an accent dot marks where something is on. Each effect is a card with a switch in front of its name; a card that is off folds
itself, and its reset button shows once something in it changed. Rarely used settings sit under "More
settings" in their card. A number is a track with a knob and a box: press or drag on the track (hold
Shift to move ten times slower), or type into the box. A colour is a swatch with its red, green and blue beside it: click it for the picker, where the three are typed.
A setting's name brightens and gets a dot when it differs from its default; double-click the name to
reset it. The head shows the preset in use (click it to load another), and its magnifier finds a
setting by name across every tab. **Ctrl+F7** switches to the game's own post-processing and back,
for A/B comparison. The window keeps one height and its page scrolls; drag its bottom edge to change
the height (also in Settings > Window). Lights, and other things of the scene, are a list on their
card: pick one to edit it, switch any on or off; presets and scenes keep each one in its own
`[Module @ key]` section. `design/redesign/index.html` is the window's mock.

Settings > Window holds the window's size and colours: a theme (Amber, Ocean, Moss, Rose, Graphite,
Light) or any accent, background and text colour. The canvas scales by a factor rather than
stretching, and is pixel perfect, so the window stays sharp at any resolution and UI scale.

The **Presets** tab saves the current look under a name, loads one with a click, deletes one (click
the cross twice) and picks the default: the preset loaded at startup and for every scene that has no
look of its own. In Studio the look is saved with the scene.

When no named default preset is configured (or it cannot be loaded), the plugin also reads Graphics'
`Resources/defaults/<MODE>.default` beside `HS2Graphics.dll` (or `AIGraphics.dll`). Supported names are
`STUDIO.default`, `MAIN_GAME.default`, `MAKER.default`, `TITLE.default` (NightPool), and
`VR_GAME.default`. These files use Graphics' MessagePack preset format and load the complete look,
without preset filters. An explicit default preset takes priority; a Studio scene's saved look takes
priority over defaults. Missing or unreadable default files fall back to the built-in look.
Studio's `Map/PostVolume_map` is disabled when a map finishes loading, before the look is reapplied,
matching Graphics-full. The log reports `Map Post Process Volume detected. Disabled.` when found.

Depth of field follows the scene or preset. The toolbar button and DOF hotkey only temporarily
hide/restore it while editing; that temporary override is not saved and resets when loading or
clearing a scene. The former `Enable DoF on Start` config option is no longer used or exposed.
The cubemap picker shows four columns of previews, with a draggable vertical scrollbar. Reopening
the picker restores its position and keeps the selected cubemap visible.

Do not run it together with Graphics for now: Graphics manages the game's PostProcessLayer and
volumes, and two stacks on one camera fight over the frame.

## License

The PPv2 code and shaders are Unity's, under the Unity Companion License
(`src/HS2PostProcessing/PostProcessing/LICENSE.md`). The UI kit is Timeline 2.0's, under the MIT
License (`src/HS2PostProcessing/UI/Kit/LICENSE-Timeline.txt`).

### Timeline (Studio, optional)

With Timeline installed, press **T** beside a value, then add that value and keyframes in Timeline.
**T...** in the effect header lists all supported parameters, including hidden/advanced ones.
Float/color/vector interpolate; bool/enum/mask/curve/file selections hold the left key.
Object tracks keep the light/probe they were created for when UI selection changes.
See [Timeline usage and compatibility](docs/TIMELINE_USAGE.md) for saved-camera ownership,
object import limitations, optional dependencies and validation status.
