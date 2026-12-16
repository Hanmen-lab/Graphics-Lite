using System;
using HS2PostProcessing.Core;
using HS2PostProcessing.Rendering;
using UnityEngine;
using B = HS2PostProcessing.Rendering.Bloom;

namespace HS2PostProcessing.Modules
{
    /// <summary>PPv2 bloom + lens dirt.</summary>
    internal sealed class Bloom : Module
    {
        public override string Id => "Bloom";
        public override string Name => "Bloom";
        public override Tab Tab => Tab.PostProcessing;
        public override string Sub => "Bloom";

        private readonly FloatParam _intensity, _threshold, _softKnee, _diffusion, _anamorphic, _clamp;
        private readonly ColorParam _color;
        private readonly BoolParam _fastMode;
        private readonly FileParam _dirt;
        private readonly FloatParam _dirtIntensity;
        private readonly TextureSlot _dirtTexture = new TextureSlot();

        public Bloom(Func<string> lensDirtFolder)
        {
            Switch(true);
            _intensity = Add(new FloatParam("Intensity", 1f, 0f, 20f));
            _threshold = Add(new FloatParam("Threshold", 1f, 0f, 10f, tooltip: "Brightness (gamma space) above which pixels bloom."));
            _softKnee = Add(new FloatParam("SoftKnee", 0.5f, 0f, 1f, label: "Soft Knee", tooltip: "Makes the transition at the threshold gradual."));
            _diffusion = Add(new FloatParam("Diffusion", 7f, 1f, 10f, "0.0", tooltip: "How far the glow spreads."));
            _color = Add(new ColorParam("Color", Color.white, tooltip: "Tints the glow."));
            _anamorphic = Add(new FloatParam("AnamorphicRatio", 0f, -1f, 1f, label: "Stretch",
                tooltip: "Below 0 stretches the glow sideways, above 0 upwards, like an anamorphic lens."));
            _clamp = Add(new FloatParam("Clamp", 65472f, 1f, 65472f, "0", tooltip: "Caps the brightest pixels, to stop fireflies.")).Adv();
            _fastMode = Add(new BoolParam("FastMode", false, "Fast Mode", "Fewer samples, for slower GPUs.")).Adv();

            _dirt = Add(new FileParam("LensDirt", lensDirtFolder, label: "Lens Dirt", tooltip: "Textures in the lens dirt folder (Settings > Folders).", previews: true)).Under("Lens dirt");
            _dirtIntensity = Add(new FloatParam("DirtIntensity", 1f, 0f, 10f, label: "Intensity")).When(() => _dirt.Value.Length > 0);
        }

        public override void Apply(RenderContext context)
        {
            B s = context.Get<B>();
            s.enabled.Override(Enabled.Value);
            s.intensity.Override(_intensity.Value);
            s.threshold.Override(_threshold.Value);
            s.softKnee.Override(_softKnee.Value);
            s.diffusion.Override(_diffusion.Value);
            s.color.Override(_color.Value);
            s.anamorphicRatio.Override(_anamorphic.Value);
            s.clamp.Override(_clamp.Value);
            s.fastMode.Override(_fastMode.Value);
            Texture2D dirt = _dirtTexture.Load(Enabled.Value ? _dirt.Path : null);
            s.dirtTexture.Override(dirt);
            s.dirtIntensity.Override(dirt != null ? _dirtIntensity.Value : 0f);
        }
    }
}
