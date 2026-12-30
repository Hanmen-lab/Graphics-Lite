using System;
using FidelityFX.FSR3;
using HS2PostProcessing.Core;
using HS2PostProcessing.Effects.CTAA;
using HS2PostProcessing.Rendering;
using UnityEngine;
using UnityEngine.XR;

namespace HS2PostProcessing.Modules
{
    // The pass's settings as PPv2 knows them: markers, since every value lives in the module and is
    // read into Ctaa.Values when it applies. PPv2 places a pass by its settings type, so there is one
    // type per place CTAA can run, and the module enables whichever the look asks for.
    [Serializable, PostProcess(typeof(ModuleEffectRenderer<CtaaEffect>), PostProcessEvent.AfterStack, "HS2/CTAA")]
    internal sealed class CtaaEffect : ModuleEffect { }

    [Serializable, PostProcess(typeof(ModuleEffectRenderer<CtaaBeforeEffect>), PostProcessEvent.BeforeStack, "HS2/CTAA (before the stack)")]
    internal sealed class CtaaBeforeEffect : ModuleEffect { }

    /// <summary>
    /// Where the anti-aliasing module and the screenshot engine reach the CTAA pass. PPv2 finds the
    /// effect through its settings type and builds its renderer; this is the one place that hands the
    /// pass's lifecycle to it, and the way the rest of the plugin drives CTAA.
    /// </summary>
    internal static class CtaaPass
    {
        public static readonly Ctaa Ctaa = Ctaa.Instance;

        public static void Register()
        {
            ModuleEffects.Register<CtaaEffect>(Render, () => DepthTextureMode.Depth | DepthTextureMode.MotionVectors);
            ModuleEffects.Register<CtaaBeforeEffect>(Render, () => DepthTextureMode.Depth | DepthTextureMode.MotionVectors);
        }

        private static void Render(PostProcessRenderContext context)
        {
            Ctaa.CheckCamera(context);
            Ctaa.Prepare(context);
            Ctaa.Render(context);
        }
    }

    /// <summary>
    /// PPv2's anti-aliasing plus FSR3 upscaling, which lives inside the stack (see
    /// PostProcessing/Upscaling), and the camera's hardware MSAA. Post-process anti-aliasing belongs
    /// to the layer, not the profile, so "Off" is one of its modes.
    /// </summary>
    internal sealed class AntiAliasing : Module
    {
        public enum Msaa { Off = 1, X2 = 2, X4 = 4, X8 = 8 }

        /// <summary>PPv2's modes by their own names (what presets store), and Graphics' CTAA.</summary>
        public enum Mode { None, FastApproximateAntialiasing, SubpixelMorphologicalAntialiasing, TemporalAntialiasing, AdvancedUpscaling, CTAA }

        public override string Id => "AntiAliasing";

        /// <summary>Whether the mode in use builds its picture over frames (TAA, FSR3, CTAA).</summary>
        public bool Temporal
        {
            get { return _mode.Value == Mode.TemporalAntialiasing || _mode.Value == Mode.AdvancedUpscaling || _mode.Value == Mode.CTAA; }
        }
        public override string Name => "Anti-aliasing";
        public override Tab Tab => Tab.AntiAliasing;

        private readonly ChoiceParam<Mode> _mode;
        private readonly FloatParam _ctaaStability, _ctaaHdr, _ctaaEdge, _ctaaSharpness, _ctaaJitter;
        private readonly ChoiceParam<CtaaMode> _ctaaSupersample;
        private readonly BoolParam _ctaaSupersampleScreen;
        private readonly ChoiceParam<CtaaStage> _ctaaStage;
        private bool _ctaaWasBefore;

        /// <summary>Where in the frame CTAA resolves.</summary>
        public enum CtaaStage { AfterStack, BeforeStack }
        private readonly ChoiceParam<SubpixelMorphologicalAntialiasing.Quality> _smaaQuality;
        private readonly BoolParam _fxaaFast, _fxaaKeepAlpha;
        private readonly FloatParam _taaSharpness, _taaMotion, _taaJitter, _taaStationary;
        private readonly ChoiceParam<Fsr3Upscaler.QualityMode> _fsrQuality;
        private readonly BoolParam _fsrSharpen, _fsrReactive, _fsrAutoExposure, _fsrTonemap, _fsrInverseTonemap, _fsrThreshold, _fsrComponentsMax, _fsrTcr, _filterDithering;
        private readonly FloatParam _fsrVelocity, _fsrPreExposure, _fsrReactiveScale, _fsrCutoff, _fsrBinary, _fsrTcThreshold, _fsrTcScale, _fsrTcReactiveScale, _fsrTcReactiveMax;
        private const string TemporalFilterKeyword = "_TEMPORALFILTER_ON";
        private readonly FloatParam _fsrSharpness;
        private readonly ChoiceParam<Msaa> _msaa;
        /// <summary>The mode that actually reached the layer, for the one log line that explains it.</summary>
        private Mode? _appliedMode;
        private bool _vrFallback;

        /// <summary>
        /// Whether the look's anti-aliasing builds its picture over frames (TAA, FSR3, CTAA), for the
        /// features whose animated noise only pays off when such an AA averages it - Volumetric Lights
        /// 2's animated blue noise among them.
        /// </summary>
        public static bool TemporalActive { get; private set; }

        public AntiAliasing()
        {
            const Mode fxaa = Mode.FastApproximateAntialiasing, smaa = Mode.SubpixelMorphologicalAntialiasing, taa = Mode.TemporalAntialiasing,
                fsr = Mode.AdvancedUpscaling, ctaa = Mode.CTAA;

            _mode = Add(new ChoiceParam<Mode>("Mode", smaa,
                new[] { Mode.None, fxaa, smaa, taa, fsr, ctaa },
                new[] { "Off", "FXAA", "SMAA", "TAA", "FSR3", "CTAA" },
                tooltip: "TAA, FSR3 and CTAA are the smoothest but need motion vectors.\nFSR3 also renders at a lower resolution and reconstructs full size, which is faster.\nCTAA is Graphics' cinematic temporal AA, with optional supersampling."));

            _smaaQuality = Add(new ChoiceParam<SubpixelMorphologicalAntialiasing.Quality>("SmaaQuality", SubpixelMorphologicalAntialiasing.Quality.High,
                new[] { SubpixelMorphologicalAntialiasing.Quality.Low, SubpixelMorphologicalAntialiasing.Quality.Medium, SubpixelMorphologicalAntialiasing.Quality.High },
                new[] { "Low", "Medium", "High" }, label: "Quality")).When(() => _mode.Value == smaa);

            _fxaaFast = Add(new BoolParam("FxaaFast", false, "Fast Mode", "Cheaper and a little blurrier.")).When(() => _mode.Value == fxaa);
            _fxaaKeepAlpha = Add(new BoolParam("FxaaKeepAlpha", false, "Keep Alpha", "Keep the alpha channel, for transparent screenshots."))
                .Adv().When(() => _mode.Value == fxaa);

            _taaSharpness = Add(new FloatParam("TaaSharpness", 0.25f, 0f, 3f, label: "Sharpness",
                tooltip: "Counters the softening TAA brings.")).When(() => _mode.Value == taa);
            _taaMotion = Add(new FloatParam("TaaMotionBlending", 0.85f, 0f, 1f, label: "Motion Blend",
                tooltip: "History kept on moving things. Lower to 0.1-0.3 if they leave trails.")).When(() => _mode.Value == taa);
            _taaJitter = Add(new FloatParam("TaaJitterSpread", 0.75f, 0.1f, 1f, label: "Jitter",
                tooltip: "Lower it if pantyhose or tight clothes shimmer.")).When(() => _mode.Value == taa);
            _taaStationary = Add(new FloatParam("TaaStationaryBlending", 0.95f, 0f, 1f, label: "Still Blend",
                tooltip: "History kept on still things.")).Adv().When(() => _mode.Value == taa);

            _fsrQuality = Add(new ChoiceParam<Fsr3Upscaler.QualityMode>("FsrQuality", Fsr3Upscaler.QualityMode.NativeAA,
                new[]
                {
                    Fsr3Upscaler.QualityMode.NativeAA, Fsr3Upscaler.QualityMode.UltraQuality, Fsr3Upscaler.QualityMode.Quality,
                    Fsr3Upscaler.QualityMode.Balanced, Fsr3Upscaler.QualityMode.Performance, Fsr3Upscaler.QualityMode.UltraPerformance,
                },
                new[] { "Native AA", "Ultra Quality", "Quality", "Balanced", "Performance", "Ultra Performance" },
                label: "Scale",
                tooltip: "How much smaller FSR3 renders before reconstructing full size:\n1.0x Native AA, 1.3x Ultra Quality, 1.5x Quality, 1.7x Balanced, 2x Performance, 3x Ultra Performance."))
                .When(() => _mode.Value == fsr)
                .Segments(3);
            _fsrSharpen = Add(new BoolParam("FsrSharpen", true, "Sharpen", "Sharpen the image after upscaling (RCAS).")).When(() => _mode.Value == fsr);
            _fsrSharpness = Add(new FloatParam("FsrSharpness", 0.8f, 0f, 1f, label: "Sharpness")).Adv().When(() => _mode.Value == fsr && _fsrSharpen.Value);
            _fsrReactive = Add(new BoolParam("FsrReactive", true, "Reactive Mask",
                "Compare the opaque-only image with the final one to find transparent effects (hair cards, particles)\nand blend them faster, so they do not smear."))
                .When(() => _mode.Value == fsr);
            Func<bool> fsrOn = () => _mode.Value == fsr;
            Func<bool> reactive = () => _mode.Value == fsr && _fsrReactive.Value;
            _fsrReactiveScale = Add(new FloatParam("FsrReactiveScale", 0.5f, 0f, 2f, label: "Reactive Scale")).Adv().When(reactive);
            _fsrCutoff = Add(new FloatParam("FsrReactiveCutoff", 0.2f, 0f, 1f, label: "Reactive Cutoff")).Adv().When(reactive);
            _fsrBinary = Add(new FloatParam("FsrReactiveBinary", 0.9f, 0f, 1f, label: "Reactive Value")).Adv().When(reactive);
            _fsrTonemap = Add(new BoolParam("FsrReactiveTonemap", true, "Reactive: Tonemap")).Adv().When(reactive);
            _fsrInverseTonemap = Add(new BoolParam("FsrReactiveInverseTonemap", false, "Reactive: Inverse Tonemap")).Adv().When(reactive);
            _fsrThreshold = Add(new BoolParam("FsrReactiveThreshold", true, "Reactive: Threshold")).Adv().When(reactive);
            _fsrComponentsMax = Add(new BoolParam("FsrReactiveComponentsMax", true, "Reactive: Components Max")).Adv().When(reactive);
            _fsrTcr = Add(new BoolParam("FsrTransparency", false, "Transparency & Composition",
                "Builds a transparency and composition mask as well, for glass and see-through effects.")).When(fsrOn);
            Func<bool> tcr = () => _mode.Value == fsr && _fsrTcr.Value;
            _fsrTcThreshold = Add(new FloatParam("FsrTcThreshold", 0.05f, 0f, 1f, label: "TC Threshold")).Adv().When(tcr);
            _fsrTcScale = Add(new FloatParam("FsrTcScale", 1f, 0f, 2f, label: "TC Scale")).Adv().When(tcr);
            _fsrTcReactiveScale = Add(new FloatParam("FsrTcReactiveScale", 5f, 0f, 10f, label: "TC Reactive Scale")).Adv().When(tcr);
            _fsrTcReactiveMax = Add(new FloatParam("FsrTcReactiveMax", 0.9f, 0f, 1f, label: "TC Reactive Max")).Adv().When(tcr);
            _fsrVelocity = Add(new FloatParam("FsrVelocityFactor", 1f, 0f, 1f, label: "Velocity Factor",
                tooltip: "How much moving pixels lose their history. Lower keeps more detail on slow motion.")).Adv().When(fsrOn);
            _fsrAutoExposure = Add(new BoolParam("FsrAutoExposure", true, "Auto Exposure", "FSR3 works out the exposure itself.")).When(fsrOn);
            _fsrPreExposure = Add(new FloatParam("FsrPreExposure", 1f, 0.01f, 4f, label: "Pre-Exposure",
                tooltip: "The exposure the image arrives with. Graphics used 0.475 unless set.")).Adv().When(fsrOn);

            // Graphics' Filter Dithering: under a temporal AA, character shaders that dither (hair,
            // cutouts) switch to animated noise, which the AA then averages away.
            _filterDithering = Add(new BoolParam("FilterDithering", true, "Filter Dithering",
                "Animates the dithering of hair and cutout shaders under TAA, FSR3 and CTAA, so the AA smooths it.")).Adv()
                .When(() => _mode.Value == taa || _mode.Value == fsr || _mode.Value == ctaa);

            _ctaaStability = Add(new FloatParam("CtaaTemporalStability", 6f, 3f, 16f, "0", "Stability", "How many frames are blended.")).When(() => _mode.Value == ctaa);
            _ctaaHdr = Add(new FloatParam("CtaaHdrResponse", 1.2f, 0.001f, 4f, label: "HDR Response", tooltip: "Anti-aliasing strength on bright pixels.")).When(() => _mode.Value == ctaa);
            _ctaaEdge = Add(new FloatParam("CtaaEdgeResponse", 0.5f, 0f, 2f, label: "Edge Response", tooltip: "Blur on geometric edges.")).When(() => _mode.Value == ctaa);
            _ctaaSharpness = Add(new FloatParam("CtaaAdaptiveSharpness", 0.2f, 0f, 1.5f, label: "Sharpness", tooltip: "Sharpening added with motion.")).When(() => _mode.Value == ctaa);
            _ctaaJitter = Add(new FloatParam("CtaaTemporalJitterScale", 0.475f, 0f, 0.5f, "0.000", "Jitter")).When(() => _mode.Value == ctaa);
            // Graphics' two controls, each doing what it did there. The mode is the viewport's: Soft and
            // Ultra make the camera render at twice the size (CtaaSupersampling), which is what makes the
            // picture finer on screen. The button is a capture's only - Graphics' "Enable Supersampling",
            // which put CTAA into CINA_ULTRA while a screenshot was rendered - and leaves the viewport as
            // the mode has it (see CtaaSupersamples).
            _ctaaSupersample = Add(new ChoiceParam<CtaaMode>("CtaaSupersample", CtaaMode.Standard, new[] { CtaaMode.Standard, CtaaMode.Soft, CtaaMode.Ultra },
                new[] { "Off", "Soft", "Ultra" }, "Supersampling Mode",
                "Soft, Ultra: the viewport renders at twice the size and is scaled back down, for a finer picture.\nSoft resolves at the screen's size, Ultra at twice it. Both cost four times the pixels per frame.")).When(() => _mode.Value == ctaa);

            // The key says Screen because it once doubled the viewport; it is kept for the looks that hold it.
            _ctaaSupersampleScreen = Add(new BoolParam("CtaaSupersampleScreen", false, "Supersample Captures",
                "Screenshots and recordings only: renders the capture at twice the size and lets CTAA resolve there.\nThe viewport does not change.")).When(() => _mode.Value == ctaa);

            // Graphics put CTAA on the SSS lighting camera too, so the skin's light is jittered with the picture.
            Effects.Skin.SSS.LightingCameraCreated += (lighting, main) =>
            {
                if (_mode.Value != Mode.CTAA)
                    return;
                lighting.gameObject.AddComponent<CtaaJitter>();
            };

            // Before the stack is where a temporal resolve usually sits (PPv2's own TAA does): in HDR,
            // ahead of depth of field, bloom and grain, which then work on a frame that is already
            // stable. After the stack is where Graphics ran it, and what its looks were tuned for.
            _ctaaStage = Add(new ChoiceParam<CtaaStage>("CtaaStage", CtaaStage.BeforeStack, new[] { CtaaStage.AfterStack, CtaaStage.BeforeStack },
                new[] { "After Effects", "Before Effects" }, "Resolve",
                "After Effects: as Graphics did, once grading, bloom and depth of field are done.\nBefore Effects: ahead of them, so they work on a frame that is already anti-aliased.")).Adv().When(() => _mode.Value == ctaa);

            CtaaPass.Register();

            _msaa = Add(new ChoiceParam<Msaa>("Msaa", Msaa.Off, new[] { Msaa.Off, Msaa.X2, Msaa.X4, Msaa.X8 }, new[] { "Off", "2x", "4x", "8x" },
                label: "MSAA", tooltip: "Hardware multisampling. Works with Forward only, and together with any mode above."))
                .Boxed("Hardware");

            foreach (Param param in Params)
                if (param is BoolParam b)
                    b.AsCheckbox = true;
        }

        /// <summary>
        /// Whether a CTAA capture should render larger than the picture it captures. It cannot supersample
        /// on its own - the camera's size is not the stack's to change - so this asks the engine for it
        /// (<see cref="Capture.CaptureEngine"/> raises its own supersampling to twice), which is what
        /// Graphics' screenshot switch did to CTAA by putting it into a CINA mode. Asked for by that
        /// switch, by this tab's Supersampling button or by the look's own mode; either way the pass
        /// reports it (<see cref="Ctaa.Supersampling"/>).
        /// </summary>
        /// <summary>Whether FSR3 is the anti-aliasing mode (a capture runs it at NativeAA).</summary>
        public bool Fsr3 => _mode.Value == Mode.AdvancedUpscaling;

        public bool CtaaSupersamples(CaptureQuality quality)
        {
            return _mode.Value == Mode.CTAA
                && (quality.CtaaSupersampling || _ctaaSupersampleScreen.Value || _ctaaSupersample.Value != CtaaMode.Standard);
        }

        /// <summary>The CTAA pass, while CTAA is the mode: it holds the history a capture must drop.</summary>
        public Ctaa Ctaa => _mode.Value == Mode.CTAA ? CtaaPass.Ctaa : null;

        /// <summary>
        /// Graphics' capture settings: temporal modes are warmed up over frames and their sharpening is
        /// left to the user, since a still is sharpened afterwards if at all. FSR3 renders at native
        /// size, CTAA blends fewer frames with a finer jitter, or supersamples if asked to.
        /// </summary>
        public override void Capture(CaptureScope c)
        {
            switch (_mode.Value)
            {
                case Mode.TemporalAntialiasing:
                    c.Temporal = true;
                    if (c.Video)
                        break;
                    c.Set(_taaJitter, 0.87f);
                    c.Set(_taaStationary, 0.87f);
                    c.Set(_taaMotion, 0.87f);
                    c.Set(_taaSharpness, 0f);
                    break;
                case Mode.AdvancedUpscaling:
                    c.Temporal = true;
                    if (c.Video)
                        break;
                    c.Set(_fsrQuality, Fsr3Upscaler.QualityMode.NativeAA);
                    c.Set(_fsrSharpen, false);
                    break;
                case Mode.CTAA:
                    c.Temporal = true;
                    // The engine's own supersampling is the capture's (Screencap's DownscalingRate):
                    // nothing is set here for CTAA's, since the pass cannot do one (CtaaSupersamples).
                    if (c.Video)
                        // Sub-passes of one frame blend evenly when stability matches their count.
                        c.Set(_ctaaStability, Mathf.Max(2, c.Quality.VideoCtaaSubPasses));
                    else
                    {
                        c.Set(_ctaaJitter, 0.5f);
                        c.Set(_ctaaStability, 3f);
                    }
                    c.Set(_ctaaSharpness, 0f);
                    break;
            }
        }

        /// <summary>
        /// FSR3 owns the camera's viewport and target, which a VR camera's stereo eye textures cannot
        /// share - in Graphics it turned the main game white. Detected from XR itself, since both HS2
        /// VR routes (the official exe and the VRGIN mod) set it.
        /// </summary>
        private static bool VRActive => XRSettings.enabled || string.IsNullOrEmpty(XRSettings.loadedDeviceName) == false;

        public override void Apply(RenderContext context)
        {
            PostProcessLayer layer = context.Layer;
            if (layer == null)
                return;

            Mode mode = _mode.Value;
            _vrFallback = (mode == Mode.AdvancedUpscaling || mode == Mode.CTAA) && VRActive;
            if (_vrFallback)
                mode = Mode.SubpixelMorphologicalAntialiasing;

            // One line when it changes: which mode reached the layer, and - when VR took FSR3 or CTAA
            // away, or FSR3 cannot run here - why. Without it a mode that never ran says nothing at all.
            if (mode != _appliedMode)
            {
                _appliedMode = mode;
                string why = mode == _mode.Value ? "" : " (VR is active, so " + _mode.Value + " is off: XRSettings.enabled="
                    + XRSettings.enabled + ", loadedDeviceName='" + XRSettings.loadedDeviceName + "')";
                string support = mode == Mode.AdvancedUpscaling
                    ? " [FSR3 support: compute shaders=" + SystemInfo.supportsComputeShaders + ", motion vectors=" + SystemInfo.supportsMotionVectors + "]" : "";
                Plugin.Logger.LogDebug("Anti-aliasing: " + mode + why + support);
            }
            // CTAA is a pass of the stack like the rest, so the layer's own anti-aliasing stays off
            // while it is the mode; the profile's CTAA effect is what renders.
            layer.antialiasingMode = mode == Mode.CTAA ? PostProcessLayer.Antialiasing.None : (PostProcessLayer.Antialiasing)mode;
            ApplyCtaa(context, mode == Mode.CTAA);

            layer.subpixelMorphologicalAntialiasing.quality = _smaaQuality.Value;
            layer.fastApproximateAntialiasing.fastMode = _fxaaFast.Value;
            layer.fastApproximateAntialiasing.keepAlpha = _fxaaKeepAlpha.Value;

            layer.temporalAntialiasing.sharpness = _taaSharpness.Value;
            layer.temporalAntialiasing.motionBlending = _taaMotion.Value;
            layer.temporalAntialiasing.jitterSpread = _taaJitter.Value;
            layer.temporalAntialiasing.stationaryBlending = _taaStationary.Value;

            Upscaling fsr = layer.superResolution;
            fsr.qualityMode = _fsrQuality.Value;
            fsr.performSharpenPass = _fsrSharpen.Value;
            fsr.sharpness = _fsrSharpness.Value;
            fsr.autoGenerateReactiveMask = _fsrReactive.Value;
            fsr.velocityFactor = _fsrVelocity.Value;
            fsr.exposureSource = _fsrAutoExposure.Value ? Upscaling.ExposureSource.Auto : Upscaling.ExposureSource.Default;
            fsr.preExposure = _fsrPreExposure.Value;
            fsr.generateReactiveParameters.scale = _fsrReactiveScale.Value;
            fsr.generateReactiveParameters.cutoffThreshold = _fsrCutoff.Value;
            fsr.generateReactiveParameters.binaryValue = _fsrBinary.Value;
            fsr.generateReactiveParameters.flags = (_fsrTonemap.Value ? Fsr3Upscaler.GenerateReactiveFlags.ApplyTonemap : 0)
                | (_fsrInverseTonemap.Value ? Fsr3Upscaler.GenerateReactiveFlags.ApplyInverseTonemap : 0)
                | (_fsrThreshold.Value ? Fsr3Upscaler.GenerateReactiveFlags.ApplyThreshold : 0)
                | (_fsrComponentsMax.Value ? Fsr3Upscaler.GenerateReactiveFlags.UseComponentsMax : 0);
            fsr.autoGenerateTransparencyAndComposition = _fsrTcr.Value;
            fsr.generateTransparencyAndCompositionParameters.autoTcThreshold = _fsrTcThreshold.Value;
            fsr.generateTransparencyAndCompositionParameters.autoTcScale = _fsrTcScale.Value;
            fsr.generateTransparencyAndCompositionParameters.autoReactiveScale = _fsrTcReactiveScale.Value;
            fsr.generateTransparencyAndCompositionParameters.autoReactiveMax = _fsrTcReactiveMax.Value;

            // Switched only when it changes, as Graphics did: the keyword is the character shaders' and
            // takes one of Unity's 256 slots whether on or off.
            bool temporal = mode == Mode.TemporalAntialiasing || mode == Mode.AdvancedUpscaling || mode == Mode.CTAA;
            TemporalActive = temporal;
            bool animated = temporal && _filterDithering.Value;
            if (animated != Shader.IsKeywordEnabled(TemporalFilterKeyword))
            {
                if (animated)
                    Shader.EnableKeyword(TemporalFilterKeyword);
                else
                    Shader.DisableKeyword(TemporalFilterKeyword);
            }

            // Unity ignores MSAA in Deferred; switching it off there keeps the camera's state honest.
            Camera camera = context.Camera;
            bool msaa = _msaa.Value != Msaa.Off && camera.actualRenderingPath == RenderingPath.Forward;
            camera.allowMSAA = msaa;
            if (msaa)
                QualitySettings.antiAliasing = (int)_msaa.Value;
        }

        /// <summary>
        /// Hands the look's CTAA values to the pass, and turns the pass on or off. What is added to the
        /// camera is only what a command buffer cannot do: the sub-pixel jitter, and - for the look's
        /// Soft and Ultra - the doubled target that supersamples the screen. The resolve, the history
        /// and the buffers belong to the stack's effect, which is why a capture reaches them by itself.
        /// </summary>
        private void ApplyCtaa(RenderContext context, bool on)
        {
            Camera camera = context.Camera;
            Ctaa ctaa = CtaaPass.Ctaa;
            bool before = _ctaaStage.Value == CtaaStage.BeforeStack;
            context.Get<CtaaEffect>().enabled.Override(on && camera != null && before == false);
            context.Get<CtaaBeforeEffect>().enabled.Override(on && camera != null && before);
            // An anti-aliasing resolve has to come before a bloom, a sharpen or a depth of field of ours
            // reads the frame (see EffectOrder).
            if (on && before)
                EffectOrder.Apply(context.Layer);
            // The two places hand the pass different pictures (graded or not), so a history from one is
            // not a history for the other.
            if (before != _ctaaWasBefore)
            {
                _ctaaWasBefore = before;
                ctaa.ResetHistory();
            }

            // Orthographic cameras get no jitter from a projection matrix, and a temporal resolve
            // without jitter is just a blur over frames, so CTAA stays off there.
            on = on && CtaaJitter.Supported(camera);
            ctaa.Values.Enabled = on;
            // Until something says otherwise (the doubled target, or the capture engine), the picture is
            // the screen's size: what the pass sizes its sharpening to.
            Ctaa.OutputWidth = Screen.width;
            Ctaa.Supersampling = false;
            if (on == false)
            {
                CtaaJitter.Attach(camera, false);
                CtaaSupersampling.Attach(camera, false);
                return;
            }

            ctaa.Values.TemporalStability = Mathf.RoundToInt(_ctaaStability.Value);
            ctaa.Values.HdrResponse = _ctaaHdr.Value;
            ctaa.Values.EdgeResponse = _ctaaEdge.Value;
            ctaa.Values.AdaptiveSharpness = _ctaaSharpness.Value;
            ctaa.Values.TemporalJitterScale = _ctaaJitter.Value;
            // The look's own Soft/Ultra: what the screenshot tab asks for is reported by the pass while
            // the engine renders larger (Ctaa.Supersampling), exactly as Graphics' screenshot switch
            // put CTAA into a CINA mode. The look's value is what it says the rest of the time.
            ctaa.SupersampleMode = _ctaaSupersample.Value;
            // The viewport renders at twice the size for the look's Soft and Ultra, as in Graphics. The
            // button is not asked: it is a capture's (CtaaSupersamples).
            CtaaSupersampling.Attach(camera, _ctaaSupersample.Value != CtaaMode.Standard);
            CtaaJitter.Attach(camera, true);
        }

        public override void Update(RenderContext context)
        {
            // Both the pass and the jitter follow the camera, and a new camera is a clean accumulation:
            // the first frame of it would otherwise blend into the last frame of the scene before.
            if (_mode.Value != Mode.CTAA || context.Camera == null)
                return;
            if (CtaaPass.Ctaa.CameraId != context.Camera.GetInstanceID())
                Dirty = true;
        }

        public override string Notice(RenderContext context)
        {
            // Report what Apply actually selected. Opening this tab must not repeatedly query the XR runtime.
            if (_vrFallback)
                return (_mode.Value == Mode.CTAA ? "CTAA" : "FSR3") + " cannot run in VR, so SMAA is used while VR is active.";
            Camera camera = context.Camera;
            if (_msaa.Value != Msaa.Off && camera != null && camera.actualRenderingPath != RenderingPath.Forward)
                return "MSAA only works with Forward rendering, so it is off while the camera renders Deferred.";
            return null;
        }
    }
}
