using HS2PostProcessing.Core;
using HS2PostProcessing.Effects.Amplify;
using HS2PostProcessing.Effects.GTAO;
using HS2PostProcessing.Rendering;
using UnityEngine;

namespace HS2PostProcessing.Modules
{
    // AI-Shoujo ships Amplify Occlusion itself, as a type outside any namespace that would win over a
    // using directive; an alias inside the namespace keeps the name this plugin's in both games.
    using AmplifyOcclusionEffect = HS2PostProcessing.Effects.Amplify.AmplifyOcclusionEffect;

    /// <summary>
    /// A component of an effect kept on the main camera: added when the module is on, moved to a new
    /// camera when Camera.main changes, and switched off rather than removed when the module is off.
    /// </summary>
    internal sealed class CameraComponent<T> where T : Behaviour
    {
        public T Component { get; private set; }

        /// <summary>The component, on the context's camera when wanted; null when not wanted or there is no camera.</summary>
        public T Sync(RenderContext context, bool wanted)
        {
            Camera camera = context.Camera;
            if (Component != null && (camera == null || Component.gameObject != camera.gameObject))
            {
                Object.Destroy(Component);
                Component = null;
            }
            if (wanted == false || camera == null)
            {
                if (Component != null)
                    Component.enabled = false;
                return null;
            }
            if (Component == null)
                Component = camera.GetComponent<T>() ?? camera.gameObject.AddComponent<T>();
            return Component;
        }

        /// <summary>Whether the camera changed under it, so the module should apply again.</summary>
        public bool Stale(RenderContext context, bool wanted)
        {
            if (wanted == false)
                return false;
            return Component == null ? context.Camera != null : context.Camera != null && Component.gameObject != context.Camera.gameObject;
        }
    }

    /// <summary>
    /// Amplify Occlusion, one of Graphics' ambient occlusion engines (they combine): horizon-based
    /// occlusion with its own blur and temporal filter, injected before lighting or laid over it.
    /// </summary>
    internal sealed class AmplifyOcclusion : Module
    {
        public enum Method { AfterLighting, BeforeLighting, Debug }

        public override string Id => "AmplifyOcclusion";
        public override string Name => "Amplify Occlusion";
        public override Tab Tab => Tab.GlobalIllumination;
        public override string Sub => "Occlusion";

        private readonly FieldBinding<AmplifyOcclusionEffect> _fields = new FieldBinding<AmplifyOcclusionEffect>();
        private readonly ChoiceParam<Method> _method;
        private readonly CameraComponent<AmplifyOcclusionEffect> _effect = new CameraComponent<AmplifyOcclusionEffect>();
        private RenderContext _context;
        private int _version;

        public AmplifyOcclusion()
        {
            Switch(false);
            _method = Add(new ChoiceParam<Method>("ApplyMethod", Method.BeforeLighting, new[] { Method.BeforeLighting, Method.AfterLighting, Method.Debug },
                new[] { "Before Lighting", "After Lighting", "Debug" }, "Apply",
                "Before Lighting darkens only ambient light and reflections (Deferred only); After Lighting lays the occlusion over the picture."));
            Bind(new FloatParam("Intensity", 1f, 0f, 1f), "Intensity");
            Bind(new ColorParam("Tint", Color.black, tooltip: "The colour occlusion darkens towards."), "Tint");
            Bind(new FloatParam("Radius", 2f, 0f, 32f), "Radius");
            Bind(new FloatParam("PowerExponent", 1.8f, 0f, 16f, label: "Power"), "PowerExponent");
            Bind(new FloatParam("Bias", 0.05f, 0f, 0.99f, "0.000"), "Bias");
            Bind(new FloatParam("Thickness", 1f, 0f, 1f), "Thickness");
            Bind(new ChoiceParam<SampleCountLevel>("SampleCount", SampleCountLevel.High,
                new[] { SampleCountLevel.Low, SampleCountLevel.Medium, SampleCountLevel.High, SampleCountLevel.VeryHigh },
                new[] { "Low", "Medium", "High", "Very High" }, "Samples"), "SampleCount");
            Bind(new ChoiceParam<AmplifyOcclusionEffect.PerPixelNormalSource>("PerPixelNormals", AmplifyOcclusionEffect.PerPixelNormalSource.Camera,
                new[] { AmplifyOcclusionEffect.PerPixelNormalSource.None, AmplifyOcclusionEffect.PerPixelNormalSource.Camera,
                    AmplifyOcclusionEffect.PerPixelNormalSource.GBuffer, AmplifyOcclusionEffect.PerPixelNormalSource.OctaEncoded },
                new[] { "None", "Camera", "G-Buffer", "Octa" }, "Normals", "Where per-pixel normals come from: G-Buffer needs Deferred."), "PerPixelNormals").Adv();
            Bind(new BoolParam("Downsample", true, tooltip: "Computes at half resolution."), "Downsample").Adv();
            Bind(new BoolParam("CacheAware", true, "Cache Aware"), "CacheAware").Adv();
            Bind(new BoolParam("MultiBounce", true, "Multi Bounce", "Lightens occlusion on bright surfaces, as light bounces between them."), "MultiBounce");

            BoolParam fade = Bind(new BoolParam("FadeEnabled", false, "Distance Fade", "Changes the occlusion with distance."), "FadeEnabled").Under("Distance Fade");
            System.Func<bool> fading = () => fade.Value;
            Bind(new FloatParam("FadeStart", 100f, 0f, 1000f, "0", "Start"), "FadeStart").When(fading);
            Bind(new FloatParam("FadeLength", 50f, 0f, 1000f, "0", "Length"), "FadeLength").When(fading);
            Bind(new FloatParam("FadeToIntensity", 0f, 0f, 1f, label: "Intensity"), "FadeToIntensity").When(fading);
            Bind(new ColorParam("FadeToTint", Color.black, label: "Tint"), "FadeToTint").When(fading);
            Bind(new FloatParam("FadeToRadius", 2f, 0f, 32f, label: "Radius"), "FadeToRadius").When(fading);
            Bind(new FloatParam("FadeToPowerExponent", 1f, 0f, 16f, label: "Power"), "FadeToPowerExponent").When(fading);
            Bind(new FloatParam("FadeToThickness", 1f, 0f, 1f, label: "Thickness"), "FadeToThickness").When(fading);

            BoolParam blur = Bind(new BoolParam("BlurEnabled", true, "Blur"), "BlurEnabled").Under("Filtering");
            Bind(new FloatParam("BlurRadius", 3f, 1f, 4f, "0", "Blur Radius"), "BlurRadius").When(() => blur.Value);
            Bind(new FloatParam("BlurPasses", 1f, 1f, 4f, "0", "Blur Passes"), "BlurPasses").When(() => blur.Value);
            Bind(new FloatParam("BlurSharpness", 15f, 0f, 20f, "0.0", "Blur Sharpness"), "BlurSharpness").When(() => blur.Value);
            BoolParam filter = Bind(new BoolParam("FilterEnabled", true, "Temporal Filter",
                "Smooths the occlusion over frames. Off while the anti-aliasing is temporal, which does the same."), "FilterEnabled");
            Bind(new FloatParam("FilterBlending", 0.8f, 0f, 1f, label: "Blending"), "FilterBlending").When(() => filter.Value);
            Bind(new FloatParam("FilterResponse", 0.5f, 0f, 1f, label: "Response"), "FilterResponse").When(() => filter.Value);

            AmplifyOcclusionEffect.ExternalTemporalAA = () =>
            {
                PostProcessLayer layer = _context != null ? _context.Layer : null;
                return Effects.CTAA.Ctaa.Instance.Values.Enabled || layer != null && layer.enabled
                    && (layer.antialiasingMode == PostProcessLayer.Antialiasing.TemporalAntialiasing || layer.antialiasingMode == PostProcessLayer.Antialiasing.AdvancedUpscaling);
            };
        }

        private P Bind<P>(P param, string field) where P : Param
        {
            return Add(_fields.Bind(param, field));
        }

        public override void Apply(RenderContext context)
        {
            _context = context;
            ++_version;
            AmplifyOcclusionEffect e = _effect.Sync(context, Enabled.Value);
            if (e == null)
                return;
            _fields.Push(e);
            e.ApplyMethod = _method.Value == Method.BeforeLighting ? AmplifyOcclusionEffect.ApplicationMethod.Deferred
                : _method.Value == Method.Debug ? AmplifyOcclusionEffect.ApplicationMethod.Debug : AmplifyOcclusionEffect.ApplicationMethod.PostEffect;
            e.enabled = true;
        }

        public override void Update(RenderContext context)
        {
            if (_effect.Stale(context, Enabled.Value))
                Dirty = true;
        }
    }

    /// <summary>
    /// Ground Truth Ambient Occlusion with reflection occlusion (Graphics' GTRO), the other engine:
    /// it darkens ambient light and reflections in creases through the deferred reflections pass,
    /// so it needs the Deferred rendering path.
    /// </summary>
    internal sealed class GroundTruthOcclusion : Module
    {
        public override string Id => "GTAO";
        public override string Name => "GTRO";
        public override Tab Tab => Tab.GlobalIllumination;
        public override string Sub => "Occlusion";

        private readonly FieldBinding<GroundTruthAmbientOcclusion> _fields = new FieldBinding<GroundTruthAmbientOcclusion>();
        private readonly CameraComponent<GroundTruthAmbientOcclusion> _effect = new CameraComponent<GroundTruthAmbientOcclusion>();

        public GroundTruthOcclusion()
        {
            Switch(false);
            Bind(new FloatParam("Intensity", 1f, 0f, 1f), "Intensity");
            Bind(new FloatParam("Radius", 2.5f, 1f, 5f), "Radius");
            Bind(new FloatParam("Power", 1f, 1f, 8f), "Power");
            Bind(new BoolParam("MultiBounce", true, "Multi Bounce"), "MultiBounce");
            Bind(new FloatParam("DirSampler", 4f, 1f, 4f, "0", "Directions", "Directions sampled around each pixel."), "DirSampler").Under("Quality");
            Bind(new FloatParam("SliceSampler", 8f, 1f, 8f, "0", "Steps", "Steps along each direction."), "SliceSampler");
            Bind(new FloatParam("Sharpeness", 0.25f, 0f, 1f, label: "Sharpness"), "Sharpeness").Under("Filtering");
            Bind(new FloatParam("TemporalScale", 1f, 1f, 5f, label: "Temporal Scale"), "TemporalScale");
            Bind(new FloatParam("TemporalResponse", 1f, 0f, 1f, label: "Temporal Response"), "TemporalResponse");
            Bind(new ChoiceParam<GroundTruthAmbientOcclusion.OutPass>("Debug", GroundTruthAmbientOcclusion.OutPass.OFF,
                new[] { GroundTruthAmbientOcclusion.OutPass.OFF, GroundTruthAmbientOcclusion.OutPass.AO, GroundTruthAmbientOcclusion.OutPass.RO, GroundTruthAmbientOcclusion.OutPass.BentNormal },
                new[] { "Off", "AO", "RO", "Bent Normal" }, tooltip: "Shows the occlusion, the reflection occlusion or the bent normals."), "Debug").Adv();
        }

        private P Bind<P>(P param, string field) where P : Param
        {
            return Add(_fields.Bind(param, field));
        }

        public override void Apply(RenderContext context)
        {
            bool deferred = context.Camera != null && context.Camera.actualRenderingPath == RenderingPath.DeferredShading;
            GroundTruthAmbientOcclusion e = _effect.Sync(context, Enabled.Value && deferred);
            if (e == null)
            {
                Shader.SetGlobalInt(DeferredReflections.GtroEnabled, 0);
                return;
            }
            _fields.Push(e);
            e.MarkDirty();
            e.enabled = true;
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
            if (Enabled.Value && camera != null && camera.actualRenderingPath != RenderingPath.DeferredShading)
                return "GTRO needs the Deferred rendering path (Settings tab).";
            return null;
        }
    }
}
