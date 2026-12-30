using HS2PostProcessing.Core;
using UnityEngine;
using SegiEffect = HS2PostProcessing.Effects.SEGI.SEGI;

namespace HS2PostProcessing.Modules
{
    /// <summary>
    /// SEGI, Graphics' other GI engine: the scene is voxelised around the camera and light is cone
    /// traced through the voxels - bounce light, sky light and occlusion that reach off screen, at a
    /// price. Its traced reflections go in through Graphics' deferred reflections pass. Deferred only.
    /// </summary>
    internal sealed class Segi : Module
    {
        public override string Id => "SEGI";
        public override string Name => "SEGI";
        public override Tab Tab => Tab.GlobalIllumination;
        public override string Sub => "Lighting";

        private readonly FieldBinding<SegiEffect> _fields = new FieldBinding<SegiEffect>();
        private readonly CameraComponent<SegiEffect> _effect = new CameraComponent<SegiEffect>();

        public Segi()
        {
            Switch(false);
            Bind(new FloatParam("GiGain", 1f, 0f, 8f, label: "GI Gain", tooltip: "How bright the bounced light is.", softMax: 4f), "giGain");
            Bind(new FloatParam("NearLightGain", 1f, 0f, 4f, label: "Near Light Gain"), "nearLightGain");
            Bind(new FloatParam("SkyIntensity", 0.7f, 0f, 8f, label: "Sky Intensity"), "skyIntensity");
            Bind(new ColorParam("SkyColor", Color.grey, label: "Sky Colour"), "skyColor");
            Bind(new BoolParam("SphericalSkylight", true, "Spherical Sky", "Sky light from all around, not just from above."), "sphericalSkylight");
            Bind(new FloatParam("SoftSunlight", 0f, 0f, 16f, label: "Soft Sunlight"), "softSunlight");
            Bind(new BoolParam("InfiniteBounces", false, "Infinite Bounces"), "infiniteBounces");
            Bind(new FloatParam("SecondaryBounceGain", 1f, 0f, 2f, label: "Bounce Gain"), "secondaryBounceGain").Adv();

            Bind(new ChoiceParam<SegiEffect.VoxelResolution>("VoxelResolution", SegiEffect.VoxelResolution.high,
                new[] { SegiEffect.VoxelResolution.low, SegiEffect.VoxelResolution.high }, new[] { "Low", "High" }, "Voxel Resolution"), "voxelResolution").Under("Voxels");
            Bind(new BoolParam("VoxelAA", true, "Voxel AA"), "voxelAA");
            Bind(new FloatParam("VoxelSpaceSize", 100f, 1f, 500f, "0", "Voxel Space", "How far around the camera is voxelised, in metres."), "voxelSpaceSize");
            Bind(new FloatParam("ShadowSpaceSize", 50f, 1f, 500f, "0", "Shadow Space"), "shadowSpaceSize");
            Bind(new FloatParam("InnerOcclusionLayers", 1f, 0f, 2f, "0", "Inner Occlusion Layers"), "innerOcclusionLayers").Adv();
            Bind(new MaskParam("GiCullingMask", DefaultMask(), "Layers", "What is voxelised."), "giCullingMask").Adv();
            Bind(new BoolParam("GaussianMipFilter", true, "Gaussian Mip Filter"), "gaussianMipFilter").Adv();
            BoolParam update = Bind(new BoolParam("UpdateGI", true, "Update GI", "Voxelises the scene again as it changes."), "updateGI");
            Bind(new FloatParam("UpdateGIRateInt", 8f, 1f, 60f, "0", "Update Every (frames)"), "updateGIRateInt").When(() => update.Value).Adv();
            Bind(new FloatParam("UpdateGIRateFloat", 0.125f, 0f, 2f, "0.000", "Update Rate"), "updateGIRateFloat").When(() => update.Value).Adv();

            Bind(new FloatParam("Cones", 35f, 1f, 128f, "0", tooltip: "Cones traced per pixel."), "cones").Under("Tracing");
            Bind(new FloatParam("ConeTraceSteps", 8f, 1f, 32f, "0", "Steps"), "coneTraceSteps");
            Bind(new FloatParam("ConeLength", 1f, 0.1f, 2f, label: "Cone Length"), "coneLength");
            Bind(new FloatParam("ConeWidth", 4f, 0.5f, 6f, label: "Cone Width"), "coneWidth");
            Bind(new FloatParam("ConeTraceBias", 0.63f, 0f, 4f, label: "Trace Bias"), "coneTraceBias");
            Bind(new FloatParam("SecondaryCones", 6f, 3f, 16f, "0", "Bounce Cones"), "secondaryCones").Adv();
            Bind(new BoolParam("HalfResolution", true, "Half Resolution"), "halfResolution");
            Bind(new BoolParam("StochasticSampling", true, "Stochastic Sampling"), "stochasticSampling");
            Bind(new BoolParam("UseBilateralFiltering", true, "Bilateral Filter"), "useBilateralFiltering");
            Bind(new FloatParam("TemporalBlendWeight", 0.15f, 0.01f, 1f, label: "Temporal Blend"), "temporalBlendWeight");

            Bind(new FloatParam("OcclusionStrength", 1f, 0f, 4f, label: "Strength"), "occlusionStrength").Under("Occlusion");
            Bind(new FloatParam("NearOcclusionStrength", 0f, 0f, 4f, label: "Near Strength"), "nearOcclusionStrength");
            Bind(new FloatParam("FarOcclusionStrength", 1f, 0.1f, 4f, label: "Far Strength"), "farOcclusionStrength").Adv();
            Bind(new FloatParam("FarthestOcclusionStrength", 1f, 0.1f, 4f, label: "Farthest Strength"), "farthestOcclusionStrength").Adv();
            Bind(new FloatParam("OcclusionPower", 1f, 0.001f, 4f, label: "Power"), "occlusionPower");
            Bind(new FloatParam("SecondaryOcclusionStrength", 1f, 0.1f, 4f, label: "Bounce Strength"), "secondaryOcclusionStrength").Adv();

            BoolParam reflections = Bind(new BoolParam("DoReflections", true, "Reflections", "Traced reflections, added in the deferred reflections pass."), "doReflections").Under("Reflections");
            Bind(new FloatParam("ReflectionSteps", 32f, 12f, 128f, "0", "Steps"), "reflectionSteps").When(() => reflections.Value);
            Bind(new FloatParam("ReflectionOcclusionPower", 0.2f, 0.001f, 4f, "0.000", "Occlusion Power"), "reflectionOcclusionPower").When(() => reflections.Value);
            Bind(new FloatParam("SkyReflectionIntensity", 1f, 0f, 1f, label: "Sky Intensity"), "skyReflectionIntensity").When(() => reflections.Value);
            Bind(new BoolParam("ReflectionDownsampling", false, "Half Resolution"), "reflectionDownsampling").When(() => reflections.Value).Adv();

            Bind(new ChoiceParam<SegiEffect.DebugTools>("DebugTools", SegiEffect.DebugTools.Off,
                new[] { SegiEffect.DebugTools.Off, SegiEffect.DebugTools.GI, SegiEffect.DebugTools.Voxels, SegiEffect.DebugTools.SunDepthTexture, SegiEffect.DebugTools.Reflections },
                new[] { "Off", "GI", "Voxels", "Sun Depth", "Reflections" }, "Debug"), "debugTools").Adv().Under("Debug");

        }

        private static int DefaultMask()
        {
            int mask = 0;
            foreach (string name in new[] { "Chara", "Map" })
            {
                int layer = LayerMask.NameToLayer(name);
                if (layer >= 0)
                    mask |= 1 << layer;
            }
            return mask != 0 ? mask : -1;
        }

        private P Bind<P>(P param, string field) where P : Param
        {
            return Add(_fields.Bind(param, field));
        }

        /// <summary>A still traces the GI at full size (Graphics' Hi-Res GI).</summary>
        public override void Capture(CaptureScope c)
        {
            if (Enabled.Value && c.Quality.FullResGi && c.Video == false)
                c.Set(Find("HalfResolution"), false);
        }

        public override void Apply(RenderContext context)
        {
            // Old SSS renders its lighting texture in Forward with a replacement shader.
            // Only run SEGI on the deferred scene camera that supplies its G-buffers.
            bool deferred = context.Camera != null && context.Camera.actualRenderingPath == RenderingPath.DeferredShading;
            SegiEffect e = _effect.Sync(context, Enabled.Value && deferred);
            if (e != null)
            {
                _fields.Push(e);
                e.enabled = true;
            }
        }

        public override void Update(RenderContext context)
        {
            bool deferred = context.Camera != null && context.Camera.actualRenderingPath == RenderingPath.DeferredShading;
            if (_effect.Stale(context, Enabled.Value && deferred) || Enabled.Value && deferred == (_effect.Component == null || _effect.Component.enabled == false))
                Dirty = true;
        }

        public override string Notice(RenderContext context)
        {
            Camera camera = context.Camera;
            if (Enabled.Value && _effect.Component != null && _effect.Component.ResourceError != null)
                return _effect.Component.ResourceError;
            if (Enabled.Value && camera != null && camera.actualRenderingPath != RenderingPath.DeferredShading)
                return "SEGI needs the Deferred rendering path (Settings tab).";
            return null;
        }
    }
}
