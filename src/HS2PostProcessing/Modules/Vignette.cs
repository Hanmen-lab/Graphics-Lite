using HS2PostProcessing.Core;
using UnityEngine;
using V = HS2PostProcessing.Rendering.Vignette;

namespace HS2PostProcessing.Modules
{
    internal sealed class Vignette : Module
    {
        public override string Id => "Vignette";
        public override string Name => "Vignette";
        public override Tab Tab => Tab.PostProcessing;
        public override string Sub => "Lens";

        private readonly ChoiceParam<HS2PostProcessing.Rendering.VignetteMode> _mode;
        private readonly FloatParam _intensity, _smoothness, _roundness, _centerX, _centerY, _opacity;
        private readonly ColorParam _color;
        private readonly BoolParam _rounded;

        public Vignette()
        {
            Switch(false);
            // Masked is PPv2's mask mode as Graphics left it: Graphics never loaded a mask, and PPv2
            // draws no masked vignette without one, so a scene saved in Masked mode shows none.
            _mode = Add(new ChoiceParam<HS2PostProcessing.Rendering.VignetteMode>("Mode", HS2PostProcessing.Rendering.VignetteMode.Classic,
                new[] { HS2PostProcessing.Rendering.VignetteMode.Classic, HS2PostProcessing.Rendering.VignetteMode.Masked },
                new[] { "Classic", "Masked" })).Adv();
            _intensity = Add(new FloatParam("Intensity", 0.3f, 0f, 1f));
            _smoothness = Add(new FloatParam("Smoothness", 0.2f, 0.01f, 1f));
            _roundness = Add(new FloatParam("Roundness", 1f, 0f, 1f));
            _color = Add(new ColorParam("Color", Color.black)).Adv();
            _rounded = Add(new BoolParam("Rounded", false, tooltip: "A circle whatever the screen shape.")).Adv();
            _centerX = Add(new FloatParam("CenterX", 0.5f, 0f, 1f, label: "Center X")).Adv();
            _centerY = Add(new FloatParam("CenterY", 0.5f, 0f, 1f, label: "Center Y")).Adv();
            _opacity = Add(new FloatParam("Opacity", 1f, 0f, 1f)).Adv().When(() => _mode.Value == HS2PostProcessing.Rendering.VignetteMode.Masked);
        }

        public override void Apply(RenderContext context)
        {
            V s = context.Get<V>();
            s.enabled.Override(Enabled.Value);
            s.mode.Override(_mode.Value);
            s.opacity.Override(_opacity.Value);
            s.intensity.Override(_intensity.Value);
            s.smoothness.Override(_smoothness.Value);
            s.roundness.Override(_roundness.Value);
            s.color.Override(_color.Value);
            s.rounded.Override(_rounded.Value);
            s.center.Override(new Vector2(_centerX.Value, _centerY.Value));
        }
    }
}
