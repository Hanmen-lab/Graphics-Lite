using System;
using FidelityFX.FSR3;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HS2PostProcessing.Rendering
{
    /// <summary>
    /// FSR3 upscaling inside the PPv2 pipeline, as Nico de Poel integrates it in his FSR3Unity fork of
    /// com.unity.postprocessing 3.4.0 (MIT): the camera renders a smaller viewport, everything before
    /// upscaling runs at that render size, FSR3 reconstructs the display size, and everything after
    /// runs at full resolution. Adapted to Unity 2018.4 and to FSR3 only (no FSR2).
    ///
    /// Selected with <see cref="PostProcessLayer.Antialiasing.AdvancedUpscaling"/>; the hooks into the
    /// layer and the context are in tools/patches/fsr3.diff.
    /// </summary>
    [Serializable]
    public class Upscaling
    {
        public Func<PostProcessRenderContext, IUpscalerCallbacks> callbacksFactory { get; set; } = context => new UpscalerCallbacksBase();

        [Tooltip("Standard scaling ratio presets. Graphics defaulted to NativeAA (full native resolution), which is why its FSR3 looked sharp.")]
        public Fsr3Upscaler.QualityMode qualityMode = Fsr3Upscaler.QualityMode.NativeAA;

        [Tooltip("Apply sharpening to the image after upscaling.")]
        public bool performSharpenPass = true;
        [Range(0, 1)] public float sharpness = 0.8f;

        [Tooltip("Adjust the influence of motion vectors on temporal accumulation.")]
        [Range(0, 1)] public float velocityFactor = 1.0f;

        public ExposureSource exposureSource = ExposureSource.Auto;
        public float preExposure = 1.0f;
        public Texture exposure = null;

        public enum ExposureSource { Default, Auto, Unity, Manual }

        public Texture reactiveMask = null;
        public Texture transparencyAndCompositionMask = null;

        [Tooltip("Generate a reactive mask from the difference between the opaque-only and the final image, so transparent effects do not ghost.")]
        public bool autoGenerateReactiveMask = true;
        public GenerateReactiveParameters generateReactiveParameters = new GenerateReactiveParameters();

        [Serializable]
        public class GenerateReactiveParameters
        {
            [Range(0, 2)] public float scale = 0.5f;
            [Range(0, 1)] public float cutoffThreshold = 0.2f;
            [Range(0, 1)] public float binaryValue = 0.9f;
            public Fsr3Upscaler.GenerateReactiveFlags flags = Fsr3Upscaler.GenerateReactiveFlags.ApplyTonemap | Fsr3Upscaler.GenerateReactiveFlags.ApplyThreshold | Fsr3Upscaler.GenerateReactiveFlags.UseComponentsMax;
        }

        [Tooltip("(Experimental) Automatically generate and use the reactive and the transparency & composition masks internally.")]
        public bool autoGenerateTransparencyAndComposition = false;
        public GenerateTcrParameters generateTransparencyAndCompositionParameters = new GenerateTcrParameters();

        [Serializable]
        public class GenerateTcrParameters
        {
            [Range(0, 1)] public float autoTcThreshold = 0.05f;
            [Range(0, 2)] public float autoTcScale = 1.0f;
            [Range(0, 10)] public float autoReactiveScale = 5.0f;
            [Range(0, 1)] public float autoReactiveMax = 0.9f;
        }

        public Vector2 Jitter { get; private set; }
        public Vector2 JitterOffset { get; private set; }
        public Vector2Int MaxRenderSize => _maxRenderSize;
        public Vector2Int UpscaleSize => _upscaleSize;
        public bool Reset => _resetHistory;
        public RenderTargetIdentifier ColorOpaqueOnly { get; set; }

        private bool _initialized;
        private Upscaler _upscaler;
        private Vector2Int _maxRenderSize;
        private Vector2Int _upscaleSize;
        private bool _resetHistory;
        private IUpscalerCallbacks _callbacks;
        private Fsr3Upscaler.QualityMode _prevQualityMode;
        private ExposureSource _prevExposureSource;
        private Vector2Int _prevUpscaleSize;
        private bool _prevHDR;
        private Rect _originalRect;
        private bool _viewportShrunk;

        public bool IsSupported()
        {
            return SystemInfo.supportsComputeShaders && SystemInfo.supportsMotionVectors;
        }

        public DepthTextureMode GetCameraFlags()
        {
            return DepthTextureMode.Depth | DepthTextureMode.MotionVectors;
        }

        public void Release()
        {
            DestroyUpscaler();
        }

        /// <summary>
        /// Drops the upscaler so the next frame builds a fresh one. Called once when a scene's look is
        /// read, because the context carries temporal accumulation and the auto exposure with it: without
        /// this, a scene loaded for the first time starts from nothing while the same scene loaded again
        /// reuses the context the previous load left behind, and the same look comes out as two different
        /// pictures - measured on the owner's scene, the whole frame 13% brighter and the hair 67% brighter
        /// on the first load, with every value the look holds identical.
        /// </summary>
        public void ResetContext()
        {
            DestroyUpscaler();
            Plugin.Logger.LogDebug("FSR3: context reset for the scene's look, so both loads converge from the same state.");
        }

        public void ResetHistory()
        {
            _resetHistory = true;
        }

        public void ConfigureJitteredProjectionMatrix(PostProcessRenderContext context)
        {
            ApplyJitter(context.camera);
        }

        /// <summary>
        /// Shrinks the camera's viewport to the render size. Idempotent within a frame: the layer
        /// calls it from LateUpdate, before Unity starts rendering the camera, and again from
        /// OnPreCull; only the first call of a frame records the original viewport.
        /// </summary>
        public void ConfigureCameraViewport(PostProcessRenderContext context)
        {
            if (_viewportShrunk)
                return;
            _viewportShrunk = true;

            var camera = context.camera;
            _originalRect = camera.rect;

            // Determine the desired rendering and display resolutions
            _upscaleSize = new Vector2Int(camera.pixelWidth, camera.pixelHeight);
            Fsr3Upscaler.GetRenderResolutionFromQualityMode(out int maxRenderWidth, out int maxRenderHeight, _upscaleSize.x, _upscaleSize.y, qualityMode);
            _maxRenderSize = new Vector2Int(maxRenderWidth, maxRenderHeight);

            // Render to a smaller portion of the screen by manipulating the camera's viewport rect
            camera.aspect = (float)_upscaleSize.x / _upscaleSize.y;
            camera.rect = new Rect(0, 0, _originalRect.width * _maxRenderSize.x / _upscaleSize.x, _originalRect.height * _maxRenderSize.y / _upscaleSize.y);
        }

        public void ResetCameraViewport(PostProcessRenderContext context)
        {
            if (!_viewportShrunk)
                return;
            _viewportShrunk = false;
            context.camera.rect = _originalRect;
            // The viewport rect drove the aspect while it was shrunk; give the camera its own back.
            context.camera.ResetAspect();
        }

        public void Render(PostProcessRenderContext context)
        {
            // Recreate the context whenever anything it was built for changes. It needs the
            // post-processing context, so the first one is made here rather than up front.
            bool hdr = context.camera.allowHDR;
            if (!_initialized || _upscaler == null || _upscaleSize != _prevUpscaleSize
                || qualityMode != _prevQualityMode || exposureSource != _prevExposureSource || hdr != _prevHDR)
            {
                DestroyUpscaler();
                CreateUpscaler(context);
            }

            _upscaler?.Render(context, this);
            _resetHistory = false;
        }

        private void CreateUpscaler(PostProcessRenderContext context)
        {
            if (_upscaler == null && FSR3Upscaler.IsSupported)
                _upscaler = new FSR3Upscaler();
            if (_upscaler == null)
                return;

            _prevQualityMode = qualityMode;
            _prevExposureSource = exposureSource;
            _prevUpscaleSize = _upscaleSize;
            _prevHDR = context.camera.allowHDR;

            _callbacks = callbacksFactory(context);
            _upscaler.CreateContext(context, this);
            // Said through this plugin's logger, not Debug.Log: the renderer's own setup line is a Unity
            // log, and when that is not being forwarded there is nothing at all to say whether FSR3 ran.
            Plugin.Logger.LogDebug("FSR3: upscaler built for render " + _maxRenderSize.x + "x" + _maxRenderSize.y
                + ", display " + _upscaleSize.x + "x" + _upscaleSize.y + ", " + qualityMode + ".");

            // Apply a mipmap bias so that textures retain their sharpness
            float biasOffset = Fsr3Upscaler.GetMipmapBiasOffset(_maxRenderSize.x, _upscaleSize.x);
            if (_callbacks != null && !float.IsNaN(biasOffset) && !float.IsInfinity(biasOffset))
                _callbacks.ApplyMipmapBias(biasOffset);

            _initialized = true;
        }

        private void DestroyUpscaler()
        {
            _initialized = false;
            _upscaler?.DestroyContext();

            if (_callbacks != null)
            {
                _callbacks.UndoMipmapBias();
                _callbacks = null;
            }
        }

        private void ApplyJitter(Camera camera)
        {
            var scaledRenderSize = GetScaledRenderSize(camera);

            // Perform custom jittering of the camera's projection matrix according to FSR's recipe
            int jitterPhaseCount = Fsr3Upscaler.GetJitterPhaseCount(scaledRenderSize.x, _upscaleSize.x);
            Fsr3Upscaler.GetJitterOffset(out float jitterX, out float jitterY, Time.frameCount, jitterPhaseCount);

            JitterOffset = new Vector2(jitterX, jitterY);

            jitterX = 2.0f * jitterX / scaledRenderSize.x;
            jitterY = 2.0f * jitterY / scaledRenderSize.y;

            var jitterTranslationMatrix = Matrix4x4.Translate(new Vector3(jitterX, jitterY, 0));
            camera.nonJitteredProjectionMatrix = camera.projectionMatrix;
            camera.projectionMatrix = jitterTranslationMatrix * camera.nonJitteredProjectionMatrix;
            camera.useJitteredProjectionMatrixForTransparentRendering = true;

            Jitter = new Vector2(jitterX, jitterY);
        }

        /// <summary>
        /// Off while the effects after the upscaler run, so they render at the full display size
        /// (PostProcessLayer switches it). From the fork's RuntimeUtilities, which 3.0.3 lacks.
        /// </summary>
        internal static bool AllowDynamicResolution = true;

        internal static bool IsDynamicResolutionEnabled(Camera camera)
        {
            return AllowDynamicResolution && (camera.allowDynamicResolution || (camera.targetTexture != null && camera.targetTexture.useDynamicScale));
        }

        internal Vector2Int GetScaledRenderSize(Camera camera)
        {
            if (!IsDynamicResolutionEnabled(camera))
                return _maxRenderSize;

            return new Vector2Int(Mathf.CeilToInt(_maxRenderSize.x * ScalableBufferManager.widthScaleFactor), Mathf.CeilToInt(_maxRenderSize.y * ScalableBufferManager.heightScaleFactor));
        }

        /// <summary>
        /// The camera's depth texture, which PPv2 requests through <see cref="GetCameraFlags"/>. Unity
        /// 2018.4 cannot bind the depth half of the camera target (no RenderTextureSubElement), and
        /// binding the camera target itself would hand FSR3 the colour as depth.
        /// </summary>
        internal static BuiltinRenderTextureType GetDepthTexture()
        {
            return BuiltinRenderTextureType.Depth;
        }
    }

    /// <summary>
    /// Callbacks the upscaler needs from the game. The default applies a mipmap bias to every 2D
    /// texture so they keep their sharpness at the lower render resolution.
    /// </summary>
    public interface IUpscalerCallbacks
    {
        void ApplyMipmapBias(float biasOffset);
        void UndoMipmapBias();
    }

    public class UpscalerCallbacksBase : IUpscalerCallbacks
    {
        protected float CurrentBiasOffset = 0;

        public virtual void ApplyMipmapBias(float biasOffset)
        {
            if (float.IsNaN(biasOffset) || float.IsInfinity(biasOffset))
                return;

            CurrentBiasOffset += biasOffset;
            if (Mathf.Approximately(CurrentBiasOffset, 0f))
                CurrentBiasOffset = 0f;

            foreach (var texture in Resources.FindObjectsOfTypeAll<Texture2D>())
            {
                if (texture.mipmapCount <= 1)
                    continue;
                texture.mipMapBias += biasOffset;
            }
        }

        public virtual void UndoMipmapBias()
        {
            if (CurrentBiasOffset == 0f)
                return;
            ApplyMipmapBias(-CurrentBiasOffset);
        }
    }
}
