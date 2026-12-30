using System;
using System.Collections.Generic;
using System.Linq;
using Aura2API;
using HarmonyLib;
using HS2PostProcessing.Core;
using UnityEngine;

namespace HS2PostProcessing.Modules
{
    /// <summary>
    /// Aura 2 volumetric lighting and fog, from the separate Aura2_Core plugin, as Graphics drove it:
    /// the AuraCamera Hooah puts on the main camera, its base medium and its quality. These
    /// modules exist only when Aura2_Core is installed (see <see cref="AuraSupport"/>); nothing here
    /// is loaded otherwise.
    /// </summary>
    internal sealed class AuraVolumetrics : Module
    {
        public override string Id => "Aura";
        public override string Name => "Aura 2";
        public override Tab Tab => Tab.Lights;
        public override string Sub => "Volumetrics";

        private readonly BoolParam _useDensity, _useScattering, _useAmbient, _useColor, _useTint, _useExtinction, _denoise, _blur, _display;
        private readonly FloatParam _density, _scattering, _ambient, _colorStrength, _tintStrength, _extinction, _farClip, _depthBias, _deviation;
        private readonly ColorParam _color, _tint;
        private readonly ChoiceParam<DenoisingFilterRange> _denoiseRange;
        private readonly ChoiceParam<BlurFilterRange> _blurRange;
        private readonly ChoiceParam<BlurFilterType> _blurType;
        private Camera _appliedCamera;
        private AuraCamera _appliedAura;
        private FrustumSettings _appliedFrustum;
        private int _appliedConfigVersion;

        public AuraVolumetrics()
        {
            Switch(false);
            _useDensity = Add(new BoolParam("UseDensity", true, "Density")).Under("Medium");
            _density = Add(new FloatParam("Density", 0.25f, 0f, 1f, label: "Amount")).When(() => _useDensity.Value);
            _useScattering = Add(new BoolParam("UseScattering", true, "Scattering"));
            _scattering = Add(new FloatParam("Scattering", 0.5f, 0f, 1f, label: "Amount")).When(() => _useScattering.Value);
            _useAmbient = Add(new BoolParam("UseAmbientLighting", true, "Ambient Lighting", "Lights the fog with the scene's ambient light."));
            _ambient = Add(new FloatParam("AmbientLightingStrength", 1f, 0f, 1f, label: "Strength")).When(() => _useAmbient.Value);
            _useColor = Add(new BoolParam("UseColor", false, "Colour", "Fog that glows by itself, in this colour."));
            _color = Add(new ColorParam("Color", Color.cyan * 0.5f, "Glow Colour")).When(() => _useColor.Value);
            _colorStrength = Add(new FloatParam("ColorStrength", 1f, 0f, 1f, label: "Strength")).When(() => _useColor.Value);
            _useTint = Add(new BoolParam("UseTint", false, "Tint", "Tints the light passing through the fog."));
            _tint = Add(new ColorParam("Tint", Color.yellow, "Tint Colour")).When(() => _useTint.Value);
            _tintStrength = Add(new FloatParam("TintStrength", 1f, 0f, 1f, label: "Strength")).When(() => _useTint.Value);
            _useExtinction = Add(new BoolParam("UseExtinction", false, "Extinction", "How quickly light dies out in the fog."));
            _extinction = Add(new FloatParam("Extinction", 0.75f, 0f, 1f, label: "Amount")).When(() => _useExtinction.Value);
            _farClip = Add(new FloatParam("FarClipPlaneDistance", 128f, 0f, 256f, "0", "Distance", "How far the volume reaches.")).Under("Quality");
            _depthBias = Add(new FloatParam("DepthBiasCoefficient", 0.35f, 0f, 1f, label: "Depth Bias"));
            _denoise = Add(new BoolParam("EnableDenoisingFilter", true, "Denoise"));
            _denoiseRange = Add(new ChoiceParam<DenoisingFilterRange>("DenoisingFilterRange", DenoisingFilterRange.TwoNeighbours,
                new[] { DenoisingFilterRange.OneNeighbour, DenoisingFilterRange.TwoNeighbours, DenoisingFilterRange.ThreeNeighbours }, new[] { "1", "2", "3" }, "Denoise Range"))
                .When(() => _denoise.Value);
            _blur = Add(new BoolParam("EnableBlurFilter", true, "Blur"));
            _blurRange = Add(new ChoiceParam<BlurFilterRange>("BlurFilterRange", BlurFilterRange.OneNeighbour,
                new[] { BlurFilterRange.OneNeighbour, BlurFilterRange.ThreeNeighbours, BlurFilterRange.FiveNeighbours }, new[] { "1", "3", "5" }, "Blur Range"))
                .When(() => _blur.Value);
            _blurType = Add(new ChoiceParam<BlurFilterType>("BlurFilterType", BlurFilterType.Box, new[] { BlurFilterType.Box, BlurFilterType.Gaussian },
                new[] { "Box", "Gaussian" }, "Blur Type")).When(() => _blur.Value);
            _deviation = Add(new FloatParam("BlurFilterGaussianDeviation", 0.0025f, 0f, 0.1f, "0.0000", "Gaussian Deviation"))
                .When(() => _blur.Value && _blurType.Value == BlurFilterType.Gaussian);
            _display = Add(new BoolParam("DisplayVolumetricLightingBuffer", false, "Show Buffer", "Shows Aura's lighting buffer, to tune it.")).Adv();
        }

        public override void Apply(RenderContext context)
        {
            AuraCamera aura = context.Camera != null ? context.Camera.GetComponent<AuraCamera>() : null;
            _appliedCamera = context.Camera;
            _appliedAura = aura;
            _appliedConfigVersion = AuraSupport.ConfigVersion;
            _appliedFrustum = null;
            if (aura == null)
                return;
            aura.enabled = Enabled.Value;
            _appliedFrustum = aura.frustumSettings;
            if (Enabled.Value == false || _appliedFrustum == null)
                return;
            AuraBaseSettings b = aura.frustumSettings.BaseSettings;
            if (b != null)
            {
                b.useDensity = _useDensity.Value;
                b.density = _density.Value;
                b.useScattering = _useScattering.Value;
                b.scattering = _scattering.Value;
                b.useAmbientLighting = _useAmbient.Value;
                b.ambientLightingStrength = _ambient.Value;
                b.useColor = _useColor.Value;
                b.color = _color.Value;
                b.colorStrength = _colorStrength.Value;
                b.useTint = _useTint.Value;
                b.tint = _tint.Value;
                b.tintStrength = _tintStrength.Value;
                b.useExtinction = _useExtinction.Value;
                b.extinction = _extinction.Value;
            }
            AuraQualitySettings q = aura.frustumSettings.QualitySettings;
            if (q != null)
            {
                q.displayVolumetricLightingBuffer = _display.Value;
                q.farClipPlaneDistance = _farClip.Value;
                q.depthBiasCoefficient = _depthBias.Value;
                q.EXPERIMENTAL_enableDenoisingFilter = _denoise.Value;
                q.EXPERIMENTAL_denoisingFilterRange = _denoiseRange.Value;
                q.EXPERIMENTAL_enableBlurFilter = _blur.Value;
                q.EXPERIMENTAL_blurFilterRange = _blurRange.Value;
                q.EXPERIMENTAL_blurFilterType = _blurType.Value;
                q.EXPERIMENTAL_blurFilterGaussianDeviation = _deviation.Value;
            }
        }

        public override void Update(RenderContext context)
        {
            Camera camera = context.Camera;
            if (camera == null)
            {
                _appliedCamera = null;
                _appliedAura = null;
                _appliedFrustum = null;
                return;
            }
            if (camera != _appliedCamera || _appliedAura == null)
            {
                // Hooah attaches asynchronously. Only look up the component while waiting.
                Dirty |= camera.GetComponent<AuraCamera>() != null;
                return;
            }
            Dirty |= _appliedFrustum != _appliedAura.frustumSettings
                || _appliedConfigVersion != AuraSupport.ConfigVersion;
        }

        public override string Notice(RenderContext context)
        {
            if (context.Camera != null && context.Camera.GetComponent<AuraCamera>() == null)
                return "Aura 2 has not put its camera component on the main camera yet.";
            return null;
        }
    }

    /// <summary>Aura 2 per light (AuraLight): which lights take part in Aura's volume, and how.</summary>
    internal sealed class AuraLights : ObjectModule<SceneLight>
    {
        private readonly FloatParam _strength, _overridingScattering, _scatteringBias, _outOfPhaseStrength;
        private readonly ChoiceParam<BooleanChoice> _useScattering;
        private readonly BoolParam _overrideScattering, _overrideColor, _outOfPhase, _useShadow, _useCookie;
        private readonly ColorParam _overridingColor, _outOfPhaseColor;
        private readonly FloatParam _cookieStart, _cookieEnd, _cookiePower, _distanceThreshold, _distancePower, _angularThreshold, _angularPower;

        public AuraLights()
        {
            _strength = Add(new FloatParam("Strength", 1f, 0f, 1f)).Each();
            _useScattering = Add(new ChoiceParam<BooleanChoice>("UseScattering", BooleanChoice.Default,
                new[] { BooleanChoice.Default, BooleanChoice.True, BooleanChoice.False }, new[] { "Default", "On", "Off" }, "Scattering")).Each();
            _overrideScattering = Add(new BoolParam("OverrideScattering", false, "Own Scattering")).Each();
            _overridingScattering = Add(new FloatParam("OverridingScattering", 0.5f, 0f, 1f, label: "Scattering")).Each().When(() => _overrideScattering.Value);
            _scatteringBias = Add(new FloatParam("ScatteringBias", 0f, -1f, 1f, label: "Scattering Bias")).Each();
            _overrideColor = Add(new BoolParam("OverrideColor", false, "Own Colour")).Each().Under("Colour");
            _overridingColor = Add(new ColorParam("OverridingColor", Color.white, "Colour")).Each().When(() => _overrideColor.Value);
            _outOfPhase = Add(new BoolParam("EnableOutOfPhaseColor", false, "Out of Phase Colour", "A second colour for light scattered away from the camera.")).Each();
            _outOfPhaseStrength = Add(new FloatParam("OutOfPhaseColorStrength", 0.1f, 0f, 1f, label: "Strength")).Each().When(() => _outOfPhase.Value);
            _outOfPhaseColor = Add(new ColorParam("OutOfPhaseColor", Color.cyan, "Colour")).Each().When(() => _outOfPhase.Value);
            _useShadow = Add(new BoolParam("UseShadow", true, "Shadows")).Each().Under("Shadow and cookie");
            _useCookie = Add(new BoolParam("UseCookie", true, "Cookie")).Each();
            _cookieStart = Add(new FloatParam("CookieFalloffStart", 0.1f, 0f, 1f, label: "Cookie Start")).Each().Adv().When(() => _useCookie.Value);
            _cookieEnd = Add(new FloatParam("CookieFalloffEnd", 0.25f, 0f, 1f, label: "Cookie End")).Each().Adv().When(() => _useCookie.Value);
            _cookiePower = Add(new FloatParam("CookieFalloffPower", 2f, 0.1f, 10f, label: "Cookie Power")).Each().Adv().When(() => _useCookie.Value);
            _distanceThreshold = Add(new FloatParam("DistanceFalloffThreshold", 0.5f, 0f, 1f, label: "Distance Threshold")).Each().Adv();
            _distancePower = Add(new FloatParam("DistanceFalloffPower", 2f, 0.1f, 10f, label: "Distance Power")).Each().Adv();
            _angularThreshold = Add(new FloatParam("AngularFalloffThreshold", 0.8f, 0f, 1f, label: "Angular Threshold")).Each().Adv();
            _angularPower = Add(new FloatParam("AngularFalloffPower", 2f, 0.1f, 10f, label: "Angular Power")).Each().Adv();
        }

        public override string Id => "AuraLights";
        public override string Name => "Aura Lights";
        public override Tab Tab => Tab.Lights;
        public override string Sub => "Volumetrics";

        protected override IEnumerable<SceneLight> FindObjects() { return SceneLight.All().Where(l => l.Light.type != LightType.Area); }
        protected override string KeyOf(SceneLight l) { return l.Key; }
        protected override string NameOf(SceneLight l) { return l.Name + " · " + l.Light.type.ToString().ToLowerInvariant(); }
        protected override bool IsAlive(SceneLight l) { return l.Alive; }
        protected override bool FallbackFits(SceneLight l, string key) { return l.IsAt(key); }

        protected override bool GetOn(SceneLight l)
        {
            AuraLight a = l.Light.GetComponent<AuraLight>();
            return a != null && a.enabled;
        }

        protected override void SetOn(SceneLight l, bool on)
        {
            AuraLight a = l.Light.GetComponent<AuraLight>();
            if (on && a == null)
                a = l.Light.gameObject.AddComponent<AuraLight>();
            if (a != null)
                a.enabled = on;
        }

        protected override void Pull(SceneLight l)
        {
            AuraLight a = l.Light.GetComponent<AuraLight>();
            if (a == null)
            {
                foreach (Param p in Params)
                    p.Reset();
                return;
            }
            _strength.Value = a.strength;
            _useScattering.Value = a.useScattering;
            _overrideScattering.Value = a.overrideScattering;
            _overridingScattering.Value = a.overridingScattering;
            _scatteringBias.Value = a.scatteringBias;
            _overrideColor.Value = a.overrideColor;
            _overridingColor.Value = a.overridingColor;
            _outOfPhase.Value = a.enableOutOfPhaseColor;
            _outOfPhaseStrength.Value = a.outOfPhaseColorStrength;
            _outOfPhaseColor.Value = a.outOfPhaseColor;
            _useShadow.Value = a.useShadow;
            _useCookie.Value = a.useCookie;
            _cookieStart.Value = a.customCookieDistanceFalloffStartThreshold;
            _cookieEnd.Value = a.customCookieDistanceFalloffEndThreshold;
            _cookiePower.Value = a.customCookieDistanceFalloffPower;
            _distanceThreshold.Value = a.customDistanceFalloffThreshold;
            _distancePower.Value = a.customDistanceFalloffPower;
            _angularThreshold.Value = a.customAngularFalloffThreshold;
            _angularPower.Value = a.customAngularFalloffPower;
        }

        protected override void Push(SceneLight l)
        {
            AuraLight a = l.Light.GetComponent<AuraLight>();
            if (a == null)
                return;
            a.strength = _strength.Value;
            a.useScattering = _useScattering.Value;
            a.overrideScattering = _overrideScattering.Value;
            a.overridingScattering = _overridingScattering.Value;
            a.scatteringBias = _scatteringBias.Value;
            a.overrideColor = _overrideColor.Value;
            a.overridingColor = _overridingColor.Value;
            a.enableOutOfPhaseColor = _outOfPhase.Value;
            a.outOfPhaseColorStrength = _outOfPhaseStrength.Value;
            a.outOfPhaseColor = _outOfPhaseColor.Value;
            a.useShadow = _useShadow.Value;
            a.useCookie = _useCookie.Value;
            a.customCookieDistanceFalloffStartThreshold = _cookieStart.Value;
            a.customCookieDistanceFalloffEndThreshold = _cookieEnd.Value;
            a.customCookieDistanceFalloffPower = _cookiePower.Value;
            a.customDistanceFalloffThreshold = _distanceThreshold.Value;
            a.customDistanceFalloffPower = _distancePower.Value;
            a.customAngularFalloffThreshold = _angularThreshold.Value;
            a.customAngularFalloffPower = _angularPower.Value;
        }
    }

    /// <summary>
    /// Whether Aura2_Core is installed, and the Aura modules when it is. Kept apart from the modules,
    /// and their creation out of line, so Aura's types are only loaded when the plugin is there.
    /// </summary>
    internal static class AuraSupport
    {
        internal static int ConfigVersion { get; private set; }

        private static void AfterHooahConfig() => ConfigVersion++;

        public static bool Available
        {
            get
            {
                try
                {
                    return Type.GetType("Aura2API.AuraCamera, Aura2_Core") != null;
                }
                catch
                {
                    return false;
                }
            }
        }

        public static IEnumerable<Module> Modules()
        {
            return Available ? Create() : new Module[0];
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static IEnumerable<Module> Create()
        {
            // Hooah writes its medium defaults after attaching AuraCamera, and again on
            // config deserialization. Reapply the active Graphics preset after that write.
            try
            {
                var manager = AccessTools.TypeByName("HooahComponents.Configuration.AuraConfigManager");
                var update = manager == null ? null : AccessTools.Method(manager, "UpdateConfig", Type.EmptyTypes);
                if (update != null)
                    new Harmony(Plugin.GUID).Patch(update, postfix: new HarmonyMethod(typeof(AuraSupport), nameof(AfterHooahConfig)));
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("Could not observe Hooah Aura configuration changes: " + e.Message);
            }
            return new Module[] { new AuraVolumetrics(), new AuraLights() };
        }
    }
}
