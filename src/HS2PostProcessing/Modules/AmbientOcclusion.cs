using HS2PostProcessing.Core;
using HS2PostProcessing.Rendering;
using UnityEngine;
using AO = HS2PostProcessing.Rendering.AmbientOcclusion;

namespace HS2PostProcessing.Modules
{
    internal sealed class AmbientOcclusion : Module
    {
        public override string Id => "AmbientOcclusion";
        public override string Name => "Ambient Occlusion";
        public override Tab Tab => Tab.GlobalIllumination;
        public override string Sub => "Occlusion";

        private readonly ChoiceParam<AmbientOcclusionMode> _mode;
        private readonly FloatParam _intensity, _thickness, _radius, _direct, _noiseFilter, _blur, _upsample;
        private readonly ChoiceParam<AmbientOcclusionQuality> _quality;
        private readonly ColorParam _color;
        private readonly BoolParam _ambientOnly;

        public AmbientOcclusion()
        {
            Switch(true);
            _mode = Add(new ChoiceParam<AmbientOcclusionMode>("Mode", AmbientOcclusionMode.MultiScaleVolumetricObscurance,
                new[] { AmbientOcclusionMode.MultiScaleVolumetricObscurance, AmbientOcclusionMode.ScalableAmbientObscurance },
                new[] { "Multi-Scale", "Scalable" },
                tooltip: "Multi-Scale is better on characters. Scalable is cheaper and has a radius."));
            _intensity = Add(new FloatParam("Intensity", 0.5f, 0f, 4f));
            _thickness = Add(new FloatParam("Thickness", 1f, 1f, 10f,
                tooltip: "How deep occluders are assumed to be. Higher darkens creases further from the edge."))
                .When(() => _mode.Value == AmbientOcclusionMode.MultiScaleVolumetricObscurance);
            _radius = Add(new FloatParam("Radius", 0.25f, 0.01f, 10f))
                .When(() => _mode.Value == AmbientOcclusionMode.ScalableAmbientObscurance);
            _quality = Add(new ChoiceParam<AmbientOcclusionQuality>("Quality", AmbientOcclusionQuality.Medium,
                new[] { AmbientOcclusionQuality.Lowest, AmbientOcclusionQuality.Low, AmbientOcclusionQuality.Medium, AmbientOcclusionQuality.High, AmbientOcclusionQuality.Ultra },
                new[] { "Lowest", "Low", "Medium", "High", "Ultra" }, tooltip: "Samples per pixel."))
                .When(() => _mode.Value == AmbientOcclusionMode.ScalableAmbientObscurance);
            _direct = Add(new FloatParam("DirectLighting", 0f, 0f, 1f, label: "Direct Lighting",
                tooltip: "How much the occlusion also darkens directly lit surfaces."));
            _color = Add(new ColorParam("Color", Color.black, tooltip: "The colour occlusion darkens towards.")).Adv();
            _ambientOnly = Add(new BoolParam("AmbientOnly", true, "Ambient Only",
                "Darken only ambient light, not direct light. Needs Deferred and HDR.")).Adv();
            System.Func<bool> msvo = () => _mode.Value == AmbientOcclusionMode.MultiScaleVolumetricObscurance;
            _noiseFilter = Add(new FloatParam("NoiseFilterTolerance", 0f, -8f, 0f, label: "Noise Filter Tolerance",
                tooltip: "Lower filters noise more, at the cost of detail.")).Adv().When(msvo);
            _blur = Add(new FloatParam("BlurTolerance", -4.6f, -8f, -1f, label: "Blur Tolerance",
                tooltip: "How much depth differences keep the blur from crossing edges.")).Adv().When(msvo);
            _upsample = Add(new FloatParam("UpsampleTolerance", -12f, -12f, -1f, label: "Upsample Tolerance",
                tooltip: "How much depth differences keep the upsampling from crossing edges.")).Adv().When(msvo);
        }

        /// <summary>Screencap's Disable AO: supersampling makes this AO band.</summary>
        public override void Capture(CaptureScope c)
        {
            if (c.DisableAo)
                c.Set(Enabled, false);
        }

        public override void Apply(RenderContext context)
        {
            AO s = context.Get<AO>();
            s.enabled.Override(Enabled.Value);
            s.mode.Override(_mode.Value);
            s.intensity.Override(_intensity.Value);
            s.thicknessModifier.Override(_thickness.Value);
            s.radius.Override(_radius.Value);
            s.quality.Override(_quality.Value);
            s.noiseFilterTolerance.Override(_noiseFilter.Value);
            s.blurTolerance.Override(_blur.Value);
            s.upsampleTolerance.Override(_upsample.Value);
            s.directLightingStrength.Override(_direct.Value);
            s.color.Override(_color.Value);
            s.ambientOnly.Override(_ambientOnly.Value);
        }
    }
}
