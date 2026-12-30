using System;
using HS2PostProcessing.Core;
using HS2PostProcessing.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace HS2PostProcessing.Modules
{
    [Serializable, PostProcess(typeof(ModuleEffectRenderer<SunShaftsEffect>), PostProcessEvent.BeforeStack, "HS2/Sun Shafts")]
    internal sealed class SunShaftsEffect : ModuleEffect { }

    /// <summary>
    /// Rays of light from the sun through gaps in the scene, by radial blur of the sky (Graphics'
    /// Sun Shafts HDR). The sky is found from depth, so the camera renders a depth texture.
    /// </summary>
    internal sealed class SunShafts : Module
    {
        public enum Source { Sun, Position }
        public enum Blend { Screen, Add }

        public override string Id => "SunShafts";
        public override string Name => "Sun Shafts";
        public override Tab Tab => Tab.PostProcessing;
        public override string Sub => "Bloom";

        private static readonly int BlendId = Shader.PropertyToID("_Blend"), BlurRadius = Shader.PropertyToID("_BlurRadius4"), SunPosition = Shader.PropertyToID("_SunPosition"),
            SunThreshold = Shader.PropertyToID("_SunThreshold"), SunColor = Shader.PropertyToID("_SunColor"), ColorBuffer = Shader.PropertyToID("_ColorBuffer"),
            TempA = Shader.PropertyToID("_HS2SunShaftsA"), TempB = Shader.PropertyToID("_HS2SunShaftsB"), SkyboxId = Shader.PropertyToID("_Skybox");
        private readonly ChoiceParam<Source> _source;
        private readonly BoolParam _useDepth;
        private RenderTexture _skybox;
        /// <summary>The format the sky's texture was asked for: its own <c>format</c> reads back as what DefaultHDR resolved to.</summary>
        private RenderTextureFormat _skyboxFormat;
        private readonly VectorParam _position;
        private readonly FloatParam _intensity, _blurRadius, _maxRadius, _iterations, _blend;
        private readonly ColorParam _color, _threshold;
        private readonly ChoiceParam<Blend> _mode;

        public SunShafts()
        {
            Switch(false);
            _source = Add(new ChoiceParam<Source>("Source", Source.Sun, new[] { Source.Sun, Source.Position }, new[] { "Sun Light", "Position" },
                tooltip: "Sun Light follows the scene's sun. Position is a point in the world."));
            _position = Add(new VectorParam("Position", Vector3.zero, tooltip: "The world point the shafts come from.")).When(() => _source.Value == Source.Position);
            _intensity = Add(new FloatParam("Intensity", 1.15f, 0f, 10f));
            _color = Add(new ColorParam("Color", Color.white));
            _threshold = Add(new ColorParam("Threshold", new Color(0.87f, 0.74f, 0.65f), tooltip: "Only sky brighter than this casts shafts."));
            _blurRadius = Add(new FloatParam("Range", 2.5f, 0f, 10f, label: "Length"));
            _maxRadius = Add(new FloatParam("MaxRadius", 0.75f, 0.1f, 1f, label: "Radius"));
            _iterations = Add(new FloatParam("RangeIterations", 2f, 1f, 4f, "0", label: "Quality")).Adv();
            _mode = Add(new ChoiceParam<Blend>("BlendMode", Blend.Screen, new[] { Blend.Screen, Blend.Add }, new[] { "Screen", "Add" }, label: "Blend")).Adv();
            _blend = Add(new FloatParam("Blend", 0.5f, 0f, 1f, label: "Mix")).Adv();
            _useDepth = Add(new BoolParam("UseDepthTexture", true, "Use Depth Texture",
                "Finds the sky from depth. Off compares the picture with the skybox instead, for scenes whose sky writes depth.")).Adv();
            ModuleEffects.Register<SunShaftsEffect>(Render, () => _useDepth.Value ? DepthTextureMode.Depth : DepthTextureMode.None);
        }

        public override void Apply(RenderContext context)
        {
            context.Get<SunShaftsEffect>().enabled.Override(Enabled.Value);
            // The skybox copy is a full-screen HDR texture; it is only kept while it is used.
            if ((Enabled.Value == false || _useDepth.Value) && _skybox != null)
            {
                UnityEngine.Object.Destroy(_skybox);
                _skybox = null;
            }
        }

        public override string Notice(RenderContext context)
        {
            if (Enabled.Value && _source.Value == Source.Sun && RenderSettings.sun == null)
                return "The scene has no sun light; set one in Lights, or use Position.";
            return null;
        }

        private void Render(PostProcessRenderContext context)
        {
            Shader shader = Bundles.Load<Shader>("sunshaftshdr.unity3d", "Assets/SunShaftsHDR/Shaders/SunShaftsHDR.shader");
            Camera camera = context.camera;
            if (shader == null)
            {
                ModuleEffects.PassThrough(context);
                return;
            }

            Vector3 v;
            if (_source.Value == Source.Sun && RenderSettings.sun != null)
                v = camera.WorldToViewportPoint(camera.transform.position - RenderSettings.sun.transform.forward * camera.farClipPlane * 0.5f);
            else if (_source.Value == Source.Position)
                v = camera.WorldToViewportPoint(_position.Value);
            else
                v = new Vector3(0.5f, 0.5f, -1f);

            PropertySheet sheet = context.propertySheets.Get(shader);
            CommandBuffer cmd = context.command;
            float radius = _blurRadius.Value;
            int w = context.width, h = context.height;
            sheet.properties.SetFloat(BlendId, _blend.Value);
            sheet.properties.SetVector(SunPosition, new Vector4(v.x, v.y, v.z, _maxRadius.Value));
            sheet.properties.SetVector(SunThreshold, _threshold.Value);

            // The sky mask: from depth, or (as Graphics did with depth off) where the picture matches
            // the skybox, drawn on its own into a texture first.
            cmd.GetTemporaryRT(TempA, w, h, 0, FilterMode.Bilinear, context.sourceFormat);
            cmd.GetTemporaryRT(TempB, w, h, 0, FilterMode.Bilinear, context.sourceFormat);
            sheet.properties.SetVector(BlurRadius, new Vector4(1f, 1f, 0f, 0f) * radius);
            if (_useDepth.Value)
                cmd.BlitFullscreenTriangle(context.source, TempA, sheet, 2);
            else
            {
                sheet.properties.SetTexture(SkyboxId, Skybox(camera, w, h));
                cmd.BlitFullscreenTriangle(context.source, TempA, sheet, 3);
            }

            // Radial blur, the step growing each pass. A blit copies the property block when it is
            // recorded, so setting the radius between blits gives each its own.
            int iterations = Mathf.Clamp(Mathf.RoundToInt(_iterations.Value), 1, 4);
            float step = radius / 768f;
            for (int i = 0; i < iterations; ++i)
            {
                sheet.properties.SetVector(BlurRadius, new Vector4(step, step, 0f, 0f));
                cmd.BlitFullscreenTriangle(TempA, TempB, sheet, 1);
                step = radius * ((i * 2f + 1f) * 6f) / 768f;
                sheet.properties.SetVector(BlurRadius, new Vector4(step, step, 0f, 0f));
                cmd.BlitFullscreenTriangle(TempB, TempA, sheet, 1);
                step = radius * ((i * 2f + 2f) * 6f) / 768f;
            }

            Color c = _color.Value.linear * _intensity.Value;
            sheet.properties.SetVector(SunColor, v.z >= 0f ? new Vector4(c.r, c.g, c.b, c.a) : Vector4.zero);   // no shafts from behind the camera
            cmd.SetGlobalTexture(ColorBuffer, TempA);
            cmd.BlitFullscreenTriangle(context.source, context.destination, sheet, _mode.Value == Blend.Add ? 0 : 4);
            cmd.ReleaseTemporaryRT(TempA);
            cmd.ReleaseTemporaryRT(TempB);
        }

        /// <summary>The camera's skybox alone, redrawn each frame (GL.ClearWithSkybox, as Graphics did).</summary>
        private Texture Skybox(Camera camera, int w, int h)
        {
            RenderTextureFormat format = camera.allowHDR ? RenderTextureFormat.DefaultHDR : RenderTextureFormat.Default;
            // Against the format asked for, not the texture's: DefaultHDR never reads back as itself,
            // and comparing with it made a new texture every frame for as long as the camera was HDR.
            if (_skybox == null || _skybox.width != w || _skybox.height != h || _skyboxFormat != format)
            {
                _skyboxFormat = format;
                if (_skybox != null)
                    UnityEngine.Object.Destroy(_skybox);
                _skybox = new RenderTexture(w, h, 0, format) { name = "Sun Shafts Skybox", hideFlags = HideFlags.DontSave };
            }
            RenderTexture active = RenderTexture.active;
            RenderTexture.active = _skybox;
            GL.ClearWithSkybox(false, camera);
            RenderTexture.active = active;
            return _skybox;
        }
    }
}
