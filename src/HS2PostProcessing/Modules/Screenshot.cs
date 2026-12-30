using System.ComponentModel;
using HS2PostProcessing.Capture;
using HS2PostProcessing.Core;

namespace HS2PostProcessing.Modules
{
    /// <summary>
    /// Graphics' screenshot engine, as its Screenshot tab set it. With the engine on, Screencap's
    /// render capture (and VideoExport's recording) goes through <see cref="CaptureEngine"/>: the
    /// picture is rendered at the capture's size by the main camera itself, so temporal anti-aliasing,
    /// FSR3 and CTAA work at any resolution, and the slow settings ticked here are raised for the shot.
    ///
    /// A preference of the install, kept in config under the names Graphics' own screenshot settings had.
    /// </summary>
    internal sealed class Screenshot : Module
    {
        // Named as Graphics' ShadowCascadesOverride and ShadowResolutionOverride: the config holds the names.
        public enum Cascades { NoOverride = -1, NoCascades = 0, TwoCascades = 2, FourCascades = 4 }
        public enum ShadowSize { NoOverride = 0, _4096 = 4096, _8192 = 8192, _16K = 16384, _32K = 32768 }
        /// <summary>How many times the game's 320 x 180 a scene's thumbnail is; Game leaves it to the game.</summary>
        public enum Thumbnail
        {
            [Description("Game's own")] Game = 0,
            [Description("320 x 180")] Same = 1,
            [Description("640 x 360")] Double = 2,
            [Description("1280 x 720")] Quadruple = 4,
        }

        public override string Id => "Screenshot";
        public override string Name => "Screenshot";
        public override Tab Tab => Tab.Screenshot;
        public override bool InConfig => true;
        public override string ConfigSection => "Screenshot Settings";

        /// <summary>Graphics' names for what it had; the rest of its switches are labelled as it named them.</summary>
        public override string ConfigKey(Param param)
        {
            switch (param.Key)
            {
                case "Enabled": return "Enable New Screenshot Engine.";
                case "ShadowCascades": return "ShadowCascadesOverride";
                case "ShadowResolution": return "ShadowResolutionOverride";
                case "FullResGi": return "Fullscreen SEGI";
                case "VideoCtaaSubPasses": return "VideoExport CTAA Sub-Passes";
                default: return param.Label;
            }
        }

        public readonly FloatParam Warmup, VideoSubPasses, WarmupFullFrames;
        public readonly BoolParam FastWarmup, AdaptiveWarmup, CheapWarmupShadows;
        public readonly FloatParam AdaptiveThreshold;
        public readonly ChoiceParam<Cascades> ShadowCascades;
        public readonly ChoiceParam<ShadowSize> ShadowResolution;
        public readonly BoolParam AlphaMsaa;
        public readonly ChoiceParam<Thumbnail> SceneThumbnail;
        public readonly BoolParam MakerCard;
        private readonly BoolParam _gi, _sss, _textures, _probes, _ssr, _volumetrics, _ctaa;

        public Screenshot()
        {
            Switch(true);
            Warmup = Add(new FloatParam("WarmupFrames", 32f, 1f, 60f, "0", "Warmup Frames",
                "Frames rendered before the shot when the anti-aliasing builds the picture over frames (TAA, FSR3, CTAA)."));
            FastWarmup = Add(new BoolParam("FastWarmup", true, "Fast Warmup",
                "Warmup frames stop the post-processing right after the anti-aliasing, which is all they build; only the shot itself runs the whole stack. Off renders every warmup frame in full."));
            AdaptiveWarmup = Add(new BoolParam("AdaptiveWarmup", false, "Adaptive Warmup",
                "Takes the shot as soon as the picture stops changing, instead of always waiting the full Warmup Frames (which stays the most it waits).")).Adv();
            AdaptiveThreshold = Add(new FloatParam("AdaptiveThreshold", 0.001f, 0.0001f, 0.01f, "0.0000", "Settled Below",
                "How little the picture may still change between frames (mean, 0-1) to count as settled. Lower waits longer. Each capture logs the change it measured.")).Adv()
                .When(() => AdaptiveWarmup.Value);
            CheapWarmupShadows = Add(new BoolParam("CheapWarmupShadows", true, "Cheap Warmup Shadows",
                "Warmup frames render without shadow cascades and with 256 shadow maps; the capture's shadows (the overrides' where they apply) return for the last Full-Quality Frames. The frames only build the anti-aliasing's history, and the tail settles the shadows into it."));
            WarmupFullFrames = Add(new FloatParam("WarmupFullFrames", 1f, 1f, 16f, "0", "Full-Quality Frames",
                "The last warmup frames rendered with the capture's full shadows. The shot blends the frames before it, so too few leaves the restored shadows smeared (ghosting); CTAA settles in about 8.")).Adv()
                .When(() => CheapWarmupShadows.Value);
            Action("Open Screenshot Manager", "Screencap's window, where the size, supersampling and alpha are set.", ScreencapHooks.ToggleWindow,
                () => ScreencapHooks.Installed);

            ShadowCascades = Add(new ChoiceParam<Cascades>("ShadowCascades", Cascades.NoOverride,
                new[] { Cascades.NoOverride, Cascades.NoCascades, Cascades.TwoCascades, Cascades.FourCascades }, new[] { "Keep", "None", "Two", "Four" },
                "Shadow Cascades", "Shadow cascades while capturing.")).Under("Shadows");
            // The names 3.0.0 wrote.
            ShadowCascades.Legacy = text => ShadowCascades.Value = text == "None" ? Cascades.NoCascades : text == "Two" ? Cascades.TwoCascades
                : text == "Four" ? Cascades.FourCascades : ShadowCascades.Value;
            ShadowResolution = Add(new ChoiceParam<ShadowSize>("ShadowResolution", ShadowSize.NoOverride,
                new[] { ShadowSize.NoOverride, ShadowSize._4096, ShadowSize._8192, ShadowSize._16K, ShadowSize._32K },
                new[] { "Keep", "4096", "8192", "16384", "32768" }, "Shadow Resolution",
                "Every light's shadow map size while capturing. Above 4096 it can be slow, or crash, with many shadowed lights."));
            ShadowResolution.Legacy = text => ShadowResolution.Value = text == "_16384" ? ShadowSize._16K : text == "_32768" ? ShadowSize._32K
                : ShadowResolution.Value;

            _gi = Add(new BoolParam("FullResGi", true, "Hi-Res GI", "SEGI at full resolution.")).Under("High-Quality Options");
            _sss = Add(new BoolParam("FullResSss", true, "Fullscreen SSS", "Screen-space skin scattering blurred at full size.")).Under("High-Quality Options");
            _textures = Add(new BoolParam("FullResTextures", true, "Full-Res Textures",
                "Textures at full resolution for the shot (QualitySettings.masterTextureLimit at 0), however far they are stepped down.")).Under("High-Quality Options");
            _probes = Add(new BoolParam("HiResProbes", true, "Hi-Res Reflection Probes", "Realtime reflection probes re-rendered at 2048.")).Under("High-Quality Options");
            _ssr = Add(new BoolParam("HiResSsr", true, "Hi-Res SSR", "Screen-space reflections at full resolution.")).Under("High-Quality Options");
            _volumetrics = Add(new BoolParam("HiResVolumetrics", true, "Hi-Res Volumetrics", "Volumetric lights at full resolution, 32 samples each.")).Under("High-Quality Options");

            _ctaa = Add(new BoolParam("CtaaSupersampling", false, "CTAA Supersampling",
                "Render the capture at twice the size and let CTAA resolve there, as Graphics' switch did (its CINA modes).\nNothing in the stack can change the camera's size, so this asks the screenshot engine for it - and the look's own Supersampling mode asks for the same thing, which is why this is 2x and not the 4x Screencap's Downscaling Rate reaches.")).Under("CTAA");
            VideoSubPasses = Add(new FloatParam("VideoCtaaSubPasses", 4f, 1f, 8f, "0", "Video Sub-Passes",
                "Renders each VideoExport frame this many times at the same pose, so CTAA smooths it without ghosting from the frame before."));
            AlphaMsaa = Add(new BoolParam("AlphaMsaa", true, "Alpha Mask MSAA", "Smoother edges in the alpha of transparent screenshots.")).Under("Transparency");

            // Not the engine's: these two are the game's own pictures (see Capture/ThumbnailHooks.cs),
            // taken whether the engine above is on or off.
            SceneThumbnail = Add(new ChoiceParam<Thumbnail>("SceneThumbnail", Thumbnail.Double,
                new[] { Thumbnail.Game, Thumbnail.Same, Thumbnail.Double, Thumbnail.Quadruple },
                new[] { "Game's own", "320 x 180", "640 x 360", "1280 x 720" }, "Scene Thumbnail",
                "The picture of a saved Studio scene. Rendered at twice its size over several frames and brought down.\nA larger one makes a larger scene file.")).Under("Thumbnails");
            MakerCard = Add(new BoolParam("MakerCard", true, "Maker Card",
                "Character cards in the Maker rendered at twice the size and brought down, at 504 x 704, with the look on screen."));
        }

        public CaptureQuality Quality()
        {
            return new CaptureQuality
            {
                FullResGi = _gi.Value,
                FullResSss = _sss.Value,
                FullResTextures = _textures.Value,
                HiResProbes = _probes.Value,
                HiResSsr = _ssr.Value,
                HiResVolumetrics = _volumetrics.Value,
                CtaaSupersampling = _ctaa.Value,
                VideoCtaaSubPasses = UnityEngine.Mathf.RoundToInt(VideoSubPasses.Value),
            };
        }

        public override void Apply(RenderContext context) { }

        public override string Notice(RenderContext context)
        {
            if (ScreencapHooks.Installed == false)
                return "Screencap (BepisPlugins' Screenshot Manager) is not installed: captures are not taken over.";
            if (ScreencapHooks.AlphaWanted())
                return "Transparent shots: the mask comes right with Hanmen / NEXT-GEN body, face, hair and clothing shaders.";
            return null;
        }
    }
}
