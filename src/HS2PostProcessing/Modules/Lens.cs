using HS2PostProcessing.Core;
using HS2PostProcessing.Rendering;
using UnityEngine;

namespace HS2PostProcessing.Modules
{
    /// <summary>Exposure that adapts to the brightness of the picture, as an eye does.</summary>
    internal sealed class AutoExposure : Module
    {
        public override string Id => "AutoExposure";
        public override string Name => "Auto Exposure";
        public override Tab Tab => Tab.PostProcessing;
        public override string Sub => "Color";

        private readonly FloatParam _key, _min, _max, _up, _down, _low, _high;
        private readonly ChoiceParam<EyeAdaptation> _adaptation;

        public AutoExposure()
        {
            Switch(false);
            _key = Add(new FloatParam("Compensation", 1f, 0f, 4f, tooltip: "The brightness the eye adapts to. 1 is middle grey."));
            _min = Add(new FloatParam("MinEV", -3f, -9f, 9f, "0.0", label: "Darkest (EV)", tooltip: "Exposure never goes below this."));
            _max = Add(new FloatParam("MaxEV", 3f, -9f, 9f, "0.0", label: "Brightest (EV)", tooltip: "Exposure never goes above this."));
            _adaptation = Add(new ChoiceParam<EyeAdaptation>("Adaptation", EyeAdaptation.Progressive,
                new[] { EyeAdaptation.Progressive, EyeAdaptation.Fixed }, new[] { "Progressive", "Instant" },
                tooltip: "Progressive adapts over time; Instant jumps at once."));
            _up = Add(new FloatParam("SpeedUp", 2f, 0f, 10f, label: "To Bright")).When(() => _adaptation.Value == EyeAdaptation.Progressive);
            _down = Add(new FloatParam("SpeedDown", 1f, 0f, 10f, label: "To Dark")).When(() => _adaptation.Value == EyeAdaptation.Progressive);
            _low = Add(new FloatParam("FilterLow", 50f, 1f, 99f, "0", label: "Ignore Darkest %",
                tooltip: "The darkest share of the picture left out of the average.")).Adv();
            _high = Add(new FloatParam("FilterHigh", 95f, 1f, 99f, "0", label: "Ignore Above %",
                tooltip: "The brightest share above this percentile left out of the average.")).Adv();
        }

        public override void Apply(RenderContext context)
        {
            var s = context.Get<Rendering.AutoExposure>();
            s.enabled.Override(Enabled.Value);
            s.keyValue.Override(_key.Value);
            // PPv2's own AutoExposure swaps a reversed range (min > max), and Graphics 2.x scenes are saved
            // that way (e.g. min -1.21 / max -1.94). Clamping max up to min collapsed the range to one value,
            // so the exposure could no longer lift a dark scene: 2.x scenes came out much darker than on 2.x.
            s.minLuminance.Override(Mathf.Min(_min.Value, _max.Value));
            s.maxLuminance.Override(Mathf.Max(_min.Value, _max.Value));
            s.eyeAdaptation.Override(_adaptation.Value);
            s.speedUp.Override(_up.Value);
            s.speedDown.Override(_down.Value);
            s.filtering.Override(new Vector2(Mathf.Min(_low.Value, _high.Value), _high.Value));
        }
    }

    internal sealed class ChromaticAberration : Module
    {
        public override string Id => "ChromaticAberration";
        public override string Name => "Chromatic Aberration";
        public override Tab Tab => Tab.PostProcessing;
        public override string Sub => "Lens";

        /// <summary>Graphics' spectral LUTs, in its order (its presets store the index).</summary>
        public static readonly string[] Spectra =
        {
            "BlueRed", "GreenPurple", "PurpleGreen", "RedBlue", "Pink256", "Poison", "Neon256", "Rainbow256",
            "Reverse256", "Skin", "SkinRev", "YMC", "YRB", "BRY", "CMY", "Gold",
        };

        private readonly FloatParam _intensity;
        private readonly BoolParam _fast;
        private readonly ListParam _spectrum;

        public ChromaticAberration()
        {
            Switch(false);
            _intensity = Add(new FloatParam("Intensity", 0.1f, 0f, 5f, tooltip: "Colour fringes towards the edges, like a cheap lens."));
            var names = new string[Spectra.Length + 1];
            names[0] = "Default";
            System.Array.Copy(Spectra, 0, names, 1, Spectra.Length);
            _spectrum = Add(new ListParam("Spectrum", "Default", names, "Fringe Colours",
                "The colours the fringes split into: Default is the rainbow; Graphics' spectral LUTs give other pairs."));
            _fast = Add(new BoolParam("FastMode", false, "Fast Mode")).Adv();
        }

        public override void Apply(RenderContext context)
        {
            var s = context.Get<Rendering.ChromaticAberration>();
            s.enabled.Override(Enabled.Value);
            s.intensity.Override(_intensity.Value);
            s.fastMode.Override(_fast.Value);
            Texture lut = _spectrum.Value == "Default" ? null : Bundles.Load<Texture>("spectral_luts.unity3d", "SpectralLut_" + _spectrum.Value);
            s.spectralLut.Override(lut);
        }
    }

    internal sealed class Grain : Module
    {
        public override string Id => "Grain";
        public override string Name => "Film Grain";
        public override Tab Tab => Tab.PostProcessing;
        public override string Sub => "Lens";

        private readonly FloatParam _intensity, _size, _luminance;
        private readonly BoolParam _colored;

        public Grain()
        {
            Switch(false);
            _intensity = Add(new FloatParam("Intensity", 0.3f, 0f, 1f));
            _size = Add(new FloatParam("Size", 1f, 0.3f, 3f));
            _luminance = Add(new FloatParam("Luminance", 0.8f, 0f, 1f, label: "In Shadows", tooltip: "Less grain in bright areas, like film."));
            _colored = Add(new BoolParam("Colored", true));
        }

        public override void Apply(RenderContext context)
        {
            var s = context.Get<Rendering.Grain>();
            s.enabled.Override(Enabled.Value);
            s.intensity.Override(_intensity.Value);
            s.size.Override(_size.Value);
            s.lumContrib.Override(_luminance.Value);
            s.colored.Override(_colored.Value);
        }
    }

    internal sealed class MotionBlur : Module
    {
        public override string Id => "MotionBlur";
        public override string Name => "Motion Blur";
        public override Tab Tab => Tab.PostProcessing;
        public override string Sub => "Lens";

        private readonly FloatParam _shutter, _samples;

        public MotionBlur()
        {
            Switch(false);
            _shutter = Add(new FloatParam("ShutterAngle", 180f, 0f, 360f, "0", label: "Shutter Angle", tooltip: "180 is a film camera. Higher smears more."));
            _samples = Add(new FloatParam("SampleCount", 10f, 4f, 32f, "0", label: "Samples"));
        }

        public override void Apply(RenderContext context)
        {
            var s = context.Get<Rendering.MotionBlur>();
            s.enabled.Override(Enabled.Value);
            s.shutterAngle.Override(_shutter.Value);
            s.sampleCount.Override(Mathf.RoundToInt(_samples.Value));
        }
    }
}
