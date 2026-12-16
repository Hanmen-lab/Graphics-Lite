using System;
using HS2PostProcessing.Core;
using HS2PostProcessing.Rendering;
using UnityEngine;

namespace HS2PostProcessing.Modules
{
    [Serializable, PostProcess(typeof(ModuleEffectRenderer<ClippingEffect>), PostProcessEvent.AfterStack, "HS2/Show Clipping")]
    internal sealed class ClippingEffect : ModuleEffect { }

    /// <summary>Paints crushed shadows blue and blown highlights red, to grade by (Graphics' Debug Colors).</summary>
    internal sealed class ShowClipping : Module
    {
        public override string Id => "Clipping";
        public override string Name => "Show Clipping";
        public override Tab Tab => Tab.PostProcessing;
        public override string Sub => "Color";

        private static readonly int ShadowThresholdId = Shader.PropertyToID("_ShadowThreshold"), HighlightThresholdId = Shader.PropertyToID("_HighlightThreshold"),
            ShadowColor = Shader.PropertyToID("_ShadowColor"), HighlightColor = Shader.PropertyToID("_HighlightColor"),
            ShowShadowsId = Shader.PropertyToID("_ShowShadows"), ShowHighlightsId = Shader.PropertyToID("_ShowHighlights");
        private readonly FloatParam _shadowThreshold, _highlightThreshold;
        private readonly BoolParam _shadows, _highlights;

        public ShowClipping()
        {
            Switch(false);
            _shadows = Add(new BoolParam("ShowShadows", true, "Shadows", "Paint crushed shadows blue."));
            _shadowThreshold = Add(new FloatParam("ShadowThreshold", 0.001f, 0.001f, 0.1f, "0.000", label: "Shadow Limit")).When(() => _shadows.Value);
            _highlights = Add(new BoolParam("ShowHighlights", true, "Highlights", "Paint blown highlights red."));
            _highlightThreshold = Add(new FloatParam("HighlightThreshold", 0.95f, 0.9f, 1f, "0.000", label: "Highlight Limit")).When(() => _highlights.Value);
            ModuleEffects.Register<ClippingEffect>(Render);
        }

        public override void Apply(RenderContext context)
        {
            context.Get<ClippingEffect>().enabled.Override(Enabled.Value);
        }

        private void Render(PostProcessRenderContext context)
        {
            Shader shader = Bundles.Load<Shader>("clipping.unity3d", "Assets/ClippingOverlay/Shaders/ClippingOverlayPPS.shader");
            if (shader == null)
            {
                ModuleEffects.PassThrough(context);
                return;
            }
            PropertySheet sheet = context.propertySheets.Get(shader);
            sheet.properties.SetFloat(ShadowThresholdId, _shadowThreshold.Value);
            sheet.properties.SetFloat(HighlightThresholdId, _highlightThreshold.Value);
            sheet.properties.SetColor(ShadowColor, Color.blue);
            sheet.properties.SetColor(HighlightColor, Color.red);
            sheet.properties.SetFloat(ShowShadowsId, _shadows.Value ? 1f : 0f);
            sheet.properties.SetFloat(ShowHighlightsId, _highlights.Value ? 1f : 0f);
            context.command.BlitFullscreenTriangle(context.source, context.destination, sheet, 0);
        }
    }
}
