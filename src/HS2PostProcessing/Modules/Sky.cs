using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HS2PostProcessing.Core;
using HS2PostProcessing.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace HS2PostProcessing.Modules
{
    /// <summary>
    /// A skybox from Graphics' cubemaps folder in place of the map's sky, and the settings of the
    /// one in use.
    ///
    /// A .cube file is an asset bundle holding a "skybox" material (the sky that lights the scene)
    /// and, optionally, "skybox-bg" (the one the camera shows). Graphics' gallery showed the .png of
    /// the same name beside each; so does the window. A plain Skybox/Cubemap is swapped for Graphics'
    /// LUT-based ground projection shader, which adds a projected floor and colour controls. The other
    /// "dynamic" skies (Unity's procedural one, two- and four-colour gradients, a hemisphere and
    /// AIO Sky) are .cube files too, and their own settings show while one is in use.
    ///
    /// Those settings start from the material: picking a sky reads them from it, as Graphics did.
    /// Loading a preset or a scene keeps the values it carries instead, and writes them to the sky.
    /// A pick also puts the Camera module's background on the sky, so the chosen one is not hidden
    /// behind a colour or depth clear. After any change the scene's ambient light and realtime
    /// reflection probes are refreshed, at most four times a second while a value is being dragged.
    /// </summary>
    internal sealed class Sky : Module
    {
        public enum Kind { None, Other, Ground, Procedural, TwoColors, FourColors, Hemisphere, Aio }
        public enum SunDisk { None, Simple, HighQuality }

        public override string Id => "Sky";
        public override string Name => "Skybox";
        public override Tab Tab => Tab.Environment;
        public override string Sub => "Sky";

        private static readonly Dictionary<string, Kind> Shaders = new Dictionary<string, Kind>
        {
            { "Skybox/Cubemap Ground Projection", Kind.Ground },
            { "Skybox/Cubemap Ground Projection Lut", Kind.Ground },
            { "Skybox/Procedural", Kind.Procedural },
            { "SkyBox/Simple Two Colors", Kind.TwoColors },
            { "SkyboxPlus/Gradients", Kind.FourColors },
            { "SkyboxPlus/Hemisphere", Kind.Hemisphere },
            { "AIOsky/V2", Kind.Aio },
        };

        private static readonly Color[] TemperatureTrack = { new Color(0.36f, 0.60f, 1f), Color.white, new Color(1f, 0.68f, 0.30f) };
        private static readonly Color[] TintTrack = { new Color(0.30f, 1f, 0.45f), Color.white, new Color(1f, 0.35f, 0.90f) };
        private static readonly Color[] SaturationTrack = { new Color(0.45f, 0.45f, 0.45f), new Color(0.20f, 0.85f, 0.95f) };

        private static readonly int ExposureId = Shader.PropertyToID("_Exposure");
        private static readonly int RotationId = Shader.PropertyToID("_Rotation");
        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly int Lut3DId = Shader.PropertyToID("_Lut3D");
        private static readonly int Lut3DParamsId = Shader.PropertyToID("_Lut3D_Params");
        private static readonly int SunDiskId = Shader.PropertyToID("_SunDisk");

        /// <summary>A param written to, and read back from, one material property while a sky of its kind is in use.</summary>
        private sealed class Binding
        {
            public Param Param;
            public int Id;
            public Kind Kind;
        }

        private readonly List<Binding> _bindings = new List<Binding>();
        private readonly Func<bool> _ownsBackground;
        private readonly CameraRendering _cameraRendering;

        private readonly FileParam _skybox;
        private readonly BoolParam _enhancedShader;
        private readonly FloatParam _exposure, _rotation;
        /// <summary>Set by a look converted from Graphics: its sky rotation is in the old ground-projection shader's wrong-way convention, to be mirrored once the fixed shader is known to be in use. Hidden; a look of this plugin's own never sets it.</summary>
        private readonly BoolParam _legacyRotation;
        private readonly ColorParam _tint;
        private readonly BoolParam _projection;
        private readonly ChoiceParam<SunDisk> _sunDisk;

        private Material _sky, _background, _mapSky;
        private Material _generatedSky, _generatedBackground;
        private Material _ownedSky, _ownedBackground;
        /// <summary>Set when a look was just read; the first apply after it settles the Enhanced Shader switch a legacy look implies.</summary>
        private bool _lookRead;
        private RenderTexture _skyLut;
        private string _lutSignature;
        private bool _mapSkySaved, _mapHadNoSky;
        private string _loaded = "", _loading;
        private bool _adopt, _refresh, _replaced;
        /// <summary>The shader the loaded .cube's skybox material carries, before any replacement.</summary>
        private string _loadedShader;
        private float _refreshedAt = -10f;
        private Camera _camera;
        private CameraClearFlags _gameFlags;

        /// <param name="ownsBackground">Whether the camera's background is left to the game (and so to the sky), not set by Camera Rendering.</param>
        /// <param name="cameraRendering">The Camera module, whose background a picked sky puts on the sky.</param>
        public Sky(Func<string> folder, Func<bool> ownsBackground, EnvironmentLighting ambient, CameraRendering cameraRendering)
        {
            _ownsBackground = ownsBackground;
            _cameraRendering = cameraRendering;
            _skybox = Add(new FileParam("Skybox", folder, "*.cube", tooltip: "A sky from the cubemaps folder; None keeps the map's own.",
                recursive: true, previews: true, previewAspect: 1f));
            _skybox.Changed += () => _adopt = Preset.Reading == false;
            _enhancedShader = Add(new BoolParam("EnhancedShader", false, "Enhanced Sky Shader",
                "Uses the ground-projection sky shader for plain cubemaps. It adds projection controls but is more expensive."));
            _enhancedShader.Changed += () =>
            {
                if (_sky != null || _loading != null)
                {
                    _adopt = false;
                    _loaded = "";
                    _loading = null;
                    Dirty = true;
                }
            };

            // Graphics had the light the sky gives with the sky's own settings. It is Environment
            // Lighting's value, shown here too while that module is off or takes its light from the sky.
            FloatParam light = ambient.Intensity;
            FloatParam intensity = AddMirror(new FloatParam("AmbientIntensity", light.Default, light.Min, light.Max, light.Format, "Intensity",
                "How strongly the sky lights the scene. This is Environment Lighting's Intensity (Ambient): moving it here switches that on, lit by the sky."))
                .When(() => ambient.Enabled.Value == false || ambient.AmbientSource == EnvironmentLighting.Source.Sky);
            bool following = false;
            light.Changed += () =>
            {
                following = true;
                intensity.Value = light.Value;
                following = false;
            };
            intensity.Changed += () =>
            {
                if (following == false)
                    ambient.SetFromSky(intensity.Value);
            };

            Func<int, bool> has = id => _sky != null && _sky.HasProperty(id);
            _exposure = Add(new FloatParam("Exposure", 1f, 0f, 8f, "0.0", tooltip: "How bright the sky is, and the light it gives.")).When(() => has(ExposureId) || Is(Kind.Ground) && _enhancedShader.Value);
            _rotation = Add(new FloatParam("Rotation", 0f, 0f, 360f, "0", tooltip: "Turns the sky around the vertical axis.")).When(() => has(RotationId));
            _legacyRotation = Add(new BoolParam("LegacySkyRotation", false, "Legacy Sky Rotation",
                "The look came from Graphics, whose ground-projection sky shader turned the sky the wrong way; the rotation is mirrored when the fixed shader takes over.")).When(() => false);
            _tint = Add(new ColorParam("Tint", new Color(0.5f, 0.5f, 0.5f), tooltip: "Multiplies the sky; mid grey leaves it as it is.")).When(() => has(TintId) || Is(Kind.Ground) && _enhancedShader.Value);

            // Ground projection (any plain cubemap)
            _projection = Bind(new BoolParam("GroundProjection", false, "Ground Projection", "Projects the lower half of the sky onto a floor around the scene."), "", Kind.Ground)
                .Under("Ground projection");
            BindF("Horizon", 0f, -1f, 1f, "_Horizon", Kind.Ground).When(() => Is(Kind.Ground) && _projection.Value);
            BindF("Scale", -30f, -50f, 50f, "_Scale", Kind.Ground, "0").When(() => Is(Kind.Ground) && _projection.Value);
            BindF("RotationZ", 0f, -180f, 180f, "_RotationZ", Kind.Ground, "0", "Rotation Z");
            BindF("Temperature", 0f, -100f, 100f, "_Temperature", Kind.Ground, "0").Coloured(TemperatureTrack).Under("Sky colour");
            BindF("TintBalance", 0f, -100f, 100f, "_TintWB", Kind.Ground, "0", "Tint").Coloured(TintTrack);
            BindF("Vibrance", 0f, -1f, 1f, "_Vibrance", Kind.Ground).Coloured(SaturationTrack);
            BindF("Perceptual", 0.5f, 0f, 1f, "_Perceptual", Kind.Ground);
            //BindF("Hue", 0f, -180f, 180f, "_Hue", Kind.Ground, "0");
            BindF("Offset", 0f, 0f, 1f, "_Offset", Kind.Ground);
            BindF("Power", 1f, 0f, 2f, "_Power", Kind.Ground);
            BindF("Slope", 1f, 0f, 2f, "_Slope", Kind.Ground);

            // Unity's procedural sky
            _sunDisk = Bind(new ChoiceParam<SunDisk>("SunDisk", SunDisk.HighQuality, new[] { SunDisk.None, SunDisk.Simple, SunDisk.HighQuality },
                new[] { "None", "Simple", "High Quality" }, "Sun"), "", Kind.Procedural).Under("Procedural sky");
            BindF("SunSize", 0.04f, 0f, 1f, "_SunSize", Kind.Procedural, "0.00", "Sun Size");
            BindF("SunSizeConvergence", 5f, 1f, 10f, "_SunSizeConvergence", Kind.Procedural, "0.00", "Sun Convergence");
            BindF("AtmosphereThickness", 1f, 0f, 5f, "_AtmosphereThickness", Kind.Procedural, "0.00", "Atmosphere");
            BindC("SkyTint", 0x808080, "_SkyTint", Kind.Procedural, "Sky Tint");
            BindC("GroundTint", 0x5E5957, "_GroundColor", Kind.Procedural, "Ground");

            // Two colours
            BindC("ColorA", 0xFFFFFF, "_ColorA", Kind.TwoColors, "Colour A").Under("Two colours");
            BindF("IntensityA", 1f, 0f, 2f, "_IntensityA", Kind.TwoColors, "0.00", "Intensity A");
            BindV("DirectionA", new Vector3(0f, 1f, 0f), "_DirA", Kind.TwoColors, "Direction A");
            BindC("ColorB", 0x404040, "_ColorB", Kind.TwoColors, "Colour B");
            BindF("IntensityB", 1f, 0f, 2f, "_IntensityB", Kind.TwoColors, "0.00", "Intensity B");
            BindV("DirectionB", new Vector3(0f, -1f, 0f), "_DirB", Kind.TwoColors, "Direction B");

            // Four-point gradient
            string[] n = { "1", "2", "3", "4" };
            uint[] colours = { 0xFFFFFF, 0xB0C4DE, 0x808080, 0x404040 };
            Vector3[] directions = { Vector3.up, Vector3.forward, Vector3.right, Vector3.down };
            for (int i = 0; i < 4; ++i)
            {
                Param c = BindC("Color" + n[i], colours[i], "_Color" + n[i], Kind.FourColors, "Colour " + n[i]);
                if (i == 0)
                    c.Under("Four-point gradient");
                BindV("Direction" + n[i], directions[i], "_Direction" + n[i], Kind.FourColors, "Direction " + n[i]);
                BindF("Exponent" + n[i], 1f, 0f, 40f, "_Exponent" + n[i], Kind.FourColors, "0.0", "Exponent " + n[i]);
            }

            // Hemisphere
            BindC("Top", 0x6A93C6, "_TopColor", Kind.Hemisphere, "North Pole").Under("Hemisphere");
            BindC("Middle", 0xC9CED6, "_MiddleColor", Kind.Hemisphere, "Equator");
            BindC("Bottom", 0x4B4A48, "_BottomColor", Kind.Hemisphere, "South Pole");

            // AIO Sky
            const Kind A = Kind.Aio;
            BindC("SunColor", 0xFFF2D9, "_sunColor", A, "Sun Colour").Under("Sun");
            BindF("SunMin", 0.005f, 0f, 0.02f, "_sunMin", A, "0.000", "Sun Min");
            BindF("SunMax", 0.99f, 0.9f, 1f, "_sunMax", A, "0.000", "Sun Max");
            BindF("SunGlow", 0.05f, 0f, 0.2f, "_SunGlow", A, "0.000", "Sun Glow");
            BindF("AtmosphereStart", 0f, -0.2f, 0.2f, "_AtmosphereStart", A, "0.00", "Atmosphere Start").Under("Sky");
            BindF("AtmosphereEnd", 0.5f, 0f, 1f, "_AtmosphereEnd", A, "0.00", "Atmosphere End");
            BindC("DaySky", 0x4A86C8, "_DaySky", A, "Day Sky");
            BindC("DayAtmosphere", 0xA9C8E8, "_DayAtmosphere", A, "Day Atmosphere");
            BindF("DayRange", 0f, -1f, 1f, "_DayRange", A, "0.00", "Day Range");
            BindC("SunsetSky", 0xF08A4B, "_SunSetSky", A, "Sunset Sky");
            BindF("SunsetRange", 0f, -1f, 1f, "_setRange", A, "0.00", "Sunset Range");
            BindC("NightSky", 0x0B1020, "_NightSky", A, "Night Sky");
            BindC("NightAtmosphere", 0x1C2440, "_NightAtmosphere", A, "Night Atmosphere");
            BindF("NightRange", 0f, -1f, 1f, "_nightRange", A, "0.00", "Night Range");
            BindF("CloudsDensitySkyEdge", 0.5f, 0f, 1.5f, "_CloudsDensitySkyEdge", A, "0.00", "Density at Edge").Under("Clouds");
            BindF("CloudsDensity", 0f, -1f, 1f, "_CloudsDensity", A, "0.00", "Density");
            BindF("CloudsThickness", 0.1f, 0.0001f, 0.3f, "_CloudsThickness", A, "0.000", "Thickness");
            BindF("DomeCurved", 0f, -2f, 2f, "_DomeCurved", A, "0.00", "Dome Curve");
            BindF("CloudsScale", 1f, 0f, 5f, "_CloudsScale", A, "0.00", "Scale");
            BindF("DetailScale01", 1f, 0f, 2f, "_DetailScale01", A, "0.00", "Detail Scale 1");
            BindF("DetailScale02", 1f, 0f, 2f, "_DetailScale02", A, "0.00", "Detail Scale 2");
            BindF("DetailScale03", 1f, 0f, 2f, "_DetailScale03", A, "0.00", "Detail Scale 3");
            BindF("SunLightPower", 1f, 0f, 10f, "_SunLightPower", A, "0.00", "Sun Light Power").Under("Day clouds");
            BindC("DayTransmissionColor", 0xFFFFFF, "_DayTransmissionColor", A, "Transmission Colour");
            BindF("DayCloudsTransmission", 1f, 0f, 5f, "_DayCloudsTransmission", A, "0.00", "Transmission");
            BindF("AmbientLight", 0.5f, 0f, 1f, "_AmbientLight", A, "0.00", "Ambient Light");
            BindF("CloudsBrightness", 0f, -1f, 1f, "_CloudsBrightness", A, "0.00", "Brightness");
            BindF("CloudsContract", 0.5f, 0f, 1f, "_CloudsContract", A, "0.00", "Contrast");
            BindC("MoonLight", 0xC8D4FF, "_MoonLight", A, "Moon Light").Under("Night clouds");
            BindF("MoonLightPower", 1f, 0f, 10f, "_MoonLightPower", A, "0.00", "Moon Light Power");
            BindC("NightTransmissionColor", 0x8090B0, "_NightTransmissionColor", A, "Transmission Colour");
            BindF("NightCloudsTransmission", 1f, 0f, 5f, "_NightCloudsTransmission", A, "0.00", "Transmission");
            BindF("NightAmbientLight", 0.2f, 0f, 1f, "_NightAmbientLight", A, "0.00", "Ambient Light");
            BindF("NightCloudsBrightness", 0f, -1f, 1f, "_NightCloudsBrightness", A, "0.00", "Brightness");
            BindF("NightCloudsContract", 0.5f, 0f, 1f, "_NightCloudsContract", A, "0.00", "Contrast");
            BindF("CloudsShadowWeight", 0.5f, 0f, 1f, "_CloudsShadowWeight", A, "0.00", "Shadow Weight").Adv();
            BindF("SunZOffset", 0f, -0.5f, 0.5f, "_SunZoffset", A, "0.00", "Sun Z Offset").Adv();
            BindV("CloudsPan", Vector2.zero, "_CloudsPan", A, "Pan", 2).Under("Clouds animation");
            BindF("CloudsRotation", 0f, 0f, 7f, "_CloudsRotation", A, "0.00", "Rotation");
            BindF("TimeScale", 0.01f, 0f, 0.05f, "_timeScale", A, "0.000", "Time Scale");
            BindF("DistortionTime", 0.01f, 0f, 0.05f, "_DistortionTime", A, "0.000", "Distortion Time");
            BindF("StarScale", 0.25f, 0f, 0.5f, "_BGscale", A, "0.00", "Star Scale").Under("Stars and moon");
            BindF("StarRotate", 0f, -7f, 7f, "_BGRotate", A, "0.00", "Star Rotation");
            BindF("MoonScale", 10f, 1f, 40f, "_moonScale", A, "0.0", "Moon Scale");
            BindV("MoonPosition", new Vector3(0f, 0.5f, 1f), "_MoonPosition", A, "Moon Position");
            BindC("FogColor", 0xB8C4D0, "_FogColor", A, "Fog Colour").Under("Horizon");
            BindF("FogLevel", 0.2f, 0f, 1f, "_FogLevel", A, "0.00", "Fog Level");
            BindC("GroundColor", 0x4B4A48, "_GroundColor", A, "Ground Colour");
            BindF("GroundLevel", 0f, -0.5f, 0.85f, "_GroundLevel", A, "0.00", "Ground Level");
        }

        private bool Is(Kind kind)
        {
            return CurrentKind == kind;
        }

        /// <summary>What kind of sky is in use, by its shader.</summary>
        public Kind CurrentKind
        {
            get
            {
                if (_sky == null)
                    return Kind.None;
                Kind kind;
                return Shaders.TryGetValue(_sky.shader.name, out kind) ? kind : Kind.Other;
            }
        }

        #region Declaring
        private T Bind<T>(T param, string property, Kind kind) where T : Param
        {
            Add(param).When(() => Is(kind));
            _bindings.Add(new Binding { Param = param, Id = property.Length > 0 ? Shader.PropertyToID(property) : 0, Kind = kind });
            return param;
        }

        private FloatParam BindF(string key, float value, float min, float max, string property, Kind kind, string format = "0.00", string label = null)
        {
            return Bind(new FloatParam(key, value, min, max, format, label), property, kind);
        }

        private ColorParam BindC(string key, uint rgb, string property, Kind kind, string label)
        {
            return Bind(new ColorParam(key, ColorParam.Rgb(rgb), label), property, kind);
        }

        private VectorParam BindV(string key, Vector3 value, string property, Kind kind, string label, int size = 3)
        {
            return Bind(new VectorParam(key, value, size, label), property, kind);
        }
        #endregion

        protected override void OnLookReset()
        {
            _lookRead = true;
        }

        public override void Apply(RenderContext context)
        {
            // Older presets had the ground-projection settings but no switch for the replacement
            // shader. Preserve their appearance; a newer preset that explicitly says false wins.
            // Only as a look is read - checking Stated on every apply kept turning the switch back
            // on after the user had turned it off, since Stated survives until the next look.
            if (_lookRead)
            {
                _lookRead = false;
                if (_enhancedShader.Stated == false && _enhancedShader.Value == false && HasLegacyEnhancedSettings())
                    _enhancedShader.Value = true;
            }

            if (_skybox.Value != _loaded && _skybox.Value != _loading)
                Load(_skybox.Value, context);
            if (_sky == null)
            {
                // The look asks for no sky. That is a state of its own - it is what Graphics saved for a
                // scene whose skybox was "No skybox" - not an absence of one, so the map's sky must not
                // be left in place. The default reflection mode is Skybox, so the map's sky becomes what
                // the scene reflects, and a bright one lights shiny things far more on the load where it
                // wins: measured on the owner's scene, the hair came out 68% brighter with its highlights
                // clipped. Kept cleared in Update as well, because the map puts its own back.
                NoSky();
                return;
            }
            // The sky the look names is already in place - a converted look re-read without a reload
            // still carries the flag, and the shader in use is known by now. While another sky is
            // loading the flag waits: _loadedShader and _replaced still describe the previous one.
            if (_loading == null && _loaded == _skybox.Value)
                ConsumeLegacyRotation();
            Write(_sky);
            if (_background != _sky)
                Write(_background);
            BakeSkyLutIfNeeded();
            _refresh = true;
        }

        public override void Update(RenderContext context)
        {
            if (_sky != null)
            {
                // A new camera, or a map that put its own sky back: show ours again.
                if (context.Camera != _camera || RenderSettings.skybox != _sky)
                    Show(context, false);
            }
            else if (RenderSettings.skybox != null)
            {
                // The same when the look asks for no sky at all: the map puts its own back, and this
                // takes it away again.
                NoSky();
            }

            if (_refresh && Time.unscaledTime - _refreshedAt > 0.25f)
            {
                _refresh = false;
                _refreshedAt = Time.unscaledTime;
                DynamicGI.UpdateEnvironment();
                // Every probe that captures, not only those that refresh by themselves: the map's own
                // reflection probe is OnAwake - it renders once when it is created and never again, so
                // it can hold the environment it woke into. Rendering them again once the look is in
                // force is what Graphics did from its load (SkyboxManager.Update = true). Through the
                // probes module, which sees to it that the capture happens with Realtime off as well.
                ReflectionProbes.RenderAll();
            }
        }

        public override string Notice(RenderContext context)
        {
            if (_skybox.Value.Length > 0 && _skybox.Path == null)
                return "\"" + _skybox.Value + "\" is not in the cubemaps folder (" + _skybox.Folder + ").";
            return null;
        }

        #region Loading
        private void Load(string name, RenderContext context)
        {
            if (name.Length == 0)
            {
                _loading = null;
                _loaded = "";
                Hide(context);
                return;
            }
            string path = _skybox.Path;
            if (path == null)
                return;
            _loading = name;
            Plugin.Instance.StartCoroutine(LoadBundle(name, path, context));
        }

        private IEnumerator LoadBundle(string name, string path, RenderContext context)
        {
            AssetBundleCreateRequest request = AssetBundle.LoadFromFileAsync(path);
            yield return request;
            AssetBundle bundle = request.assetBundle;
            if (bundle == null)
            {
                Plugin.Logger.LogWarning("Skybox: could not open " + path);
                if (_loading == name) _loading = null;
                yield break;
            }
            AssetBundleRequest sky = bundle.LoadAssetAsync<Material>("skybox");
            yield return sky;
            AssetBundleRequest background = bundle.LoadAssetAsync<Material>("skybox-bg");
            yield return background;
            // A discarded async load must release its assets, not only its bundle container.
            if (_loading != name || _skybox.Value != name)
            {
                bundle.Unload(true);
                if (_loading == name) _loading = null;
                yield break;
            }
            _loading = null;
            var skyMaterial = sky.asset as Material;
            if (skyMaterial == null)
            {
                Plugin.Logger.LogWarning("Skybox: " + path + " holds no \"skybox\" material.");
                bundle.Unload(true);
                yield break;
            }
            bundle.Unload(false);
            var backgroundMaterial = background.asset as Material ?? skyMaterial;
            ReleaseOwnedOriginals();
            _ownedSky = sky.asset as Material;
            _ownedBackground = background.asset as Material;
            if (_adopt)
            {
                if (skyMaterial.HasProperty(ExposureId))
                    _exposure.Value = skyMaterial.GetFloat(ExposureId);
                if (skyMaterial.HasProperty(TintId))
                    _tint.Value = skyMaterial.GetColor(TintId);
            }
            ReleaseGeneratedResources();
            string originalShader = skyMaterial.shader.name;
            bool replace = _enhancedShader.Value && NeedsGroundShader(skyMaterial);
            if (replace)
            {
                Material replacement = GroundProjection(skyMaterial);
                if (replacement != skyMaterial)
                {
                    skyMaterial = replacement;
                    _generatedSky = replacement;
                }
                if (backgroundMaterial == sky.asset)
                    backgroundMaterial = skyMaterial;
                else
                {
                    replacement = GroundProjection(backgroundMaterial);
                    if (replacement != backgroundMaterial)
                    {
                        backgroundMaterial = replacement;
                        _generatedBackground = replacement;
                    }
                }
            }
            _replaced = replace && _generatedSky != null;
            _loadedShader = originalShader;
            ConsumeLegacyRotation();
            _sky = skyMaterial;
            _background = backgroundMaterial;
            _lutSignature = null;
            _loaded = name;
            Show(context, _adopt);

            // Picked by hand: the sky's own values become the settings. From a preset or a scene:
            // its values go onto the sky.
            if (_adopt)
                Adopt();
            _adopt = false;
            Dirty = true;
        }

        /// <summary>
        /// A converted look's rotation is in the wrong-way convention of Graphics' ground-projection
        /// shader, which Graphics put in place of every plain cubemap sky. Mirror it once the shader in
        /// use is known: a plain cubemap now renders with the fixed shader or Unity's own, both
        /// right-way, either way; a ground-projection one only when it was actually swapped (kept, it
        /// is the old shader still). Anything else kept one convention in both plugins. The look then
        /// reads - and saves - in the new convention. A sky picked by hand takes its values from the
        /// material instead (Adopt), so a pick clears the flag untouched. While the sky has not loaded
        /// yet (or never does), the flag simply waits.
        /// </summary>
        private void ConsumeLegacyRotation()
        {
            if (_legacyRotation.Value == false)
                return;
            _legacyRotation.Value = false;
            if (_adopt)
                return;
            bool wrongWay = _loadedShader == "Skybox/Cubemap" || _loadedShader == "Skybox/Cubemap Ground Projection" && _replaced;
            if (wrongWay)
                _rotation.Value = (360f - _rotation.Value) % 360f;
        }

        private static readonly int HorizonId = Shader.PropertyToID("_Horizon");

        /// <summary>
        /// A plain cubemap sky - Unity's Skybox/Cubemap, or the cut-down "Ground Projection" copy many
        /// .cube files carry, which has none of the projection's properties and renders black.
        /// </summary>
        private static bool NeedsGroundShader(Material m)
        {
            string name = m.shader.name;
            return name == "Skybox/Cubemap" || (name == "Skybox/Cubemap Ground Projection" || name == "Skybox/Cubemap Ground Projection Lut") && m.HasProperty(HorizonId) == false;
        }

        private bool HasLegacyEnhancedSettings()
        {
            if (_projection.Stated)
                return true;
            foreach (Binding binding in _bindings)
                if (binding.Kind == Kind.Ground && binding.Param.Stated)
                    return true;
            return false;
        }

        /// <summary>Graphics' replacement for a plain cubemap sky: the same cubemap, with a projected floor and colour controls.</summary>
        private static Material GroundProjection(Material cubemap)
        {
            if (SystemInfo.supportsComputeShaders == false || SystemInfo.supports3DTextures == false)
                return cubemap;
            Shader shader = Bundles.Load<Shader>("skyboxground_lut.unity3d", "Assets/Hanmen/Shaders/Skybox/groundprojectionlut.shader", false);
            ComputeShader baker = Bundles.Load<ComputeShader>("skylut.unity3d", "Assets/X-PostProcessing/Effects/AgXColor/Shaders/SkyLut3DBaker.compute", false);
            if (baker == null)
                baker = Bundles.LoadAll<ComputeShader>("skylut.unity3d").FirstOrDefault(c => c != null && c.name == "SkyLut3DBaker");
            if (shader == null || baker == null)
            {
                Plugin.Logger.LogWarning("Skybox: Enhanced Sky Shader LUT assets are unavailable; using the original cubemap shader.");
                return cubemap;
            }
            // Only the cubemap sky's own properties are carried over. CopyPropertiesFromMaterial would
            // replace the material's whole property set with the cubemap's, leaving it none of the
            // projection's (read back as missing, rendered black).
            var m = new Material(shader) { name = cubemap.name };
            foreach (string texture in new[] { "_Tex" })
                if (cubemap.HasProperty(texture))
                    m.SetTexture(texture, cubemap.GetTexture(texture));
            if (cubemap.HasProperty(ExposureId))
                m.SetFloat(ExposureId, cubemap.GetFloat(ExposureId));
            if (cubemap.HasProperty(RotationId))
                m.SetFloat(RotationId, cubemap.GetFloat(RotationId));
            if (cubemap.HasProperty(TintId))
                m.SetColor(TintId, cubemap.GetColor(TintId));
            return m;
        }

        private void BakeSkyLutIfNeeded()
        {
            if (_replaced == false || _generatedSky == null || _skyLut == null && EnsureSkyLut() == false)
                return;

            string signature = LutSettingsSignature();
            if (signature == _lutSignature)
            {
                ApplySkyLut(_generatedSky);
                ApplySkyLut(_generatedBackground);
                return;
            }

            ComputeShader baker = Bundles.LoadAll<ComputeShader>("skylut.unity3d").FirstOrDefault(c => c != null && c.name == "SkyLut3DBaker");
            if (baker == null)
                return;
            int kernel;
            try
            {
                kernel = baker.FindKernel("KGenLut3D_Sky");
            }
            catch (Exception e)
            {
                Plugin.Logger.LogError("Skybox: SkyLut3DBaker has no KGenLut3D_Sky kernel: " + e.Message);
                return;
            }

            const int size = 33;
            // The engine converts what the material path gets: in Linear color space a Color
            // property arrives sRGB-to-linear converted and the skybox's [Gamma] _Exposure arrives
            // gamma-to-linear converted. The compute sees raw uniforms, so convert here to match.
            // unity_ColorSpaceDouble is also folded into the filter (the shader must NOT multiply it
            // before the LUT encode - that shifts the HDR range up LogC and clips highlights).
            bool linearSpace = QualitySettings.activeColorSpace == ColorSpace.Linear;
            float colorSpaceDouble = linearSpace ? 4.59479342f : 2f;
            baker.SetTexture(kernel, "_Output", _skyLut);
            baker.SetVector("_Size", new Vector4(size, 1f / (size - 1f), 0f, 0f));
            baker.SetFloat("_Exposure", linearSpace ? Mathf.GammaToLinearSpace(_exposure.Value) : _exposure.Value);
            Vector3 balance = ColorUtilities.ComputeColorBalance(GroundFloat("Temperature"), GroundFloat("TintBalance"));
            baker.SetVector("_ColorBalance", new Vector4(balance.x, balance.y, balance.z, 0f));
            Color filter = (linearSpace ? _tint.Value.linear : _tint.Value) * colorSpaceDouble;
            baker.SetVector("_ColorFilter", new Vector4(filter.r, filter.g, filter.b, filter.a));
            baker.SetVector("_Offset", new Vector4(GroundFloat("Offset"), GroundFloat("Offset"), GroundFloat("Offset"), 0f));
            baker.SetVector("_Power", new Vector4(GroundFloat("Power"), GroundFloat("Power"), GroundFloat("Power"), 0f));
            baker.SetVector("_Slope", new Vector4(GroundFloat("Slope"), GroundFloat("Slope"), GroundFloat("Slope"), 0f));
            baker.SetFloat("_Perceptual", GroundFloat("Perceptual"));
            baker.SetFloat("_ColorBoost", GroundFloat("Vibrance"));
            baker.Dispatch(kernel, Mathf.CeilToInt(size / 8f), Mathf.CeilToInt(size / 8f), Mathf.CeilToInt(size / (SystemInfo.graphicsDeviceType == GraphicsDeviceType.OpenGLES3 ? 2f : 8f)));
            _lutSignature = signature;
            ApplySkyLut(_generatedSky);
            ApplySkyLut(_generatedBackground);
        }

        private bool EnsureSkyLut()
        {
            if (_skyLut != null && _skyLut.IsCreated())
                return true;
            ReleaseLut();
            RenderTextureFormat format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf) ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32;
            _skyLut = new RenderTexture(33, 33, 0, format, RenderTextureReadWrite.Linear)
            {
                name = "Enhanced Sky Shader LUT",
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 0,
                enableRandomWrite = true,
                volumeDepth = 33,
                dimension = TextureDimension.Tex3D,
                autoGenerateMips = false,
                useMipMap = false
            };
            _skyLut.Create();
            return _skyLut.IsCreated();
        }

        private void ApplySkyLut(Material material)
        {
            if (material == null || _skyLut == null)
                return;
            material.SetTexture(Lut3DId, _skyLut);
            material.SetVector(Lut3DParamsId, new Vector2(1f / _skyLut.width, _skyLut.width - 1f));
        }

        private float GroundFloat(string key)
        {
            Param param = Params.FirstOrDefault(p => p.Key == key);
            return param is FloatParam f ? f.Value : 0f;
        }

        private string LutSettingsSignature()
        {
            float[] values = { _exposure.Value, _tint.Value.r, _tint.Value.g, _tint.Value.b, GroundFloat("Temperature"), GroundFloat("TintBalance"), GroundFloat("Vibrance"), GroundFloat("Perceptual"), GroundFloat("Offset"), GroundFloat("Power"), GroundFloat("Slope") };
            return string.Join(";", values.Select(v => v.ToString("R", CultureInfo.InvariantCulture)));
        }

        private void ReleaseLut()
        {
            if (_skyLut == null)
                return;
            _skyLut.Release();
            UnityEngine.Object.Destroy(_skyLut);
            _skyLut = null;
            _lutSignature = null;
        }

        private void ReleaseGeneratedResources()
        {
            if (_generatedSky != null)
                UnityEngine.Object.Destroy(_generatedSky);
            if (_generatedBackground != null && _generatedBackground != _generatedSky)
                UnityEngine.Object.Destroy(_generatedBackground);
            _generatedSky = _generatedBackground = null;
            ReleaseLut();
        }

        /// <summary>
        /// The original materials and cubemaps of the previously loaded .cube. The bundle container is
        /// released with Unload(false), so these assets stay in memory until destroyed - reloading on
        /// every Enhanced toggle leaked a 4K cubemap set per cycle until the game ran out of memory.
        /// </summary>
        private void ReleaseOwnedOriginals()
        {
            var textures = new HashSet<Texture>();
            foreach (Material m in new[] { _ownedSky, _ownedBackground })
            {
                if (m == null)
                    continue;
                if (m.HasProperty("_Tex"))
                {
                    Texture t = m.GetTexture("_Tex");
                    if (t != null)
                        textures.Add(t);
                }
                UnityEngine.Object.Destroy(m);
            }
            foreach (Texture t in textures)
                UnityEngine.Object.Destroy(t);
            _ownedSky = _ownedBackground = null;
        }

        /// <param name="picked">The sky was just chosen by hand, rather than read from a look or put back over the map's.</param>
        private void Show(RenderContext context, bool picked)
        {
            if (_mapSkySaved == false)
            {
                _mapSkySaved = true;
                _mapSky = RenderSettings.skybox;
                _mapHadNoSky = _mapSky == null;
            }
            else if (RenderSettings.skybox != _sky && RenderSettings.skybox != null)
                _mapSky = RenderSettings.skybox;    // the map changed since

            RenderSettings.skybox = _sky;
            // Picking a skybox is a change of where the ambient comes from, and Graphics' SkyboxManager
            // set the ambient mode to Skybox whenever the sky changed. Forcing the mode here is what this
            // cannot do: with the Environment Lighting module on - the owner's scene saves Trilight - the
            // two then write over each other every frame, and the skybox pick appears to do nothing at
            // all. So the source is changed instead, and that module's own Apply puts the mode there.
            //
            // Only for a pick, though. A look that carries both a sky and a gradient means the gradient,
            // and this runs again every time the map puts its own sky back during a load: changing the
            // source then rewrote the look itself, and it only came out right because the look was read
            // a second time afterwards.
            EnvironmentLighting ambient = Ambient();
            if (ambient != null && ambient.Enabled.Value)
            {
                if (picked)
                    ambient.AmbientSource = EnvironmentLighting.Source.Sky;
            }
            else
                RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            // A picked sky is meant to be seen, so the Camera module's background goes to the sky too:
            // a colour, depth or nothing there would hide the one just chosen. As with the ambient
            // source above, only a pick does this - a look's own background stays as it was saved.
            if (picked)
                _cameraRendering.BackgroundToSky();

            Camera camera = context.Camera;
            if (_camera != null && _camera != camera)
                RemoveFrom(_camera);
            _camera = camera;
            if (camera != null)
            {
                Skybox component = camera.GetComponent<Skybox>() ?? camera.gameObject.AddComponent<Skybox>();
                component.enabled = true;
                component.material = _background;
                if (_ownsBackground())
                {
                    _gameFlags = camera.clearFlags == CameraClearFlags.Skybox ? _gameFlags : camera.clearFlags;
                    camera.clearFlags = CameraClearFlags.Skybox;
                }
            }
            MakerBackground(false);
            _refresh = true;
        }

        /// <summary>
        /// The Environment Lighting module, which owns RenderSettings' ambient mode when it is on: the sky
        /// changes that module's source rather than forcing the mode (see Show above).
        /// </summary>
        private static EnvironmentLighting Ambient()
        {
            foreach (Module m in Plugin.Instance.Modules)
            {
                var lighting = m as EnvironmentLighting;
                if (lighting != null)
                    return lighting;
            }
            return null;
        }

        /// <summary>
        /// Clears the sky for a look that asks for none, remembering the map's so it can be put back when
        /// the module is switched off. Idempotent, so it is cheap to assert from Update.
        /// </summary>
        private void NoSky()
        {
            if (_mapSkySaved == false)
            {
                _mapSkySaved = true;
                _mapSky = RenderSettings.skybox;
                _mapHadNoSky = _mapSky == null;
            }
            if (RenderSettings.skybox == null)
                return;
            RenderSettings.skybox = null;
            _sky = _background = null;
            ReleaseGeneratedResources();
            ReleaseOwnedOriginals();
            _camera = null;
            _refresh = true;
        }

        private void Hide(RenderContext context)
        {
            // Also the case where the look asks for no sky: there is nothing of ours to take off the
            // camera, but the map's sky is still ours to put back.
            if (_sky == null && _mapSkySaved == false)
                return;
            _sky = _background = null;
            ReleaseGeneratedResources();
            ReleaseOwnedOriginals();
            RenderSettings.skybox = _mapSky;
            if (_camera != null)
            {
                RemoveFrom(_camera);
                if (_mapHadNoSky && _ownsBackground())
                    _camera.clearFlags = _gameFlags == CameraClearFlags.Skybox ? CameraClearFlags.SolidColor : _gameFlags;
            }
            _camera = null;
            _mapSky = null;
            _mapSkySaved = false;
            MakerBackground(true);
            _refresh = true;
        }

        private static void RemoveFrom(Camera camera)
        {
            Skybox component = camera != null ? camera.GetComponent<Skybox>() : null;
            if (component != null)
                UnityEngine.Object.Destroy(component);
        }

        /// <summary>The character maker's backdrop hides any sky; Graphics switched it off while one was shown.</summary>
        private static void MakerBackground(bool visible)
        {
            if (KKAPI.KoikatuAPI.GetCurrentGameMode() != KKAPI.GameMode.Maker)
                return;
            var maker = UnityEngine.Object.FindObjectOfType<CharaCustom.CharaCustom>();
            Transform background = maker == null ? null : maker.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "p_ai_mi_createBG00_00");
            if (background != null)
                background.gameObject.SetActive(visible);
        }
        #endregion

        #region Material
        private void Write(Material m)
        {
            if (m == null)
                return;
            if (m.HasProperty(ExposureId))
                m.SetFloat(ExposureId, _exposure.Value);
            if (m.HasProperty(RotationId))
                m.SetFloat(RotationId, _rotation.Value);
            if (m.HasProperty(TintId))
                m.SetColor(TintId, _tint.Value);

            Kind kind = Shaders.TryGetValue(m.shader.name, out Kind k) ? k : Kind.Other;
            foreach (Binding b in _bindings)
            {
                if (b.Kind != kind || b.Id == 0 || m.HasProperty(b.Id) == false)
                    continue;
                if (b.Param is FloatParam f)
                    m.SetFloat(b.Id, f.Value);
                else if (b.Param is ColorParam c)
                    m.SetColor(b.Id, c.Value);
                else if (b.Param is VectorParam v)
                {
                    Vector4 old = m.GetVector(b.Id);
                    m.SetVector(b.Id, new Vector4(v[0], v[1], v.Size > 2 ? v[2] : old.z, old.w));
                }
            }

            if (kind == Kind.Ground)
            {
                if (_projection.Value)
                    m.EnableKeyword("_GROUNDPROJECTION");
                else
                    m.DisableKeyword("_GROUNDPROJECTION");
            }
            else if (kind == Kind.Procedural)
            {
                // Unity's procedural sky picks its sun by keyword; the int alone, which Graphics set, is not read.
                m.SetInt(SunDiskId, (int)_sunDisk.Value);
                m.DisableKeyword("_SUNDISK_NONE");
                m.DisableKeyword("_SUNDISK_SIMPLE");
                m.DisableKeyword("_SUNDISK_HIGH_QUALITY");
                m.EnableKeyword(_sunDisk.Value == SunDisk.None ? "_SUNDISK_NONE" : _sunDisk.Value == SunDisk.Simple ? "_SUNDISK_SIMPLE" : "_SUNDISK_HIGH_QUALITY");
            }
        }

        /// <summary>Takes the settings from the sky just picked.</summary>
        private void Adopt()
        {
            Material m = _sky;
            if (m.HasProperty(ExposureId))
                _exposure.Value = m.GetFloat(ExposureId);
            if (m.HasProperty(RotationId))
                _rotation.Value = m.GetFloat(RotationId);
            if (m.HasProperty(TintId))
                _tint.Value = m.GetColor(TintId);

            Kind kind = CurrentKind;
            foreach (Binding b in _bindings)
            {
                if (b.Kind != kind)
                    continue;
                // A plain cubemap just given the ground projection shader holds that shader's raw
                // defaults (a slope of 0 is a black sky). Graphics wrote its own defaults onto it
                // instead, and so does this.
                if (_replaced)
                {
                    b.Param.Reset();
                    continue;
                }
                if (b.Id == 0 || m.HasProperty(b.Id) == false)
                    continue;
                if (b.Param is FloatParam f)
                    f.Value = m.GetFloat(b.Id);
                else if (b.Param is ColorParam c)
                    c.Value = m.GetColor(b.Id);
                else if (b.Param is VectorParam v)
                {
                    Vector4 x = m.GetVector(b.Id);
                    v[0] = x.x;
                    v[1] = x.y;
                    if (v.Size > 2)
                        v[2] = x.z;
                }
            }
            if (kind == Kind.Ground && _replaced == false)
                _projection.Value = (_background ?? m).IsKeywordEnabled("_GROUNDPROJECTION");
            else if (kind == Kind.Procedural && m.HasProperty(SunDiskId))
                _sunDisk.Value = (SunDisk)Mathf.Clamp(m.GetInt(SunDiskId), 0, 2);
        }
        #endregion
    }
}
