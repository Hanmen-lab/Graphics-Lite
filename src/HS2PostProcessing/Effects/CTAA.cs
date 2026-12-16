// LIVENDA CTAA - cinematic temporal anti-aliasing (c) Livenda Labs, as Graphics shipped it
// (Shared/Standard Image Effects/CTAA), as a post-processing effect of this stack's own.
//
// Graphics ran CTAA as a component on the camera with a second camera on top of it: the component
// kept the accumulation buffers, jittered the projection in OnPreCull and forced its supersampled
// mode through the camera's target texture, and a PPv2 effect after the stack only resolved with
// the result. That is what put CTAA outside the stack - no motion from the context, no share of a
// capture's warm-up, and a viewport and a target to put back by hand whenever the mode changed (a
// capture had to force it to STANDARD or its screenshots came out black). Here the pass is the
// stack's: the history, the resolve and the buffers live in the renderer, its size and its motion
// vectors come from the context, and CTAA is one entry in the same profile as every other effect.
// Nothing takes the camera's target and nothing touches its viewport - and the supersampling those
// two things bought is gone with them, because a pass is handed a frame that was already drawn (see
// Ctaa.RenderWidth; a capture's own supersampling is Screencap's and the camera renders larger).
//
// What is left on the camera is the one thing a command buffer cannot do: the sub-pixel projection
// jitter has to be in place before Unity starts drawing, so <see cref="CtaaJitter"/> applies it in
// OnPreCull, as the old component did. <see cref="Ctaa"/> is the effect itself, and the two share
// the jitter table so the frame that was drawn is the frame that gets accumulated.
//
// What is left on the camera is the one thing a command buffer cannot do: the sub-pixel projection
// jitter has to be in place before Unity starts drawing, so <see cref="CtaaJitter"/> applies it in
// OnPreCull, as the old component did. <see cref="Ctaa"/> is the effect itself, and the two share
// the jitter table so the frame that was drawn is the frame that gets accumulated.
using System;
using HS2PostProcessing.Core;
using HS2PostProcessing.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HS2PostProcessing.Effects.CTAA
{
    /// <summary>
    /// Graphics' supersampling modes, as its component had them. They no longer size CTAA's buffers -
    /// a pass inside the stack cannot render the camera larger, and larger buffers alone only sample
    /// up a frame that was already drawn (see <see cref="Ctaa.RenderWidth"/>) - so what a mode means
    /// here is a request of the screenshot engine: supersample a capture (see
    /// <see cref="AntiAliasing.CtaaSupersamples"/>), which is what Graphics' own screenshot switch did
    /// to CTAA by putting it into one of these. The names are kept because looks and scene files store
    /// the mode by them.
    /// </summary>
    internal enum CtaaMode
    {
        Standard = 0,
        Soft = 1,
        Ultra = 2
    }

    /// <summary>
    /// The CTAA resolve, as an effect of the post-processing stack: one pass that accumulates the
    /// frame into a history buffer with the context's motion vectors, and an optional sharpen before
    /// it (Graphics' pre-enhance, which is what the look's "Sharpness" drives).
    ///
    /// The module holds the values and reads them into <see cref="Settings"/> when it applies; this
    /// class only renders. It is a singleton because the settings type PPv2 knows is an empty marker
    /// (ModuleEffect): the renderer of that type hands PPv2's calls here.
    /// </summary>
    internal sealed class Ctaa
    {
        /// <summary>What the anti-aliasing module sets, and what decides whether the pass runs at all.</summary>
        internal sealed class Settings
        {
            public bool Enabled;
            /// <summary>Frames blended by re-projection (Graphics' TemporalStability).</summary>
            public int TemporalStability = 6;
            public float HdrResponse = 1.2f;
            public float EdgeResponse = 0.5f;
            /// <summary>Sharpening added with motion; 0 turns the pre-enhance pass off, as Graphics did.</summary>
            public float AdaptiveSharpness = 0.2f;
            public float TemporalJitterScale = 0.475f;
        }

        public static readonly Ctaa Instance = new Ctaa();

        public readonly Settings Values = new Settings();

        private const string Bundle = "ctaav3.unity3d";
        private const string AccumName = "HS2PostProcessing CTAA history";
        private const float AdaptiveResolve = 3000f;

        private static class Ids
        {
            public static readonly int Accum = Shader.PropertyToID("_Accum");
            public static readonly int ControlParams = Shader.PropertyToID("_ControlParams");
            public static readonly int AdaptiveResolve = Shader.PropertyToID("_AdaptiveResolve");
            public static readonly int MotionIsZero = Shader.PropertyToID("_MotionIsZero");
            public static readonly int AntiShimmer = Shader.PropertyToID("_AntiShimmer");
            public static readonly int DelValues = Shader.PropertyToID("_delValues");
            public static readonly int MotionDelta = Shader.PropertyToID("_motionDelta");
            public static readonly int MotionDeltaDynamic = Shader.PropertyToID("_motionDeltaDynamic");
            public static readonly int AexCtaa = Shader.PropertyToID("_AEXCTAA");
            public static readonly int AeyCtaa = Shader.PropertyToID("_AEYCTAA");
            public static readonly int AesCtaa = Shader.PropertyToID("_AESCTAA");
            public static readonly int AemaxCtaa = Shader.PropertyToID("_AEMAXCTAA");
            public static readonly int Sharpened = Shader.PropertyToID("_CTAASharpened");
            public static readonly int Resolved = Shader.PropertyToID("_CTAAResolved");
            /// <summary>The width the accumulation is running at, for the sharpening's texel size.</summary>
            public static readonly int ActiveWidth = Shader.PropertyToID("_ActiveWidth");

        }

        private Material _accumulate;
        private Material _enhance;
        private bool _triedShaders;

        private RenderTexture _historyRead, _historyWrite;
        private RenderTextureFormat _historyFormat;
        private bool _firstFrame = true;

        /// <summary>The camera the history belongs to; another one starts it clean.</summary>
        public int CameraId => _cameraId;

        private int _cameraId;

        /// <summary>Graphics' jitter table, shared with <see cref="CtaaJitter"/>.</summary>
        private static readonly float[] XJitter = { 0.5f, -0.25f, 0.75f, -0.125f, 0.625f, 0.575f, -0.875f, 0.0625f, -0.3f, 0.75f, -0.25f, -0.625f, 0.325f, 0.975f, -0.075f, 0.625f };
        private static readonly float[] YJitter = { 0.33f, -0.66f, 0.51f, 0.44f, -0.77f, 0.12f, -0.55f, 0.88f, -0.83f, 0.14f, 0.71f, -0.34f, 0.87f, -0.12f, 0.75f, 0.08f };

        // Graphics' delValues, and the sharpness curve its SetCTAA_Parameters derives from AdaptiveSharpness.
        private static readonly Vector4 DelValues = new Vector4(0.01f, 2.0f, 0.5f, 0.3f);
        private float _cachedSharpness = -1f, _cachedJitter = -1f;
        private float _preEnhanceStrength = 1f, _preEnhanceClamp = 0.005f;

        /// <summary>
        /// One entry of the jitter table scaled by the look's amount, before it becomes a projection
        /// offset. The projection offset is <c>(value * 2 - 1) / pixelSize</c>, exactly as Graphics'
        /// JitterCam did; the division happens once, at the call site.
        /// </summary>
        internal static Vector2 JitterOffset(int frame, float scale)
        {
            int i = frame & 15;
            return new Vector2(XJitter[i] * scale, YJitter[i] * scale);
        }

        /// <summary>
        /// Takes the camera's projection back out of the jitter, for a camera that stops being
        /// jittered: without it the last offset stays in the matrix and the picture sits a fraction of
        /// a pixel off for as long as the camera lives.
        /// </summary>
        internal void ClearJitter(Camera camera)
        {
            if (camera == null)
                return;
            camera.ResetProjectionMatrix();
            camera.nonJitteredProjectionMatrix = camera.projectionMatrix;
        }

        /// <summary>Drops the accumulation, so the next frame resolves from itself alone.</summary>
        public void ResetHistory()
        {
            _firstFrame = true;
        }

        /// <summary>
        /// The shaders and the history buffers for this frame's camera and size. The layer builds its
        /// renderers itself, so a pass of ours first runs in the middle of a frame: all of this has to
        /// be lazy, and cheap after the first call.
        /// </summary>
        public void Prepare(PostProcessRenderContext context)
        {
            if (_triedShaders == false)
            {
                _triedShaders = true;
                _accumulate = Material("CTAA_PC.shader");
                // Optional: the resolve runs without the pre-enhance, and the look's sharpness is gone.
                _enhance = Material("CTAA_Enhance_PC.shader");
            }
            if (_accumulate == null)
                return;

            // The format asked for is kept and compared, not the buffer's own: a RenderTexture reports
            // what it resolved to (DefaultHDR comes back as ARGBHalf), so comparing that with the
            // context's format found a change on every frame, rebuilt both buffers and reseeded the
            // history from the current frame - no accumulation at all, only the jitter on screen.
            bool newFormat = _historyFormat != context.sourceFormat;
            CheckHistory(context, ref _historyRead, newFormat);
            // One history only: the resolve is written to a temporary and copied back (see Render).
            Destroy(ref _historyWrite);
            _historyFormat = context.sourceFormat;
            SetParameters();
        }

        /// <summary>
        /// The resolve: pre-enhance, accumulate with the history, and the result into the stack's
        /// destination. Everything it reads comes from the context - the frame it is handed and the
        /// motion vectors, which the camera carries because the pass asks for them.
        ///
        /// With Soft (see Ctaa.BufferScale) it resolves at the picture's size, so every blit into or out
        /// of the history scales between the two sizes; with Ultra it resolves at the render size and
        /// nothing is scaled. Either way the buffers follow whatever the camera was told to do.
        /// </summary>
        public void Render(PostProcessRenderContext context)
        {
            CommandBuffer cmd = context.command;
            int renderWidth = context.width, renderHeight = context.height;
            int bufferWidth = RenderWidth(context), bufferHeight = RenderHeight(context);
            if (Values.Enabled == false || _accumulate == null || bufferWidth <= 0 || bufferHeight <= 0)
            {
                ModuleEffects.PassThrough(context);
                return;
            }

            cmd.BeginSample("CTAA");

            RenderTargetIdentifier source = context.source;
            if (_enhance != null && _preEnhanceStrength > 0f)
            {
                // Graphics' pre-enhance: a small unsharp pass, kept by later frames' history. The radius
                // is exactly Graphics': one texel of the render (1 / ctx.width), which naturally gets
                // finer when supersampling renders larger - not a fixed fraction of the screen, which an
                // earlier attempt tried and which widened the kernel away from Graphics'.
                _enhance.SetFloat(Ids.AexCtaa, 1f / renderWidth);
                _enhance.SetFloat(Ids.AeyCtaa, 1f / renderHeight);
                _enhance.SetFloat(Ids.AesCtaa, _preEnhanceStrength);
                _enhance.SetFloat(Ids.AemaxCtaa, _preEnhanceClamp);
                // Point, as Graphics' PPv2 renderer made this one: the pass writes every texel of it.
                cmd.GetTemporaryRT(Ids.Sharpened, new RenderTextureDescriptor(renderWidth, renderHeight, context.sourceFormat, 0), FilterMode.Point);
                cmd.Blit(context.source, Ids.Sharpened, _enhance, 1);
                source = Ids.Sharpened;
            }

            // The history holds the last frame's resolve. This frame's is written to a temporary of the
            // same size and format and copied back whole, rather than into a second history kept for
            // it: at an 8K capture that second buffer was 253 MB of its own, where the temporary comes
            // out of the pool the stack's own same-sized buffers already fill. The copy is exact.
            RenderTexture history = _historyRead;
            var resolvedDesc = new RenderTextureDescriptor(history.width, history.height, history.format, 0) { sRGB = history.sRGB };
            cmd.GetTemporaryRT(Ids.Resolved, resolvedDesc, FilterMode.Bilinear);
            RenderTargetIdentifier write = Ids.Resolved;

            if (_firstFrame)
            {
                // Nothing to blend with yet: the history starts as this frame. It has to go into the
                // buffer the accumulate pass will READ next - history, not write - exactly as Graphics'
                // renderer seeded rtAccum0 before reading it as _Accum. Seeding the write buffer leaves
                // the read one empty for the first blend.
                cmd.Blit(source, history);
                _firstFrame = false;
            }

            _accumulate.SetFloat(Ids.AdaptiveResolve, AdaptiveResolve);
            _accumulate.SetFloat(Ids.MotionIsZero, 0f);
            _accumulate.SetFloat(Ids.MotionDelta, 0f);
            _accumulate.SetFloat(Ids.MotionDeltaDynamic, 0f);
            _accumulate.SetFloat(Ids.ActiveWidth, bufferWidth);
            _accumulate.SetVector(Ids.ControlParams, new Vector4(1f, Values.TemporalStability, Values.HdrResponse, Values.EdgeResponse));
            _accumulate.SetTexture(Ids.Accum, history);
            cmd.Blit(source, write, _accumulate);
            cmd.Blit(write, history);

            // The destination is the render's size, and the accumulation may be smaller than it: the
            // blit below is the single scaling that brings the resolve up to the render size, and the
            // layer's copy of the frame is what takes it down to the screen. Only one of the two runs,
            // because the accumulation is the render's size whenever they are the same (see
            // Ctaa.BufferScale) - Graphics' renderer had the same single step, its accum buffer being
            // the smaller one there.
            if (bufferWidth == renderWidth && bufferHeight == renderHeight)
            {
                cmd.Blit(write, context.destination);
            }
            else
            {
                int upscale = Shader.PropertyToID("_CTAAUpscale");
                cmd.GetTemporaryRT(upscale, new RenderTextureDescriptor(renderWidth, renderHeight, context.sourceFormat, 0), FilterMode.Bilinear);
                cmd.Blit(write, upscale);
                cmd.Blit(upscale, context.destination);
                cmd.ReleaseTemporaryRT(upscale);
            }

            cmd.ReleaseTemporaryRT(Ids.Resolved);
            cmd.EndSample("CTAA");
        }
        private void SetParameters()
        {
            // The anti-shimmer values are the material's from the first frame on, whatever the look
            // says (on the first call the curves below are worked out anyway).
            SetMaterialParameters();

            if (Mathf.Approximately(_cachedSharpness, Values.AdaptiveSharpness)
                && Mathf.Approximately(_cachedJitter, Values.TemporalJitterScale))
                return;

            _cachedSharpness = Values.AdaptiveSharpness;
            _cachedJitter = Values.TemporalJitterScale;

            _preEnhanceStrength = Values.AdaptiveSharpness > 0.01f ? Mathf.Lerp(0.2f, 2f, Values.AdaptiveSharpness) : 0f;
            _preEnhanceClamp = Mathf.Lerp(0.005f, 0.12f, Values.AdaptiveSharpness);
        }

        private void SetMaterialParameters()
        {
            if (_accumulate == null)
                return;
            // Graphics' anti-shimmer is off, as it always was here: it is for a still camera in an
            // architectural scene, with no dynamic objects. Its delValues are pushed anyway, because
            // the shader scales its stability by them before it looks at the flag.
            _accumulate.SetFloat(Ids.AntiShimmer, 0f);
            _accumulate.SetVector(Ids.DelValues, DelValues);
        }

        /// <summary>
        /// What CTAA does about supersampling, reported as Graphics' modes. It cannot ask the camera to
        /// render larger itself, so the answer describes the image it is handed and the picture that
        /// comes out of it:
        ///
        ///  - while something renders the camera larger than the picture the user gets, the pass
        ///    resolves at that larger size, and this says so: Graphics' CINA_SOFT. That is the
        ///    screenshot engine supersampling a capture (<see cref="Capture.CaptureEngine.SetTarget"/>),
        ///    or <see cref="CtaaSupersampling"/> doing it while playing - which is what Graphics' own
        ///    screenshot switch did to CTAA, by putting its component into a CINA mode.
        ///  - while the look's setting asks for Soft or Ultra and nothing is rendering larger, the
        ///    honest answer is that nothing happens: larger buffers would only sample a frame that was
        ///    already drawn up, which adds no detail (see <see cref="Ctaa.RenderWidth"/>).
        /// </summary>
        /// <summary>
        /// Graphics' Ultra is not offered on the screen: it resolves at twice the picture and renders at
        /// twice it as well, where this plugin's target is only ever twice the play area, so Ultra and
        /// Soft come out the same there. It still means something for a capture, where the engine's own
        /// multiplier is what a mode can raise (see <see cref="AntiAliasing.CtaaSupersamples"/>).
        /// </summary>
        public CtaaMode SupersampleMode
        {
            get
            {
                // While the camera renders larger, the mode is the one being carried out, not the look's
                // wish: Soft resolves at the picture's size and Ultra larger, which is Graphics' split
                // between CINA_SOFT and CINA_ULTRA. The look's own value is what it says otherwise.
                if (Supersampling || BufferScale > 1)
                    return BufferScale > 1 ? CtaaMode.Soft : CtaaMode.Ultra;
                return _supersampleMode;
            }
            set { _supersampleMode = value; }
        }

        /// <summary>
        /// Set while the camera renders larger than the picture the user gets, so the pass can report
        /// what it resolves at (<see cref="SupersampleMode"/>). The screenshot engine sets it in
        /// <see cref="Capture.CaptureEngine.SetTarget"/>, <see cref="CtaaSupersampling"/> while playing.
        /// </summary>
        public static bool Supersampling { get; set; }

        /// <summary>
        /// The width of the picture the user ends up with: the screen, or the capture's resolution. What
        /// the pass is handed is wider than this whenever it is supersampling, and the pre-enhance radius
        /// has to be a fraction of this one, not of its own buffer - otherwise the sharpening reaches a
        /// whole pixel of the picture and softens it instead.
        /// </summary>
        public static int OutputWidth = 1;

        /// <summary>
        /// What the pass resolves at, as a multiple of the picture the user gets. 1 is Graphics'
        /// CINA_SOFT, which supersamples only the camera's render and resolves at the picture's own
        /// size; 2 is its CINA_ULTRA, which resolves larger as well. <see cref="CtaaSupersampling"/>
        /// sets it while playing, and for a capture it stays 1 - the engine's own size is the render
        /// size there, and a resolve larger than that would have to sample a frame that was never drawn.
        /// </summary>
        public static int BufferScale = 1;

        private CtaaMode _supersampleMode = CtaaMode.Standard;

        /// <summary>
        /// The mode the look asks for, as set. <see cref="SupersampleMode"/> reports what is being carried
        /// out instead, which it works out from the buffers - so sizing the buffers from that one fed its
        /// own answer back and a change from Soft to Ultra never arrived.
        /// </summary>
        public CtaaMode LookMode => _supersampleMode;

        /// <summary>
        /// The size the accumulation runs at: the image the pass was handed, always. Graphics'
        /// supersampling needed the camera to render larger (its component took the camera's target and
        /// drew at twice the size), which a pass inside the stack cannot ask for - sizing the buffers
        /// larger instead only upsamples a frame that was already drawn, so it adds no detail, and the
        /// pre-enhance pass then reads those smoothed neighbours as if they were real samples. So a
        /// supersampled capture is made by the engine rendering larger, and then these buffers follow
        /// the context by themselves, because the context is that larger size
        /// (<see cref="Capture.CaptureEngine"/> sets the target after asking
        /// <see cref="AntiAliasing.CtaaSupersamples"/>). Supersampling the screen while playing has no
        /// such route at all and would have to be built the way FSR3 changes the viewport.
        /// </summary>
        public int RenderWidth(PostProcessRenderContext context) => Mathf.Max(1, context.width / Mathf.Max(1, BufferScale));

        public int RenderHeight(PostProcessRenderContext context) => Mathf.Max(1, context.height / Mathf.Max(1, BufferScale));

        /// <summary>
        /// The history buffer for this size and format. The size follows a capture and the render
        /// target, so a change starts the accumulation over rather than stretching what the last one
        /// left behind (and never leaves a buffer that no longer matches the picture).
        /// </summary>
        private void CheckHistory(PostProcessRenderContext context, ref RenderTexture history, bool newFormat)
        {
            int width = Mathf.Max(1, context.width / Mathf.Max(1, BufferScale));
            int height = Mathf.Max(1, context.height / Mathf.Max(1, BufferScale));
            RenderTextureFormat format = context.sourceFormat;
            if (history != null && history.width == width && history.height == height && newFormat == false)
                return;

            Destroy(ref history);
            history = new RenderTexture(width, height, 0, format, RenderTextureReadWrite.Default)
            {
                name = AccumName,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Repeat,
                hideFlags = HideFlags.HideAndDontSave
            };
            history.Create();
            ResetHistory();
        }

        /// <summary>
        /// Notices a camera change. The layer keeps one renderer per effect, so nothing else would: a
        /// new scene's camera is a new instance, and without this the first frame of it would blend
        /// into the last frame of the scene before.
        /// </summary>
        public void CheckCamera(PostProcessRenderContext context)
        {
            Camera camera = context.camera;
            int id = camera != null ? camera.GetInstanceID() : 0;
            if (id == _cameraId)
                return;

            _cameraId = id;
            ResetHistory();
        }

        /// <summary>Destroys the buffers: the layer releases its effect renderers when it is taken down.</summary>
        public void Release()
        {
            Destroy(ref _historyRead);
            Destroy(ref _historyWrite);
            ReleaseMaterial(ref _accumulate);
            ReleaseMaterial(ref _enhance);
            _triedShaders = false;
            _cachedSharpness = _cachedJitter = -1f;
            ResetHistory();
        }

        private static void ReleaseMaterial(ref Material material)
        {
            if (material != null)
                Object.DestroyImmediate(material);
            material = null;
        }

        private static void Destroy(ref RenderTexture texture)
        {
            if (texture != null)
            {
                texture.Release();
                Object.DestroyImmediate(texture);
            }
            texture = null;
        }

        /// <summary>
        /// A CTAA pass's material. The shader is this plugin's own build of it (unity/PPSBundle/Assets/CTAA,
        /// in pps303), not the binary in Graphics' ctaav3.unity3d: that one takes whatever the frame
        /// holds, and its own sharpening pass hands it negative channels on dark pixels. Red speckles
        /// on dark pixels were reported with it on an RTX 3090, and not on an RX 6800 XT with the same
        /// scene. The source here cleans what it reads and what it writes (see CTAA_PC.shader).
        ///
        /// Graphics' binary is still what is used when pps303 is an older one without the two shaders,
        /// and that is said in the log. With neither, the pass has no material and passes the image
        /// through - no anti-aliasing at all.
        /// </summary>
        private static Material Material(string name)
        {
            Shader shader = ResourceLoader.Asset<Shader>("Assets/CTAA/" + name);
            if (shader == null)
            {
                shader = Bundles.Load<Shader>(Bundle, "Assets/CTAAV3/" + name, false);
                if (shader != null)
                    Plugin.Logger.LogWarning("CTAA: " + name + " is not in pps303 (rebuild it from unity/PPSBundle); using the one in "
                        + Bundle + ", which can leave red speckles on dark pixels.");
            }
            if (shader == null)
            {
                Plugin.Logger.LogError("CTAA: no shader for " + name + " in pps303 or " + Bundle + "; CTAA passes the image through.");
                return null;
            }
            return new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }
    }

    /// <summary>
    /// CTAA's sub-pixel jitter, on the camera, because a projection matrix has to be jittered before
    /// Unity draws and a post-processing pass runs long after. Graphics' component also held the
    /// accumulation and forced its supersampled target through the camera; both are the effect's now,
    /// so all that is left here is the jitter and putting the projection back when it goes away.
    ///
    /// It is added and removed by the anti-aliasing module, and does nothing at all while the pass is
    /// off - one component, one camera, no state beyond where in the jitter table it is.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    internal sealed class CtaaJitter : MonoBehaviour
    {
        private Camera _camera;
        private int _frames;
        private Matrix4x4 _unjittered;
        private bool _jittered;

        /// <summary>
        /// Whether this camera can be jittered at all. An orthographic projection has no sub-pixel
        /// offset to give: the resolve would blend identical frames and only soften the picture, so
        /// CTAA asks this before it turns itself on.
        /// </summary>
        internal static bool Supported(Camera camera)
        {
            return camera != null && camera.orthographic == false;
        }

        /// <summary>Puts the jitter on the camera, or takes it off and gives the projection back.</summary>
        internal static void Attach(Camera camera, bool on)
        {
            if (camera == null)
                return;

            var jitter = camera.GetComponent<CtaaJitter>();
            if (on)
            {
                if (jitter == null)
                    camera.gameObject.AddComponent<CtaaJitter>();
            }
            else if (jitter != null)
            {
                jitter.enabled = false;
                Object.Destroy(jitter);
            }
        }

        private void OnEnable()
        {
            _camera = GetComponent<Camera>();
            // The accumulate pass reads _CameraMotionVectorsTexture, which only exists once the camera
            // asks for it. Graphics' own helper did this in Awake; the pass asks through the stack too,
            // but by the time the effect is enabled the camera is already rendering, so this is the
            // request that cannot be late.
            _camera.depthTextureMode |= DepthTextureMode.Depth | DepthTextureMode.MotionVectors;
            _frames = 0;
            // Said once, because it is the one thing that decides whether the temporal resolve converges
            // or smears: without the motion-vector texture, the shader re-projects by nothing and the
            // jittered frames blend on top of one another.
            Plugin.Logger.LogDebug("CTAA jitter on: depthTextureMode=" + _camera.depthTextureMode
                + " (wants MotionVectors=" + ((_camera.depthTextureMode & DepthTextureMode.MotionVectors) != 0) + ").");
        }

        private void OnDisable()
        {
            Ctaa.Instance.ClearJitter(_camera);
            _camera = null;
            _jittered = false;
        }

        private void OnPreCull()
        {
            if (_camera == null || Ctaa.Instance.Values.Enabled == false)
                return;

            Vector2 jitter = Ctaa.JitterOffset(_frames, Ctaa.Instance.Values.TemporalJitterScale);
            // Graphics' helper resets both: the motion-vector pass reads the world-to-camera matrix,
            // and a stale one there is a re-projection that points the wrong way.
            _camera.ResetWorldToCameraMatrix();
            _camera.ResetProjectionMatrix();
            // The non-jittered matrix has to be the projection *before* the jitter goes on: motion
            // vectors are written against it, and putting the jittered one there undoes the re-projection
            // the accumulate pass depends on. Graphics' helper did exactly this order.
            _camera.nonJitteredProjectionMatrix = _camera.projectionMatrix;
            _unjittered = _camera.projectionMatrix;
            _jittered = true;
            Matrix4x4 projection = _camera.projectionMatrix;
            // Graphics' JitterCam: the sub-pixel offset as [0,1] of a pixel, the table doubled and less
            // one. The division happens here, once - the table value itself was already scaled.
            projection.m02 += ((jitter.x * 2f) - 1f) / _camera.pixelRect.width;
            projection.m12 += ((jitter.y * 2f) - 1f) / _camera.pixelRect.height;
            _camera.projectionMatrix = projection;

            _frames = (_frames + 1) & 15;
        }

        /// <summary>
        /// The unjittered projection again, after every OnPreCull on the camera: the post-processing
        /// layer sets nonJitteredProjectionMatrix to the camera's projection in its own OnPreCull, and
        /// when that runs after this component's it takes the jittered one. Unity's motion vectors are
        /// built from it, so they then carry the jitter, and the resolve, which takes any motion as a
        /// cue to keep the current frame, stops blending: a jittering picture, more aliased than none.
        /// </summary>
        private void OnPreRender()
        {
            if (_jittered && _camera != null && Ctaa.Instance.Values.Enabled)
                _camera.nonJitteredProjectionMatrix = _unjittered;
        }
    }

    /// <summary>
    /// CTAA's supersampling while playing, the way Graphics did it: the camera renders into a target
    /// twice the screen and everything - geometry, lighting, the whole stack, CTAA included - runs at
    /// that size, so the picture is genuinely finer rather than a frame sampled up. The cost is real
    /// (four times the pixels), which is why it is a mode the look has to ask for.
    ///
    /// It cannot live in the pass: a pass is handed a frame that was already drawn, so the size has to
    /// change before rendering, on the camera. ScalableBufferManager is not an option either - its
    /// scale is capped at 1.0 (see Unity's ResizeBuffers), so it can only render smaller, never larger.
    ///
    /// Because the camera target is a texture of ours, Unity does not put the picture on screen by
    /// itself. A second camera does (<see cref="CtaaPresenter"/>), as Graphics' LayerRenderCam did: it
    /// draws nothing and copies the finished target down to the screen. The target stays on the main
    /// camera for the whole of the frame's rendering and comes off only once the frame is over, so
    /// that Studio's own code, which asks the camera where the mouse is, finds a camera of the screen's
    /// size. Taking it off any earlier - an earlier version did, in the layer's OnRenderImage - turns
    /// the camera into a screen camera in the middle of the frame, and Unity then renders it a second
    /// time: the picture on screen was that second, unsupersampled render, and the pass, built once at
    /// each size, threw its history away twice a frame (flicker, and a resolve at half the screen).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DefaultExecutionOrder(10001)]   // right after ViewportOutput, whose lease it must see
    internal sealed class CtaaSupersampling : MonoBehaviour
    {
        /// <summary>The target the camera renders into because of CTAA, or null. The presenter copies it to the screen.</summary>
        internal static RenderTexture Target { get; private set; }

        /// <summary>Puts the doubled target on the camera, or takes it off and gives the target back.</summary>
        internal static void Attach(Camera camera, bool on)
        {
            if (camera == null)
                return;

            var supersampling = camera.GetComponent<CtaaSupersampling>();
            if (on)
            {
                if (supersampling == null)
                    camera.gameObject.AddComponent<CtaaSupersampling>();
            }
            else if (supersampling != null)
            {
                supersampling.enabled = false;
                Object.Destroy(supersampling);
            }
        }

        /// <summary>
        /// The doubled picture, scaled down into where the presenter draws. A 2x2 box rather than a
        /// bilinear blit: there are four source texels per screen pixel, and a blit reads only a
        /// diagonal of them, which is visibly softer.
        /// </summary>
        internal static void Present(RenderTexture source, RenderTexture destination)
        {
            Material downscale = DownscaleMaterial();
            if (downscale != null)
                Graphics.Blit(source, destination, downscale);
            else
                Graphics.Blit(source, destination);
        }

        private static Material _downscale;
        private static bool _triedDownscale;

        private static Material DownscaleMaterial()
        {
            if (_triedDownscale == false)
            {
                _triedDownscale = true;
                Shader shader = ResourceLoader.Asset<Shader>("Assets/CTAA/Downscale2x.shader");
                if (shader != null)
                    _downscale = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                else
                    Plugin.Logger.LogWarning("CTAA: the 2x2 downscale shader is missing (rebuild pps303 from unity/PPSBundle); "
                        + "the supersampled copy falls back to a bilinear blit, which is softer.");
            }
            return _downscale;
        }

        private static readonly WaitForEndOfFrame EndOfFrame = new WaitForEndOfFrame();

        private Camera _camera;
        private Camera _presenter;
        private RenderTexture _target;
        private int _width, _height;

        /// <summary>
        /// The play area's size, as it was while the camera had no target. With our target on the
        /// camera, Screen.width/height report the target's size rather than the play area's, so the
        /// real size is kept from the frames in between.
        /// </summary>
        private int _screenWidth = 1, _screenHeight = 1;

        /// <summary>Said once per switch-on, so the log shows what size the mode really renders at.</summary>
        private bool _loggedTarget;

        // A capture's target is its own, and so is its size: the engine renders into it for as long
        // as the capture takes, and a doubled target put on the camera in the middle of that would
        // take the frame away from it - the old component's black screenshots.
        private static bool Busy => Capture.CaptureEngine.CaptureTarget;

        private void OnEnable()
        {
            _camera = GetComponent<Camera>();
            _screenWidth = Mathf.Max(1, _camera.pixelWidth);
            _screenHeight = Mathf.Max(1, _camera.pixelHeight);
            StartCoroutine(GiveBackAfterFrame());
        }

        /// <summary>The camera is the screen's again between frames, for everything that asks it about the mouse.</summary>
        private System.Collections.IEnumerator GiveBackAfterFrame()
        {
            while (true)
            {
                yield return EndOfFrame;
                Detach();
            }
        }

        /// <summary>
        /// LateUpdate, not OnPreCull: Unity sizes part of a camera's surfaces for its target before
        /// OnPreCull runs, so swapping the target there leaves the colour at one size and the depth at
        /// another ("Dimensions of color surface does not match dimensions of depth surface"), which is
        /// what FSR3's viewport change ran into as well.
        /// </summary>
        private void LateUpdate()
        {
            if (_camera == null)
                return;

            if (Busy)
            {
                Detach();
                Show(false);
                return;
            }

            // Something else owns the target (a docked viewport's lease, another plugin's camera
            // effect, a capture that has not reported itself yet): leave it alone rather than fight
            // over it - and before sizing a double-size target nobody would draw into.
            if (_camera.targetTexture != null && _camera.targetTexture != _target)
            {
                Show(false);
                return;
            }

            // Outside a target texture the camera draws the play area, which is the screen's size only
            // in fullscreen. Remembered while the target is off, and rebuilt if it ever changes.
            if (_camera.targetTexture == null)
            {
                _screenWidth = Mathf.Max(1, _camera.pixelWidth);
                _screenHeight = Mathf.Max(1, _camera.pixelHeight);
            }

            int width = Mathf.Max(1, _screenWidth << 1), height = Mathf.Max(1, _screenHeight << 1);
            if (_target == null || _width != width || _height != height)
            {
                Detach();
                Release();
                _width = width;
                _height = height;
                // ARGB32, exactly as Graphics' upScaleRT: the doubled camera render is an intermediate,
                // not the graded picture, and its own upScaleRT was LDR. An HDR target here keeps the
                // highlights the stack then grades differently, which is why the plugin's render came
                // out brighter than Graphics on the same frame.
                _target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
                {
                    name = "HS2PostProcessing CTAA supersample",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Repeat,
                    hideFlags = HideFlags.HideAndDontSave
                };
                _target.Create();
            }

            _camera.targetTexture = _target;
            Target = _target;
            Show(true);
            // Soft matches Graphics' CINA_SOFT - the camera renders at twice the size and the resolve
            // stays at the picture's - and Ultra its CINA_ULTRA, which resolves larger as well. The
            // component is only ever added for one of the two (see AntiAliasing).
            Ctaa.BufferScale = Ctaa.Instance.LookMode == CtaaMode.Ultra ? 1 : 2;
            if (_loggedTarget == false)
            {
                _loggedTarget = true;
                Plugin.Logger.LogDebug("CTAA supersampling: camera renders " + _width + "x" + _height
                    + " for a play area of " + _screenWidth + "x" + _screenHeight + ", resolve " + (_width / Ctaa.BufferScale) + "x" + (_height / Ctaa.BufferScale) + ".");
            }
            // The picture the user gets is the play area; the stack is rendering at twice it.
            Ctaa.Supersampling = true;
            Ctaa.OutputWidth = _screenWidth;
        }

        /// <summary>
        /// The camera that puts the target on screen. It draws nothing of the scene; it exists because a
        /// camera is the one thing Unity renders to the screen in order with the others, after the main
        /// camera and before whatever draws on top of it.
        /// </summary>
        private void Show(bool on)
        {
            if (on && _presenter == null)
            {
                var go = new GameObject("HS2PostProcessing CTAA presenter");
                _presenter = go.AddComponent<Camera>();
                _presenter.cullingMask = 0;
                _presenter.clearFlags = CameraClearFlags.Depth;
                _presenter.renderingPath = RenderingPath.Forward;
                _presenter.allowHDR = false;
                _presenter.allowMSAA = false;
                _presenter.useOcclusionCulling = false;
                _presenter.depthTextureMode = DepthTextureMode.None;
                go.AddComponent<CtaaPresenter>();
            }
            if (_presenter == null)
                return;
            if (on)
            {
                _presenter.depth = _camera.depth + 1f;
                _presenter.rect = _camera.rect;
            }
            if (_presenter.enabled != on)
                _presenter.enabled = on;
        }

        private void OnDisable()
        {
            // Said out loud because a component left on the camera is a doubled render with nobody
            // asking for it.
            Plugin.Logger.LogDebug("CTAA supersampling: off (was rendering "
                + (_target != null ? _target.width + "x" + _target.height : "nothing") + ").");
            Detach();
            if (_presenter != null)
                Destroy(_presenter.gameObject);
            _presenter = null;
            _loggedTarget = false;
            Ctaa.Supersampling = false;
            Ctaa.BufferScale = 1;
            Release();
            _camera = null;
        }

        private void Detach()
        {
            if (_camera != null && _target != null && _camera.targetTexture == _target)
                _camera.targetTexture = null;
            Target = null;
        }

        private void Release()
        {
            if (_target != null)
            {
                _target.Release();
                Object.DestroyImmediate(_target);
                _target = null;
            }
            _width = _height = 0;
        }
    }

    /// <summary>On the presenter camera: the finished, doubled picture, scaled down to the screen.</summary>
    internal sealed class CtaaPresenter : MonoBehaviour
    {
        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            RenderTexture target = CtaaSupersampling.Target;
            if (target != null)
                CtaaSupersampling.Present(target, destination);
            else
                Graphics.Blit(source, destination);
        }
    }
}
