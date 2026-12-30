using HS2PostProcessing.Core;
using HS2PostProcessing.Effects.Skin;
using UnityEngine;

namespace HS2PostProcessing.Modules
{
    /// <summary>
    /// Subsurface scattering for skin, by one of Graphics' two engines (one at a time, as its SSS tab
    /// had them): HSSSS, pre-integrated skin lighting in its own deferred pass with screen-space blur
    /// and translucency; or the older screen-space SSS, which renders the skin's lighting again and
    /// blurs it.
    /// </summary>
    internal sealed class SkinScattering : Module
    {
        public enum Engine { HSSSS, SSS }

        public override string Id => "SkinScattering";
        public override string Name => "Subsurface Scattering";
        public override Tab Tab => Tab.SSS;

        private readonly ChoiceParam<Engine> _engine;

        // HSSSS
        private readonly BoolParam _screenSpace, _blurAlbedo, _bakedThickness;
        private readonly FloatParam _blurRadius, _blurDepthRange, _blurIter, _depthTest, _normalTest, _transWeight, _transShadow, _transDistortion,
            _transFalloff, _thicknessBias, _lutIntensity, _lutBias, _lutScale, _shadowLutBias, _shadowLutScale, _blurWeight;
        private readonly ChoiceParam<DeferredRenderer.LUTProfile> _lut;
        private readonly VectorParam _colorBleed, _absorption;

        // SSS
        private readonly FloatParam _sBlurSize, _sIterations, _sShaderIterations, _sDownscale, _sMaxDistance, _sDitherIntensity, _sDitherScale,
            _sDepthTest, _sNormalTest, _sEdgeOffset, _sProfileColorTest, _sProfileRadiusTest;
        private readonly BoolParam _sPerObject, _sDither, _sEdgeDither, _sFixLeaks, _sProfileTest, _sDebugDistance;
        private readonly ColorParam _sColor;
        private readonly MaskParam _sLayers;
        private readonly ChoiceParam<SSS.ToggleTexture> _sView;

        private readonly CameraComponent<DeferredRenderer> _hssss = new CameraComponent<DeferredRenderer>();
        private readonly CameraComponent<SSS> _sss = new CameraComponent<SSS>();
        private int _version;

        public SkinScattering()
        {
            Switch(false);
            _engine = Add(new ChoiceParam<Engine>("Engine", Engine.HSSSS, new[] { Engine.HSSSS, Engine.SSS }, new[] { "HSSSS", "Screen Space" },
                tooltip: "HSSSS lights skin in its own deferred pass, with translucency. Screen Space renders the skin's lighting again and blurs it."));
            System.Func<bool> h = () => _engine.Value == Engine.HSSSS, s = () => _engine.Value == Engine.SSS;

            // HSSSS, by Graphics' cards.
            _screenSpace = Add(new BoolParam("ScreenSpaceSSS", true, "Screen Space Blur", "Blurs the skin's diffuse light across the screen.")).When(h).Under("Scattering");
            System.Func<bool> hs = () => h() && _screenSpace.Value;
            _blurRadius = Add(new FloatParam("BlurRadius", 50f, 0f, 200f, "0.0", "Blur Radius")).When(hs);
            _blurDepthRange = Add(new FloatParam("BlurDepthRange", 0f, 0f, 5f, label: "Blur Depth Range")).When(hs);
            _blurIter = Add(new FloatParam("BlurIterations", 3f, 1f, 10f, "0", "Blur Iterations")).When(hs);
            _depthTest = Add(new FloatParam("DepthTest", 0.85f, 0f, 1f, label: "Depth Test")).When(hs);
            _normalTest = Add(new FloatParam("NormalTest", 0.85f, 0f, 1f, label: "Normal Test")).When(hs);
            _blurAlbedo = Add(new BoolParam("BlurAlbedo", false, "Blur Albedo")).When(hs);
            _bakedThickness = Add(new BoolParam("BakedThickness", true, "Baked Thickness", "Uses the thickness the skin's textures carry.")).When(h).Under("Translucency");
            _transWeight = Add(new FloatParam("TransWeight", 1f, 0f, 25f, label: "Weight")).When(h);
            _transShadow = Add(new FloatParam("TransShadowWeight", 1f, 0f, 1f, label: "Shadow Weight")).When(h);
            _transDistortion = Add(new FloatParam("TransDistortion", 0.5f, 0f, 1f, label: "Distortion")).When(h);
            _transFalloff = Add(new FloatParam("TransFalloff", 2f, 0f, 10f, label: "Falloff")).When(h);
            _thicknessBias = Add(new FloatParam("ThicknessBias", 0.5f, 0f, 1f, label: "Thickness Bias")).When(() => h() && _bakedThickness.Value == false);
            _absorption = Add(new VectorParam("TransAbsorption", new Vector3(-8f, -48f, -64f), 3, "Absorption", "How strongly red, green and blue are absorbed through thin skin.")).When(h).Adv();
            _lut = Add(new ChoiceParam<DeferredRenderer.LUTProfile>("LutProfile", DeferredRenderer.LUTProfile.none,
                new[] { DeferredRenderer.LUTProfile.none, DeferredRenderer.LUTProfile.nvidia1, DeferredRenderer.LUTProfile.nvidia2 },
                new[] { "None", "NVIDIA 1", "NVIDIA 2" }, "LUT Profile", "The pre-integrated skin lookup: NVIDIA FaceWorks' diffuse, or diffuse and shadow.")).When(h).Under("Skin LUT");
            _lutIntensity = Add(new FloatParam("LutIntensity", 1f, 0f, 1f, label: "Intensity")).When(h);
            _lutBias = Add(new FloatParam("LutBias", 0.5f, 0f, 1f, label: "Bias")).When(h);
            _lutScale = Add(new FloatParam("LutScale", 0.5f, 0f, 1f, label: "Scale")).When(h);
            _shadowLutBias = Add(new FloatParam("ShadowLutBias", 0f, -1f, 1f, label: "Shadow Bias")).When(h);
            _shadowLutScale = Add(new FloatParam("ShadowLutScale", 1f, 0f, 2f, label: "Shadow Scale")).When(h);
            _blurWeight = Add(new FloatParam("BlurWeight", 1f, 0f, 5f, label: "Blur Weight")).When(h);
            _colorBleed = Add(new VectorParam("ColorBleed", new Vector3(0.4f, 0.15f, 0.2f), 3, "Colour Bleed", "Colour bleeding into occlusion.")).When(h).Adv();

            // Screen-space SSS.
            _sBlurSize = Add(new FloatParam("SBlurSize", 2.5f, 0f, 10f, "0.0", "Blur Size")).When(s).Under("Colour");
            _sPerObject = Add(new BoolParam("SProfilePerObject", true, "Profile per Object", "Each object's own scattering colour, from its material.")).When(s);
            _sColor = Add(new ColorParam("SColor", Color.red, label: "Scattering Colour")).When(s);
            _sIterations = Add(new FloatParam("SIterations", 1f, 0f, 10f, "0", "Iterations")).When(s).Under("Rendering");
            _sShaderIterations = Add(new FloatParam("SShaderIterations", 1f, 1f, 20f, "0", "Shader Iterations")).When(s);
            _sDownscale = Add(new FloatParam("SDownscale", 1f, 1f, 4f, "0.0", "Downscale")).When(s);
            _sMaxDistance = Add(new FloatParam("SMaxDistance", 10000f, 0f, 10000f, "0", "Max Distance")).When(s).Adv();
            _sLayers = Add(new MaskParam("SLayers", DefaultLayers(), "Layers", "What the scattering is rendered for.")).When(s).Adv();
            _sDither = Add(new BoolParam("SDither", false, "Dither")).When(s).Under("Dithering");
            _sDitherIntensity = Add(new FloatParam("SDitherIntensity", 0f, 0f, 5f, label: "Dither Intensity")).When(() => s() && _sDither.Value);
            _sDitherScale = Add(new FloatParam("SDitherScale", 1f, 0.1f, 100f, "0.0", "Dither Scale")).When(() => s() && _sDither.Value);
            _sDepthTest = Add(new FloatParam("SDepthTest", 0.3f, 0f, 1f, label: "Depth Test")).When(s).Under("Edge Test").Adv();
            _sNormalTest = Add(new FloatParam("SNormalTest", 0.3f, 0f, 1f, label: "Normal Test")).When(s).Adv();
            _sEdgeDither = Add(new BoolParam("SEdgeDither", false, "Edge Test on Dither")).When(s).Adv();
            _sFixLeaks = Add(new BoolParam("SFixLeaks", false, "Fix Pixel Leaks")).When(s).Adv();
            _sEdgeOffset = Add(new FloatParam("SEdgeOffset", 1.1f, 1f, 1.2f, "0.000", "Leak Normal Test")).When(() => s() && _sFixLeaks.Value).Adv();
            _sProfileTest = Add(new BoolParam("SProfileTest", false, "Profile Test")).When(() => s() && _sPerObject.Value).Adv();
            _sProfileColorTest = Add(new FloatParam("SProfileColorTest", 0.05f, 0f, 1f, label: "Profile Colour Test")).When(() => s() && _sPerObject.Value && _sProfileTest.Value).Adv();
            _sProfileRadiusTest = Add(new FloatParam("SProfileRadiusTest", 0.05f, 0f, 1f, label: "Profile Radius Test")).When(() => s() && _sPerObject.Value && _sProfileTest.Value).Adv();
            _sView = Add(new ChoiceParam<SSS.ToggleTexture>("SViewBuffer", SSS.ToggleTexture.None,
                new[] { SSS.ToggleTexture.None, SSS.ToggleTexture.LightingTex, SSS.ToggleTexture.LightingTexBlurred, SSS.ToggleTexture.ProfileTex },
                new[] { "Off", "Lighting", "Blurred", "Profile" }, "View Buffer")).When(s).Adv().Under("Debug");
            _sDebugDistance = Add(new BoolParam("SDebugDistance", false, "Debug Distance")).When(s).Adv();
        }

        private static int DefaultLayers()
        {
            int mask = 0;
            foreach (string name in new[] { "Default", "Chara", "Map" })
            {
                int layer = LayerMask.NameToLayer(name);
                if (layer >= 0)
                    mask |= 1 << layer;
            }
            return mask != 0 ? mask : 1;
        }

        /// <summary>A still blurs the skin's light at full size (Fullscreen SSS).</summary>
        public override void Capture(CaptureScope c)
        {
            if (Enabled.Value && _engine.Value == Engine.SSS && c.Quality.FullResSss && c.Video == false)
                c.Set(_sDownscale, 1f);
        }

        public override void Apply(RenderContext context)
        {
            ++_version;
            Camera camera = context.Camera;
            bool deferred = camera != null && camera.actualRenderingPath == RenderingPath.DeferredShading;
            DeferredRenderer hssss = _hssss.Sync(context, Enabled.Value && _engine.Value == Engine.HSSSS && deferred);
            if (hssss != null)
            {
                Load(hssss);
                hssss.enabled = true;
            }
            SSS sss = _sss.Sync(context, Enabled.Value && _engine.Value == Engine.SSS);
            if (sss != null)
            {
                Load(sss);
                sss.enabled = true;
            }
            ApplyMirrors();
        }

        /// <summary>Screen-space SSS on the game's own mirror cameras too (Graphics' pale-skin fix).</summary>
        private void ApplyMirrors()
        {
            bool want = Enabled.Value && _engine.Value == Engine.SSS;
            for (int i = 0; i < SSSMirrorHooks.Mirrors.Count; ++i)
            {
                SSS m = SSSMirrorHooks.Mirrors[i];
                if (m == null)
                {
                    SSSMirrorHooks.Mirrors.RemoveAt(i--);
                    continue;
                }
                if (want)
                {
                    Load(m);
                    m.enabled = true;
                }
                else if (m.enabled)
                    m.enabled = false;
            }
        }

        private void Load(DeferredRenderer d)
        {
            d.lutProfile = _lut.Value;
            d.skinLutIntensity = _lutIntensity.Value;
            d.skinLutBias = _lutBias.Value;
            d.skinLutScale = _lutScale.Value;
            d.shadowLutBias = _shadowLutBias.Value;
            d.shadowLutScale = _shadowLutScale.Value;
            d.screenSpaceSSS = _screenSpace.Value;
            d.sssBlurWeight = _blurWeight.Value;
            d.sssBlurRadius = _blurRadius.Value;
            d.sssBlurDepthRange = _blurDepthRange.Value;
            d.normalTest = _normalTest.Value;
            d.depthTest = _depthTest.Value;
            d.sssBlurIter = Mathf.RoundToInt(_blurIter.Value);
            d.sssBlurAlbedo = _blurAlbedo.Value;
            d.colorBleedWeights = new Vector3(_colorBleed[0], _colorBleed[1], _colorBleed[2]);
            d.transAbsorption = new Vector3(_absorption[0], _absorption[1], _absorption[2]);
            d.bakedThickness = _bakedThickness.Value;
            d.transWeight = _transWeight.Value;
            d.transShadowWeight = _transShadow.Value;
            d.transDistortion = _transDistortion.Value;
            d.transFalloff = _transFalloff.Value;
            d.thicknessBias = _thicknessBias.Value;
            // Everything again, command buffers included: Graphics only refreshed the values, so
            // switching the screen-space blur on or off kept the old buffers.
            if (d.isActiveAndEnabled)
                d.UpdateSkinSettings();
            else
                d.MarkDirty();
        }

        private void Load(SSS s)
        {
            s.ProfilePerObject = _sPerObject.Value;
            s.sssColor = _sColor.Value;
            s.ScatteringRadius = _sBlurSize.Value;
            s.ScatteringIterations = Mathf.RoundToInt(_sIterations.Value);
            s.ShaderIterations = Mathf.RoundToInt(_sShaderIterations.Value);
            s.Downsampling = Mathf.Max(1f, _sDownscale.Value);
            s.maxDistance = Mathf.RoundToInt(_sMaxDistance.Value);
            s.SSS_Layer = _sLayers.Value;
            s.Dither = _sDither.Value;
            s.DitherIntensity = _sDitherIntensity.Value;
            s.DitherScale = _sDitherScale.Value;
            s.toggleTexture = _sView.Value;
            s.DepthTest = _sDepthTest.Value;
            s.NormalTest = _sNormalTest.Value;
            s.DitherEdgeTest = _sEdgeDither.Value;
            s.FixPixelLeaks = _sFixLeaks.Value;
            s.EdgeOffset = _sEdgeOffset.Value;
            s.UseProfileTest = _sProfileTest.Value;
            s.ProfileColorTest = _sProfileColorTest.Value;
            s.ProfileRadiusTest = _sProfileRadiusTest.Value;
            s.DebugDistance = _sDebugDistance.Value;
        }

        public override void Update(RenderContext context)
        {
            Camera camera = context.Camera;
            bool deferred = camera != null && camera.actualRenderingPath == RenderingPath.DeferredShading;
            bool hssss = Enabled.Value && _engine.Value == Engine.HSSSS && deferred;
            if (_hssss.Stale(context, hssss) || hssss != (_hssss.Component != null && _hssss.Component.enabled)
                || _sss.Stale(context, Enabled.Value && _engine.Value == Engine.SSS))
                Dirty = true;
        }

        public override string Notice(RenderContext context)
        {
            Camera camera = context.Camera;
            if (Enabled.Value && _engine.Value == Engine.HSSSS && camera != null && camera.actualRenderingPath != RenderingPath.DeferredShading)
                return "HSSSS needs the Deferred rendering path (Settings tab).";
            return null;
        }
    }

    /// <summary>
    /// What the skin shaders read whatever engine runs (Graphics' "Enable Global Settings"): how much
    /// of the scattering colour shows, its strength and the light through thin skin. The switch says
    /// whether these replace the shaders' own; the values are written either way, as Graphics did.
    /// </summary>
    internal sealed class SkinSettings : Module
    {
        public override string Id => "Skin";
        public override string Name => "Skin Settings";
        public override Tab Tab => Tab.SSS;

        private readonly FloatParam _opacity, _saturation, _intensity, _ambient, _direct, _scale;

        public SkinSettings()
        {
            Switch(false);
            _opacity = Add(new FloatParam("SubsurfaceAlbedoOpacity", 0.35f, 0f, 1f, label: "Subsurface Opacity"));
            _saturation = Add(new FloatParam("SubsurfaceAlbedoSaturation", 1f, 0f, 1f, label: "Subsurface Saturation"));
            _intensity = Add(new FloatParam("SSSIntensity", 1.3f, 0f, 10f, "0.0", "Skin Intensity"));
            _ambient = Add(new FloatParam("TransAmbient", 0.2f, 0f, 1f, label: "Ambient Translucency"));
            _direct = Add(new FloatParam("TransDirect", 1f, 0f, 1f, label: "Direct Translucency"));
            _scale = Add(new FloatParam("ScatteringScale", 0.5f, 0f, 1f, label: "Scattering Scale")).Adv();
        }

        public override void Apply(RenderContext context)
        {
            Shader.SetGlobalInt("SSSGlobals", Enabled.Value ? 1 : 0);
            Shader.SetGlobalFloat("SubsurfaceAlbedoOpacity", _opacity.Value);
            Shader.SetGlobalFloat("SubsurfaceAlbedoSaturation", _saturation.Value);
            Shader.SetGlobalFloat("SSSIntensity", _intensity.Value);
            Shader.SetGlobalFloat("TransAmbient", _ambient.Value);
            Shader.SetGlobalFloat("TransDirect", _direct.Value);
            Shader.SetGlobalFloat("ScatteringScale", _scale.Value);
        }

        /// <summary>
        /// These are global shader values, so another plugin or the game can write them after this
        /// module has - and this module only writes them when its look is applied, which for a disabled
        /// one is once. The switch especially must not stay on: left at 1 the skin shaders keep
        /// scattering light nobody asked for, which is coloured light bleeding through a character where
        /// a shadow belongs, and it is what made a light look stuck until something re-applied the look.
        /// Putting back this module's own values each frame is not the same as putting the look back: a
        /// value the user sets goes through the parameter, so it already agrees.
        /// </summary>
        public override void Update(RenderContext context)
        {
            int globals = Enabled.Value ? 1 : 0;
            if (Shader.GetGlobalInt("SSSGlobals") != globals
                || Mathf.Approximately(Shader.GetGlobalFloat("SubsurfaceAlbedoOpacity"), _opacity.Value) == false
                || Mathf.Approximately(Shader.GetGlobalFloat("SubsurfaceAlbedoSaturation"), _saturation.Value) == false
                || Mathf.Approximately(Shader.GetGlobalFloat("SSSIntensity"), _intensity.Value) == false
                || Mathf.Approximately(Shader.GetGlobalFloat("TransAmbient"), _ambient.Value) == false
                || Mathf.Approximately(Shader.GetGlobalFloat("TransDirect"), _direct.Value) == false
                || Mathf.Approximately(Shader.GetGlobalFloat("ScatteringScale"), _scale.Value) == false)
                Apply(context);
        }
    }
}
