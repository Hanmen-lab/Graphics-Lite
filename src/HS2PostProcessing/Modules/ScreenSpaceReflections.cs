using System;
using HS2PostProcessing.Core;
using HS2PostProcessing.Rendering;
using UnityEngine;

namespace HS2PostProcessing.Modules
{
    /// <summary>
    /// PPv2 screen space reflections.
    /// </summary>
    internal sealed class ScreenSpaceReflections : Module
    {
        public override string Id => "SSR";
        public override string Name => "Screen Space Reflections";
        public override Tab Tab => Tab.Reflections;
        public override string Sub => "Screen Space";

        private readonly ChoiceParam<ScreenSpaceReflectionPreset> _preset;
        private readonly FloatParam _steps, _thickness, _distance, _fade, _vignette;
        private readonly ChoiceParam<ScreenSpaceReflectionResolution> _resolution;

        public ScreenSpaceReflections()
        {
            Switch(false);
            _preset = Add(new ChoiceParam<ScreenSpaceReflectionPreset>("Preset", ScreenSpaceReflectionPreset.Medium,
                new[]
                {
                    ScreenSpaceReflectionPreset.Lower, ScreenSpaceReflectionPreset.Low, ScreenSpaceReflectionPreset.Medium, ScreenSpaceReflectionPreset.High,
                    ScreenSpaceReflectionPreset.Higher, ScreenSpaceReflectionPreset.Ultra, ScreenSpaceReflectionPreset.Overkill, ScreenSpaceReflectionPreset.Custom,
                },
                new[] { "Lower", "Low", "Medium", "High", "Higher", "Ultra", "Overkill", "Custom" },
                label: "Quality"));
            Func<bool> custom = () => _preset.Value == ScreenSpaceReflectionPreset.Custom;
            _steps = Add(new FloatParam("MaxIterations", 64f, 0f, 256f, "0", label: "Steps")).When(custom);
            _thickness = Add(new FloatParam("Thickness", 8f, 1f, 64f, "0.0")).When(custom);
            _resolution = Add(new ChoiceParam<ScreenSpaceReflectionResolution>("Resolution", ScreenSpaceReflectionResolution.FullSize,
                new[] { ScreenSpaceReflectionResolution.Downsampled, ScreenSpaceReflectionResolution.FullSize, ScreenSpaceReflectionResolution.Supersampled },
                new[] { "Half", "Full", "Double" })).When(custom);
            _distance = Add(new FloatParam("MaxDistance", 100f, 1f, 1000f, "0", label: "Distance", tooltip: "How far reflections are traced, in metres."));
            _fade = Add(new FloatParam("DistanceFade", 0.5f, 0f, 1f, label: "Distance Fade"));
            _vignette = Add(new FloatParam("EdgeFade", 0.5f, 0f, 1f, label: "Edge Fade", tooltip: "Fades reflections near the screen's edges, where they run out of picture."));
        }

        /// <summary>A still traces reflections at full size: Overkill (Hi-Res SSR).</summary>
        public override void Capture(CaptureScope c)
        {
            if (Enabled.Value == false || c.Quality.HiResSsr == false || c.Video)
                return;
            if (c.Width > c.ScreenWidth)
            {
                // A capture rendered larger than the screen (CTAA's supersampling, Screencap's rate)
                // already traces at full size: Overkill's Supersampled on top of it squares the
                // buffers to twice the frame's power of two - four 8192x8192 targets, 2.2 GB, at an
                // 8K render, which pushed a 16 GB card into shared memory for every frame of the
                // warm-up. Overkill's steps and thickness at full size keep its look at a quarter of that.
                c.Set(_preset, ScreenSpaceReflectionPreset.Custom);
                c.Set(_steps, 128f);
                c.Set(_thickness, 12f);
                c.Set(_resolution, ScreenSpaceReflectionResolution.FullSize);
            }
            else
                c.Set(_preset, ScreenSpaceReflectionPreset.Overkill);
        }

        public override void Apply(RenderContext context)
        {
            bool on = Enabled.Value;
            var s = context.Get<Rendering.ScreenSpaceReflections>();
            s.enabled.Override(on);
            s.preset.Override(_preset.Value);
            s.maximumIterationCount.Override(Mathf.RoundToInt(_steps.Value));
            s.thickness.Override(_thickness.Value);
            s.resolution.Override(_resolution.Value);
            s.maximumMarchDistance.Override(_distance.Value);
            s.distanceFade.Override(_fade.Value);
            s.vignette.Override(_vignette.Value);
        }

        public override string Notice(RenderContext context)
        {
            Camera camera = context.Camera;
            if (Enabled.Value && camera != null && camera.actualRenderingPath != RenderingPath.DeferredShading)
                return "Screen space reflections need the Deferred rendering path (Settings tab).";
            return null;
        }
    }
}
