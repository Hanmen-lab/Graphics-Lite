using System;
using System.Collections.Generic;
using HS2PostProcessing.Core;
using HS2PostProcessing.Rendering;
using UnityEngine;
using CG = HS2PostProcessing.Rendering.ColorGrading;

namespace HS2PostProcessing.Modules
{
    /// <summary>
    /// Colour grading in Graphics' three modes.
    ///
    /// HDR is PPv2's own: a tone mapper (PBR Neutral among them, see Assets/Grading/Lut3DBaker.compute),
    /// tone, white balance, the three wheels and the channel mixer, all baked into one LUT.
    ///
    /// LDR grades into one of the game's own LUTs (studio/lut/00.unity3d), blended by an amount.
    ///
    /// HDR grades in three parts, all of them in the bake (Assets/Grading/Lut3DBaker.compute):
    ///
    ///  - the scene's light, before the tone mapper: PPv2's own grade, with the perceptual (Oklab)
    ///    grade ahead of it (see PerceptualGrading), ASC CDL and vibrance added to it;
    ///  - the tone mapper. AgX is one of them: its view transform is a table (one of the looks in
    ///    agx.unity3d, which tools/agx_looks.py has Blender itself write, 65 a side), sampled at the
    ///    end of the grade. With the grade neutral the picture is the table's, texel for texel - and
    ///    Blender's to within 2.4 steps of 255 on a chart of 48 colours, 0.5 on average;
    ///  - the finished picture, after the tone mapper: brightness, contrast, wheels and saturation
    ///    with PPv2's LDR functions. PPv2 itself has nothing after the mapper.
    ///
    /// Graphics did the first and the last of those in full-screen passes around the stack (its
    /// AgXColor and AgXColorPost layers, shaders compiled only), and ran AgX as External mode, which
    /// takes no grading at all. Looks saved that way load into the parts above: the CDL and vibrance
    /// as they were, the second layer's values after the mapper, and for AgX the rest into PPv2's
    /// grade - close to what the scene had, not the same.
    ///
    /// The modes share their params where they mean the same thing - one Temperature, one Contrast,
    /// one set of wheels - so switching mode keeps the look's intent and the window shows only what
    /// the mode uses.
    /// </summary>
    internal sealed class ColorGrading : Module
    {
        public enum Mode { HDR, LDR }

        /// <summary>
        /// HDR's view transforms as the window lists them: PPv2's tone mappers by their own names (which
        /// is what looks store), and AgX, which is this plugin's addition to PPv2's own.
        /// </summary>
        public enum ToneMapping { None, Neutral, ACES, PBRNeutral, Custom, AgX }
        public enum Channel { Red, Green, Blue }
        /// <summary>The two ways to balance shadows, midtones and highlights before the tone mapper: one or the other.</summary>
        public enum Balance { LiftGammaGain, AscCdl }

        public override string Id => "ColorGrading";
        public override string Name => "Color Grading";
        public override Tab Tab => Tab.PostProcessing;
        public override string Sub => "Color";

        // The game's LDR strips, in Graphics' order (its saved index points into this list).
        internal static readonly string[] GameLuts =
        {
            "Default", "TimeDay", "TimeSundown", "TimeNight", "Warm", "Cold",
            "Dull", "Pale", "Soft", "Strong", "Deep", "Bright", "Sepia", "Monochrome",
            "MonoRed", "MonoBlue", "MonoGreen", "LimitRed", "LimitBlue", "LimitGreen",
            "InvertMono", "Invert", "Sarmo", "Posterize",
            "OldPoster1", "OldPoster2", "RobotSalvation", "Greyish", "DarkGreyish",
            "Art", "Comic", "Aliens", "Fog", "Desert", "Vibrance_D",
        };

        // Graphics' AgX looks, in its order (likewise saved by index).
        internal static readonly string[] AgxLooks =
        {
            "Base Contrast", "Punchy", "Medium High Contrast", "Medium Low Contrast", "High Contrast",
            "Low Contrast", "Very High Contrast", "Very Low Contrast", "Greyscale",
        };

        // The tracks of the sliders that set a colour, in Graphics' colours.
        private static readonly Color[] TemperatureTrack = { new Color(0.36f, 0.60f, 1f), Color.white, new Color(1f, 0.68f, 0.30f) };
        private static readonly Color[] TintTrack = { new Color(0.30f, 1f, 0.45f), Color.white, new Color(1f, 0.35f, 0.90f) };
        private static readonly Color[] SaturationTrack = { new Color(0.45f, 0.45f, 0.45f), new Color(0.20f, 0.85f, 0.95f) };
        private static readonly Color[] HueTrack =
        {
            Color.red, Color.yellow, Color.green, Color.cyan, Color.blue, Color.magenta, Color.red,
        };

        private const string GameLutBundle = "studio/lut/00.unity3d";

        private readonly ChoiceParam<Mode> _mode;
        private readonly ChoiceParam<ToneMapping> _tonemapper;
        /// <summary>Set when a look saved AgX as a mode of its own, which it used to be; taken up when the look is applied.</summary>
        private bool _legacyAgx;
        /// <summary>Set when a look was just read; the first apply after it settles the colour balance a look without the choice meant.</summary>
        private bool _lookRead;

        private bool IsAgx => _mode.Value == Mode.HDR && _tonemapper.Value == ToneMapping.AgX;
        private readonly ListParam _lut, _look;
        private readonly FloatParam _lutBlend;
        private readonly FloatParam _exposure, _contrast, _saturation, _brightness, _hueShift, _vibrance, _temperature, _tint;
        private readonly ColorParam _lift, _gamma, _gain, _filter;
        private readonly BoolParam _gameCurves;
        private readonly CurveParam[] _curves = new CurveParam[8];
        internal bool CurvesUseYrgb => _mode.Value == Mode.LDR;

        internal bool TryWheelGroup(Param first, out ColorParam[] colors, out FloatParam[] levels)
        {
            if (first == _lift)
            {
                colors = new[] { _lift, _gamma, _gain };
                levels = new[] { _liftOffset, _gammaOffset, _gainOffset };
                return true;
            }
            if (first == _offset)
            {
                colors = new[] { _offset, _power, _slope };
                levels = new[] { _offsetValue, _powerValue, _slopeValue };
                return true;
            }
            if (first == _displayLift)
            {
                colors = new[] { _displayLift, _displayGamma, _displayGain };
                levels = new[] { _displayLiftOffset, _displayGammaOffset, _displayGainOffset };
                return true;
            }
            colors = null;
            levels = null;
            return false;
        }

        internal bool IsWheelContinuation(Param p) => p == _liftOffset || p == _gamma || p == _gammaOffset ||
            p == _gain || p == _gainOffset || p == _offsetValue || p == _power || p == _powerValue ||
            p == _slope || p == _slopeValue || p == _displayLiftOffset || p == _displayGamma ||
            p == _displayGammaOffset || p == _displayGain || p == _displayGainOffset;

        internal bool TryCurveGroup(Param p, out CurveParam[] curves)
        {
            curves = p == _curves[0] ? _curves : null;
            return curves != null;
        }

        internal bool IsCurveContinuation(Param p)
        {
            for (int i = 1; i < _curves.Length; ++i)
                if (p == _curves[i]) return true;
            return false;
        }
        private readonly FloatParam _liftOffset, _gammaOffset, _gainOffset;
        private readonly ColorParam _offset, _power, _slope;
        private readonly FloatParam _offsetValue, _powerValue, _slopeValue;
        private readonly ChoiceParam<Channel> _channel;
        private readonly ChoiceParam<Balance> _balance;
        private readonly FloatParam[] _mixer = new FloatParam[9];
        private readonly FloatParam _toeStrength, _toeLength, _shoulderStrength, _shoulderLength, _shoulderAngle, _curveGamma;
        private readonly FloatParam _displaySaturation, _displayBrightness, _displayContrast;
        private readonly ColorParam _displayLift, _displayGamma, _displayGain;
        private readonly FloatParam _displayLiftOffset, _displayGammaOffset, _displayGainOffset;

        private readonly Dictionary<string, Texture> _textures = new Dictionary<string, Texture>();

        /// <summary>Whether the HDR grading LUT is being baked: what the perceptual grade folds into.</summary>
        internal static bool BakesHdr { get; private set; }

        public ColorGrading()
        {
            Switch(true);
            Func<bool> hdr = () => _mode.Value == Mode.HDR, ldr = () => _mode.Value == Mode.LDR, agx = () => IsAgx;

            _mode = Add(new ChoiceParam<Mode>("Mode", Mode.HDR, new[] { Mode.HDR, Mode.LDR }, new[] { "HDR", "LDR" },
                tooltip: "HDR grades the full light range and tone maps it. LDR grades into one of the game's LUTs."));
            // AgX was a third mode once. A look that says so is HDR with AgX as its tone mapping. It is
            // chosen here, and again when the look is applied: the look's own Tonemapper line (the
            // tone mapper it kept for HDR) comes after this one and would undo it.
            _mode.Legacy = text =>
            {
                if (string.Equals(text, "AgX", StringComparison.OrdinalIgnoreCase) == false)
                    return;
                _mode.Value = Mode.HDR;
                _tonemapper.Value = ToneMapping.AgX;
                _legacyAgx = true;
            };
            _tonemapper = Add(new ChoiceParam<ToneMapping>("Tonemapper", ToneMapping.ACES,
                new[] { ToneMapping.None, ToneMapping.Neutral, ToneMapping.ACES, ToneMapping.PBRNeutral, ToneMapping.AgX, ToneMapping.Custom },
                new[] { "None", "Neutral", "ACES", "PBR Neutral", "AgX", "Custom" },
                tooltip: "How bright HDR light is squeezed into the screen. PBR Neutral keeps colours as authored up to the highlights.\nAgX is Blender's view transform: bright colours fade to white instead of clipping.")).When(hdr);
            _lut = Add(new ListParam("Lut", "Default", GameLuts, "LUT", "One of the game's colour looks.")).When(ldr);
            _lutBlend = Add(new FloatParam("LutBlend", 1f, 0f, 1f, label: "LUT Blend", tooltip: "How much of the LUT's look is applied.")).When(ldr);
            _look = Add(new ListParam("AgxLook", "Base Contrast", AgxLooks, "Look", "The AgX view transform's contrast.")).When(agx);

            _exposure = Add(new FloatParam("PostExposure", 0f, -5f, 5f, label: "Exposure", tooltip: "In EV, applied before the view transform.")).Under("Tone").When(() => _mode.Value != Mode.LDR);
            _contrast = Add(new FloatParam("Contrast", 0f, -100f, 100f, "0"));
            _saturation = Add(new FloatParam("Saturation", 0f, -100f, 100f, "0").Coloured(SaturationTrack));
            _brightness = Add(new FloatParam("Brightness", 0f, -100f, 100f, "0")).When(ldr);
            _hueShift = Add(new FloatParam("HueShift", 0f, -180f, 180f, "0", label: "Hue Shift").Coloured(HueTrack));
            _vibrance = Add(new FloatParam("Vibrance", 0f, -1f, 1f, tooltip: "Saturates the dull colours more than the vivid ones.").Coloured(SaturationTrack)).When(hdr);
            _temperature = Add(new FloatParam("Temperature", 0f, -100f, 100f, "0").Coloured(TemperatureTrack)).Under("White balance");
            _tint = Add(new FloatParam("Tint", 0f, -100f, 100f, "0").Coloured(TintTrack));

            // Lift/Gamma/Gain and ASC CDL are two ways to write the same correction, so it is one or the
            // other, as in Blender's Color Balance node - Graphics had both at once, the wheels from
            // PPv2 and the CDL from its own layer. LDR has only the wheels.
            Func<bool> wheels = () => _mode.Value == Mode.LDR || _balance.Value == Balance.LiftGammaGain;
            _balance = Add(new ChoiceParam<Balance>("ColorBalanceMode", Balance.LiftGammaGain, new[] { Balance.LiftGammaGain, Balance.AscCdl },
                new[] { "Lift / Gamma / Gain", "ASC-CDL" }, "Color Balance",
                "How shadows, midtones and highlights are balanced before the tone mapping: with the three wheels, or as offset, power and slope.")).Under("Color balance").When(hdr);
            const string wheel = "The colour tints that range; white leaves it alone. The level below brightens or darkens it.";
            _lift = Add(new ColorParam("Lift", Color.white, tooltip: wheel)).When(wheels);
            _liftOffset = Add(new FloatParam("LiftOffset", 0f, -1f, 1f, label: "Lift Level")).When(wheels);
            _gamma = Add(new ColorParam("Gamma", Color.white, tooltip: wheel)).When(wheels);
            _gammaOffset = Add(new FloatParam("GammaOffset", 0f, -1f, 1f, label: "Gamma Level")).When(wheels);
            _gain = Add(new ColorParam("Gain", Color.white, tooltip: wheel)).When(wheels);
            _gainOffset = Add(new FloatParam("GainOffset", 0f, -1f, 1f, label: "Gain Level")).When(wheels);

            // ASC CDL on the scene's light, in the bake. (The keys are from when only AgX had it.)
            const string cdl = "ASC CDL, before the view transform: the colour tints, the value scales it.";
            Func<bool> cdlShown = () => _mode.Value == Mode.HDR && _balance.Value == Balance.AscCdl;
            _offset = Add(new ColorParam("AgxOffset", Color.white, "Offset", cdl)).When(cdlShown);
            _offsetValue = Add(new FloatParam("AgxOffsetValue", 0f, 0f, 1f, label: "Offset Level", tooltip: "Lifts the darkest parts.")).When(cdlShown);
            _power = Add(new ColorParam("AgxPower", Color.white, "Power", cdl)).When(cdlShown);
            _powerValue = Add(new FloatParam("AgxPowerValue", 1f, 0f, 2f, label: "Power Level", tooltip: "Bends the midtones.")).When(cdlShown);
            _slope = Add(new ColorParam("AgxSlope", Color.white, "Slope", cdl)).When(cdlShown);
            _slopeValue = Add(new FloatParam("AgxSlopeValue", 1f, 0f, 2f, label: "Slope Level", tooltip: "Scales the whole range, the highlights most.")).When(cdlShown);

            _filter = Add(new ColorParam("ColorFilter", Color.white, label: "Color Filter", tooltip: "Multiplies the whole image.")).Adv();
            _gameCurves = Add(new BoolParam("GameCurves", true, "Game Tone Curves",
                "The curves of the game's own grading (in Studio, luminance vs saturation), which Graphics carried into every look.")).Adv().When(() => IsAgx == false);
            string[] curveLabels = { "Master", "Red", "Green", "Blue", "Hue vs Hue", "Hue vs Sat", "Sat vs Sat", "Lum vs Sat" };
            string[] curveKeys = { "MasterCurve", "RedCurve", "GreenCurve", "BlueCurve", "HueVsHueCurve", "HueVsSatCurve", "SatVsSatCurve", "LumVsSatCurve" };
            for (int i = 0; i < _curves.Length; ++i)
            {
                int curveIndex = i;
                _curves[i] = Add(new CurveParam(curveKeys[i], curveLabels[i], i < 4, i == 4 || i == 5,
                    "Drag points to shape the curve; click the line to add a point. The default adds no custom curve."))
                    .When(() => curveIndex >= 4 || _mode.Value == Mode.LDR);
            }
            _curves[0].Under("Color curves");
            _channel = Add(new ChoiceParam<Channel>("MixerChannel", Channel.Red, new[] { Channel.Red, Channel.Green, Channel.Blue },
                new[] { "Red", "Green", "Blue" }, label: "Mixer Output", tooltip: "The output channel the three values below make up.")).Adv().Under("Channel mixer");
            string[] names = { "Red", "Green", "Blue" };
            for (int o = 0; o < 3; ++o)
            {
                for (int i = 0; i < 3; ++i)
                {
                    int output = o;
                    _mixer[o * 3 + i] = Add(new FloatParam("Mixer" + names[o] + names[i], o == i ? 100f : 0f, -200f, 200f, "0", label: names[i]))
                        .Adv().When(() => (int)_channel.Value == output);
                }
            }

            Func<bool> custom = () => _mode.Value == Mode.HDR && _tonemapper.Value == ToneMapping.Custom;
            _toeStrength = Add(new FloatParam("ToeStrength", 0f, 0f, 1f, label: "Toe Strength", tooltip: "How the curve bends in the shadows.")).Adv().Under("Custom curve").When(custom);
            _toeLength = Add(new FloatParam("ToeLength", 0.5f, 0f, 1f, label: "Toe Length", tooltip: "How far into the range the toe reaches.")).Adv().When(custom);
            _shoulderStrength = Add(new FloatParam("ShoulderStrength", 0f, 0f, 1f, label: "Shoulder Strength", tooltip: "How the curve bends in the highlights.")).Adv().When(custom);
            _shoulderLength = Add(new FloatParam("ShoulderLength", 0.5f, 0f, 10f, label: "Shoulder Length", tooltip: "How many F-stops above the middle grey the shoulder spans.")).Adv().When(custom);
            _shoulderAngle = Add(new FloatParam("ShoulderAngle", 0f, 0f, 1f, label: "Shoulder Angle", tooltip: "How much overshoot the shoulder adds.")).Adv().When(custom);
            _curveGamma = Add(new FloatParam("CurveGamma", 1f, 0.01f, 5f, label: "Curve Gamma")).Adv().When(custom);

            // The finished picture, after the tone mapper. The keys are those of Graphics' second colour
            // layer (AgXColorPost), whose job this was: a look that had it on loads its values here.
            _displayBrightness = Add(new FloatParam("PreBrightness", 0f, -100f, 100f, "0", "Brightness", "Scales the finished picture.")).Under("Post Correction").When(hdr);
            _displayContrast = Add(new FloatParam("PreContrast", 0f, -100f, 100f, "0", "Contrast", "Contrast around the screen's mid grey.")).When(hdr);
            _displaySaturation = Add(new FloatParam("PreSaturation", 0f, -100f, 100f, "0", "Saturation").Coloured(SaturationTrack)).When(hdr);
            _displayLift = Add(new ColorParam("PostLift", Color.white, "Lift", wheel)).Under("Color Balance").When(hdr);
            _displayLiftOffset = Add(new FloatParam("PostLiftOffset", 0f, -1f, 1f, label: "Lift Level")).When(hdr);
            _displayGamma = Add(new ColorParam("PostGamma", Color.white, "Gamma", wheel)).When(hdr);
            _displayGammaOffset = Add(new FloatParam("PostGammaOffset", 0f, -1f, 1f, label: "Gamma Level")).When(hdr);
            _displayGain = Add(new ColorParam("PostGain", Color.white, "Gain", wheel)).When(hdr);
            _displayGainOffset = Add(new FloatParam("PostGainOffset", 0f, -1f, 1f, label: "Gain Level")).When(hdr);
        }

        protected override void OnLookReset()
        {
            _lookRead = true;
        }

        public override void Apply(RenderContext context)
        {
            if (_legacyAgx)
            {
                _legacyAgx = false;
                _tonemapper.Value = ToneMapping.AgX;
            }
            // A look from before the choice existed has no line for it. If it carries a CDL and its
            // wheels are untouched, the CDL is what it meant. Once, for the look as it was read:
            // asked on every apply, it took the choice back whenever the user picked the wheels
            // with a CDL value set.
            if (_lookRead)
            {
                _lookRead = false;
                if (_balance.Stated == false && CdlSet && WheelsSet == false)
                    _balance.Value = Balance.AscCdl;
            }
            CG s = context.Get<CG>();
            bool on = Enabled.Value;
            s.enabled.Override(on);
            BakesHdr = on && _mode.Value == Mode.HDR;
            ApplyBaker(context);

            if (_mode.Value == Mode.LDR)
            {
                s.gradingMode.Override(GradingMode.LowDefinitionRange);
                s.ldrLut.Override(GameLut(_lut.Value));
                s.ldrLutContribution.Override(_lutBlend.Value);
                s.brightness.Override(_brightness.Value);
            }
            else
            {
                s.gradingMode.Override(GradingMode.HighDefinitionRange);
                s.tonemapper.Override(Stack(_tonemapper.Value));
                // The AgX look the baker samples (see the runtime's Tonemapper.AgX).
                if (IsAgx)
                    s.externalLut.Override(AgxLut(_look.Value));
                else
                    s.externalLut.overrideState = false;
                s.toneCurveToeStrength.Override(_toeStrength.Value);
                s.toneCurveToeLength.Override(_toeLength.Value);
                s.toneCurveShoulderStrength.Override(_shoulderStrength.Value);
                s.toneCurveShoulderLength.Override(_shoulderLength.Value);
                s.toneCurveShoulderAngle.Override(_shoulderAngle.Value);
                s.toneCurveGamma.Override(_curveGamma.Value);
            }

            s.postExposure.Override(_exposure.Value);
            s.contrast.Override(_contrast.Value);
            s.saturation.Override(_saturation.Value);
            s.hueShift.Override(_hueShift.Value);
            s.temperature.Override(_temperature.Value);
            s.tint.Override(_tint.Value);
            s.colorFilter.Override(_filter.Value);
            // PPv2's trackballs: the colour's hue (its luminance is taken out) and an offset in w.
            bool wheels = _mode.Value == Mode.LDR || _balance.Value == Balance.LiftGammaGain;
            s.lift.Override(wheels ? Wheel(_lift.Value, _liftOffset.Value) : new Vector4(1f, 1f, 1f, 0f));
            s.gamma.Override(wheels ? Wheel(_gamma.Value, _gammaOffset.Value) : new Vector4(1f, 1f, 1f, 0f));
            s.gain.Override(wheels ? Wheel(_gain.Value, _gainOffset.Value) : new Vector4(1f, 1f, 1f, 0f));
            s.mixerRedOutRedIn.Override(_mixer[0].Value);
            s.mixerRedOutGreenIn.Override(_mixer[1].Value);
            s.mixerRedOutBlueIn.Override(_mixer[2].Value);
            s.mixerGreenOutRedIn.Override(_mixer[3].Value);
            s.mixerGreenOutGreenIn.Override(_mixer[4].Value);
            s.mixerGreenOutBlueIn.Override(_mixer[5].Value);
            s.mixerBlueOutRedIn.Override(_mixer[6].Value);
            s.mixerBlueOutGreenIn.Override(_mixer[7].Value);
            s.mixerBlueOutBlueIn.Override(_mixer[8].Value);
            // Not under AgX: Graphics' AgX never took the game's curves (External mode has none), and
            // with them the neutral picture is no longer the look's - measured on a chart, Studio's
            // luminance-vs-saturation curve lifts a saturated colour by a third before the transform.
            ApplyGameCurves(s, IsAgx == false && _gameCurves.Value);
            ApplyEditedCurves(s);
        }

        public override string Notice(RenderContext context)
        {
            if (Enabled.Value == false)
                return null;
            if (_mode.Value == Mode.LDR && GameLut(_lut.Value) == null)
                return "The game's LUT \"" + _lut.Value + "\" could not be loaded.";
            if (IsAgx && AgxLut(_look.Value) == null)
                return "The AgX looks could not be loaded from the plugin.";
            return null;
        }

        private static readonly string[] CurveFields =
            { "masterCurve", "redCurve", "greenCurve", "blueCurve", "hueVsHueCurve", "hueVsSatCurve", "satVsSatCurve", "lumVsSatCurve" };

        /// <summary>
        /// The curves the game's own profile overrides, as Graphics had them: its profile was a copy of
        /// the game's, so they shaped every Graphics look without being saved with it (see GameProfile).
        /// </summary>
        private static void ApplyGameCurves(CG s, bool on)
        {
            UnityEngine.Rendering.PostProcessing.ColorGrading game = on ? GameProfile.ColorGrading : null;
            foreach (string name in CurveFields)
            {
                var ours = (SplineParameter)typeof(CG).GetField(name).GetValue(s);
                var theirs = game != null ? typeof(UnityEngine.Rendering.PostProcessing.ColorGrading).GetField(name).GetValue(game) as UnityEngine.Rendering.PostProcessing.SplineParameter : null;
                if (theirs != null && theirs.overrideState && theirs.value != null)
                    ours.Override(GameProfile.Copy(theirs.value));
                else
                    ours.overrideState = false;
            }
        }

        private void ApplyEditedCurves(CG s)
        {
            for (int i = 0; i < _curves.Length; ++i)
            {
                // HDR LUTs, including AgX, sample only the four hue/saturation curves.
                // YRGB occupies the second curve-texture row, read by the LDR path alone.
                if (i < 4 && _mode.Value != Mode.LDR) continue;
                if (_curves[i].IsDefault) continue;
                var target = (SplineParameter)typeof(CG).GetField(CurveFields[i]).GetValue(s);
                bool loop = i == 4 || i == 5;
                float zero = i < 4 ? 0f : 0.5f;
                target.Override(new Rendering.Spline(_curves[i].ToAnimationCurve(), zero, loop, new Vector2(0f, 1f)));
            }
        }

        /// <summary>PPv2's tone mapper for a choice of the window's.</summary>
        private static Tonemapper Stack(ToneMapping choice)
        {
            switch (choice)
            {
                case ToneMapping.None: return Tonemapper.None;
                case ToneMapping.Neutral: return Tonemapper.Neutral;
                case ToneMapping.PBRNeutral: return Tonemapper.PBRNeutral;
                case ToneMapping.Custom: return Tonemapper.Custom;
                case ToneMapping.AgX: return Tonemapper.AgX;
                default: return Tonemapper.ACES;
            }
        }

        private static Vector4 Wheel(Color c, float offset)
        {
            return new Vector4(c.r, c.g, c.b, offset);
        }

        #region The baker's own stages
        private static readonly int SceneExposure = UnityEngine.Shader.PropertyToID("_SceneExposure");
        private static readonly int CdlSlope = UnityEngine.Shader.PropertyToID("_CdlSlope");
        private static readonly int CdlOffset = UnityEngine.Shader.PropertyToID("_CdlOffset");
        private static readonly int CdlPower = UnityEngine.Shader.PropertyToID("_CdlPower");
        private static readonly int VibranceId = UnityEngine.Shader.PropertyToID("_Vibrance");
        private static readonly int DisplayParams = UnityEngine.Shader.PropertyToID("_DisplayParams");
        private static readonly int DisplayLift = UnityEngine.Shader.PropertyToID("_DisplayLift");
        private static readonly int DisplayInvGamma = UnityEngine.Shader.PropertyToID("_DisplayInvGamma");
        private static readonly int DisplayGain = UnityEngine.Shader.PropertyToID("_DisplayGain");

        /// <summary>
        /// What the bake does beyond PPv2's own grade (Assets/Grading/Lut3DBaker.compute): the CDL and
        /// vibrance before the tone mapper, and the finished picture's grade after it. PPv2's renderer
        /// knows nothing of these, so they are set on the compute shader itself - where a value stays
        /// until it is set again - each with a flag that leaves its stage out while it is neutral.
        /// </summary>
        private void ApplyBaker(RenderContext context)
        {
            ComputeShader baker = context.Resources != null && context.Resources.computeShaders != null ? context.Resources.computeShaders.lut3DBaker : null;
            if (baker == null)
                return;

            // The perceptual grade's pass ran before this exposure; the bake takes it out and back.
            baker.SetVector(SceneExposure, new Vector4(Mathf.Pow(2f, _exposure.Value), 0f, 0f, 0f));

            Vector3 slope = Scaled(_slope.Value, _slopeValue.Value), offset = Scaled(_offset.Value, _offsetValue.Value), power = Scaled(_power.Value, _powerValue.Value);
            bool cdl = _balance.Value == Balance.AscCdl && CdlSet;
            baker.SetVector(CdlSlope, new Vector4(slope.x, slope.y, slope.z, cdl ? 1f : 0f));
            baker.SetVector(CdlOffset, offset);
            baker.SetVector(CdlPower, new Vector4(Mathf.Max(power.x, 0.01f), Mathf.Max(power.y, 0.01f), Mathf.Max(power.z, 0.01f), 0f));
            baker.SetVector(VibranceId, new Vector4(_vibrance.Value, 0f, 0f, 0f));

            bool display = (_displayBrightness.IsDefault && _displayContrast.IsDefault && _displaySaturation.IsDefault
                && _displayLift.IsDefault && _displayLiftOffset.IsDefault && _displayGamma.IsDefault && _displayGammaOffset.IsDefault
                && _displayGain.IsDefault && _displayGainOffset.IsDefault) == false;
            baker.SetVector(DisplayParams, new Vector4((_displayBrightness.Value + 100f) / 100f, _displayContrast.Value / 100f + 1f,
                _displaySaturation.Value / 100f + 1f, display ? 1f : 0f));
            // PPv2's LDR wheels: the colour as it is, no scaling as its HDR wheels have.
            baker.SetVector(DisplayLift, ColorUtilities.ColorToLift(Wheel(_displayLift.Value, _displayLiftOffset.Value) * 0.2f));
            baker.SetVector(DisplayInvGamma, ColorUtilities.ColorToInverseGamma(Wheel(_displayGamma.Value, _displayGammaOffset.Value) * 0.8f));
            baker.SetVector(DisplayGain, ColorUtilities.ColorToGain(Wheel(_displayGain.Value, _displayGainOffset.Value) * 0.8f));
        }

        private static Vector3 Scaled(Color c, float value)
        {
            return new Vector3(c.r * value, c.g * value, c.b * value);
        }

        private bool CdlSet => (_offset.IsDefault && _offsetValue.IsDefault && _power.IsDefault && _powerValue.IsDefault
            && _slope.IsDefault && _slopeValue.IsDefault) == false;

        private bool WheelsSet => (_lift.IsDefault && _liftOffset.IsDefault && _gamma.IsDefault && _gammaOffset.IsDefault
            && _gain.IsDefault && _gainOffset.IsDefault) == false;
        #endregion

        #region LUTs
        private Texture GameLut(string name)
        {
            return Cached("game:" + name, () => CommonLib.LoadAsset<Texture>(GameLutBundle, "Lut_" + name, false, string.Empty));
        }

        private Texture AgxLut(string look)
        {
            return Cached("agx:" + look, () => Bundles.Load<Texture>("agx.unity3d", "AgX_" + look));
        }

        /// <summary>A texture loaded once; a failed load is remembered too, so it is not retried every frame.</summary>
        private Texture Cached(string key, Func<Texture> load)
        {
            Texture t;
            // A texture that never loaded stays null and is not asked for again; one of the game's that
            // was unloaded since (destroyed, so equal to null without being it) is loaded afresh.
            if (_textures.TryGetValue(key, out t) && (ReferenceEquals(t, null) || t != null))
                return t;
            try
            {
                t = load();
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("Color Grading: " + key + ": " + e.Message);
                t = null;
            }
            _textures[key] = t;
            return t;
        }
        #endregion
    }
}
