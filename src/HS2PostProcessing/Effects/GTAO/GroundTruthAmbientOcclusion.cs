using UnityEngine;
using UnityEngine.Rendering;
using HS2PostProcessing.Core;

// Ground Truth Ambient Occlusion, as Graphics shipped it (Shared/Standard Image Effects/GTAO); ported.
// It does not darken the picture itself: its occlusion reaches the image through Graphics'
// deferred reflections shader (GTRO, see DeferredReflections), which reads _CurrRT while
// GTRO_ENABLED is set, so reflections and ambient light fade in creases.
namespace HS2PostProcessing.Effects.GTAO
{
    [ExecuteInEditMode]
    [ImageEffectAllowedInSceneView]
    [RequireComponent(typeof(Camera))]

    internal class GroundTruthAmbientOcclusion : MonoBehaviour
    {

        //////Enum Property//////
        public enum OutPass
        {
            OFF = -1,
            AO = 4,
            RO = 5,
            BentNormal = 6
        };

        //////C# To Shader Property
        [Header("Render Property")]

        [SerializeField]
        [Range(1, 4)]
        public int DirSampler = 2;

        [SerializeField]
        [Range(1, 8)]
        public int SliceSampler = 2;

        [SerializeField]
        [Range(1, 5)]
        public float Radius = 2.5f;

        [SerializeField]
        [Range(0, 1)]
        public float Intensity = 1;

        [SerializeField]
        [Range(1, 8)]
        public float Power = 2.5f;

        [SerializeField]
        public bool MultiBounce = true;

        [Header("Filtter Property")]

        [Range(0, 1)]
        [SerializeField]
        public float Sharpeness = 0.25f;

        [Range(1, 5)]
        [SerializeField]
        public float TemporalScale = 1;

        [Range(0, 1)]
        [SerializeField]
        public float TemporalResponse = 1;

        [Header("DeBug")]
        [SerializeField]
        public OutPass Debug = OutPass.OFF;

        ///////Cached Property//////
        private int cachedDirSampler;
        private int cachedSliceSampler;
        private float cachedRadius;
        private float cachedIntensity;
        private float cachedPower;
        private bool cachedMultiBounce;
        private float cachedSharpeness;
        private float cachedTemporalScale;
        private float cachedTemporalResponse;
        private OutPass cachedDebug;
        private Vector2 cachedRenderResolution;

        //////BaseProperty
        private Camera RenderCamera;
        private Material GTAOMaterial;
        private CommandBuffer GTAOBufferCompute = null;
        private CommandBuffer GTAOBufferDebug = null;

        //////Transform property 
        private Matrix4x4 projectionMatrix;
        private Matrix4x4 LastFrameViewProjectionMatrix;
        private Matrix4x4 View_ProjectionMatrix;
        private Matrix4x4 worldToCameraMatrix;

        ////// private
        private Vector2 CameraSize;
        private Vector2 RenderResolution;
        private Vector4 oneOverSize_Size;

        private RenderTexture Prev_RT;
        //private RenderTexture Curr_RT;
        private RenderTexture[] AO_BentNormal_RT = new RenderTexture[2];
        private RenderTargetIdentifier[] AO_BentNormal_ID = new RenderTargetIdentifier[2];

        private uint m_sampleStep = 0;
        private static readonly float[] m_temporalRotations = { 60, 300, 180, 240, 120, 0 };
        private static readonly float[] m_spatialOffsets = { 0, 0.5f, 0.25f, 0.75f };

        // Dirty
        private bool propertiesDirty = true;
        private bool needsBufferRebuild = true;

        private static class ShaderIDs
        {
            //////Shader Property
            public static readonly int ProjectionMatrix = Shader.PropertyToID("_ProjectionMatrix");
            public static readonly int LastFrameViewProjectionMatrix = Shader.PropertyToID("_LastFrameViewProjectionMatrix");
            public static readonly int View_ProjectionMatrix = Shader.PropertyToID("_View_ProjectionMatrix");
            public static readonly int Inverse_View_ProjectionMatrix = Shader.PropertyToID("_Inverse_View_ProjectionMatrix");
            public static readonly int WorldToCameraMatrix = Shader.PropertyToID("_WorldToCameraMatrix");
            public static readonly int CameraToWorldMatrix = Shader.PropertyToID("_CameraToWorldMatrix");
            public static readonly int AO_DirSampler = Shader.PropertyToID("_AO_DirSampler");
            public static readonly int AO_SliceSampler = Shader.PropertyToID("_AO_SliceSampler");
            public static readonly int AO_Power = Shader.PropertyToID("_AO_Power");
            public static readonly int AO_Intensity = Shader.PropertyToID("_AO_Intensity");
            public static readonly int AO_Radius = Shader.PropertyToID("_AO_Radius");
            public static readonly int AO_Sharpeness = Shader.PropertyToID("_AO_Sharpeness");
            public static readonly int AO_TemporalScale = Shader.PropertyToID("_AO_TemporalScale");
            public static readonly int AO_TemporalResponse = Shader.PropertyToID("_AO_TemporalResponse");
            public static readonly int AO_MultiBounce = Shader.PropertyToID("_AO_MultiBounce");

            ///Private
            public static readonly int AO_HalfProjScale = Shader.PropertyToID("_AO_HalfProjScale");
            public static readonly int AO_TemporalOffsets = Shader.PropertyToID("_AO_TemporalOffsets");
            public static readonly int AO_TemporalDirections = Shader.PropertyToID("_AO_TemporalDirections");
            public static readonly int AO_UVToView = Shader.PropertyToID("_AO_UVToView");
            public static readonly int AO_RT_TexelSize = Shader.PropertyToID("_AO_RT_TexelSize");
            public static readonly int BentNormal_Texture = Shader.PropertyToID("_BentNormal_Texture");
            public static readonly int GTAO_Texture = Shader.PropertyToID("_GTAO_Texture");
            public static readonly int GTAO_Spatial_Texture = Shader.PropertyToID("_GTAO_Spatial_Texture");
            public static readonly int PrevRT = Shader.PropertyToID("_PrevRT");
            public static readonly int CurrRT = Shader.PropertyToID("_CurrRT");
            public static readonly int Combien_AO_RT = Shader.PropertyToID("_Combien_AO_RT");
        }

        private Shader gtaoShader;

        /* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* *//* */
        void Awake()
        {
            RenderCamera = gameObject.GetComponent<Camera>();
            gtaoShader = Bundles.Load<Shader>("gtao.unity3d", "Assets/GTAO/Shaders/GTAO.shader");
            // Added to what the camera already makes (Graphics assigned them, dropping PPv2's).
            RenderCamera.depthTextureMode |= DepthTextureMode.Depth | DepthTextureMode.DepthNormals | DepthTextureMode.MotionVectors;
            GTAOMaterial = new Material(gtaoShader);
        }

        void OnEnable()
        {
            GTAOBufferCompute = new CommandBuffer();
            GTAOBufferCompute.name = "Compute GTAO";

            GTAOBufferDebug = new CommandBuffer();
            GTAOBufferDebug.name = "Debug GTAO";

            RenderCamera.AddCommandBuffer(CameraEvent.BeforeReflections, GTAOBufferCompute);
            RenderCamera.AddCommandBuffer(CameraEvent.AfterImageEffects, GTAOBufferDebug);

            Shader.SetGlobalInt("GTRO_ENABLED", 1);

            propertiesDirty = true;
            needsBufferRebuild = true;
            cachedRenderResolution = Vector2.zero;
        }

        void OnPreRender()
        {
            RenderCamera.depthTextureMode |= DepthTextureMode.Depth | DepthTextureMode.DepthNormals | DepthTextureMode.MotionVectors;
            RenderResolution = new Vector2(RenderCamera.pixelWidth, RenderCamera.pixelHeight);
            var targetRT = RenderCamera.targetTexture;
            if (targetRT != null)
            {
                RenderResolution = new Vector2(targetRT.width, targetRT.height);
            }
            UpdateVariable_SSAO();
            RenderSSAO();
        }

        void OnDisable()
        {
            Shader.SetGlobalInt("GTRO_ENABLED", 0);

            if (GTAOBufferCompute != null)
                RenderCamera.RemoveCommandBuffer(CameraEvent.BeforeReflections, GTAOBufferCompute);
            if (GTAOBufferDebug != null)
                RenderCamera.RemoveCommandBuffer(CameraEvent.AfterImageEffects, GTAOBufferDebug);

            Cleanup();
        }

        private void OnDestroy()
        {
            Cleanup();
        }

        private void Cleanup()
        {
            if (GTAOBufferCompute != null)
            {
                GTAOBufferCompute.Release();
                GTAOBufferCompute = null;
            }

            if (GTAOBufferDebug != null)
            {
                GTAOBufferDebug.Release();
                GTAOBufferDebug = null;
            }

            if (AO_BentNormal_RT[0] != null)
            {
                AO_BentNormal_RT[0].Release();
                AO_BentNormal_RT[0] = null;
            }

            if (AO_BentNormal_RT[1] != null)
            {
                AO_BentNormal_RT[1].Release();
                AO_BentNormal_RT[1] = null;
            }

            if (Prev_RT != null)
            {
                Prev_RT.Release();
                Prev_RT = null;
            }
        }

        private void UpdateVariable_SSAO()
        {
            bool parametersChanged = propertiesDirty;

            // Проверка изменения разрешения
            Vector2 currentResolution = RenderResolution;
            bool resolutionChanged = cachedRenderResolution != currentResolution;

            if (resolutionChanged)
            {
                cachedRenderResolution = currentResolution;
                RenderResolution = currentResolution;
                parametersChanged = true;
                needsBufferRebuild = true; // ← Буферы нужно пересобрать
            }

            // Матрицы обновляются каждый кадр (НО не требуют пересборки буферов!)
            worldToCameraMatrix = RenderCamera.worldToCameraMatrix;
            GTAOMaterial.SetMatrix(ShaderIDs.WorldToCameraMatrix, worldToCameraMatrix);
            GTAOMaterial.SetMatrix(ShaderIDs.CameraToWorldMatrix, worldToCameraMatrix.inverse);
            projectionMatrix = GL.GetGPUProjectionMatrix(RenderCamera.projectionMatrix, false);
            GTAOMaterial.SetMatrix(ShaderIDs.ProjectionMatrix, projectionMatrix);
            View_ProjectionMatrix = projectionMatrix * worldToCameraMatrix;
            GTAOMaterial.SetMatrix(ShaderIDs.View_ProjectionMatrix, View_ProjectionMatrix);
            GTAOMaterial.SetMatrix(ShaderIDs.Inverse_View_ProjectionMatrix, View_ProjectionMatrix.inverse);
            GTAOMaterial.SetMatrix(ShaderIDs.LastFrameViewProjectionMatrix, LastFrameViewProjectionMatrix);

            if (cachedDirSampler != DirSampler || parametersChanged)
            {
                cachedDirSampler = DirSampler;
                GTAOMaterial.SetFloat(ShaderIDs.AO_DirSampler, DirSampler);
            }

            if (cachedSliceSampler != SliceSampler || parametersChanged)
            {
                cachedSliceSampler = SliceSampler;
                GTAOMaterial.SetFloat(ShaderIDs.AO_SliceSampler, SliceSampler);
            }

            if (Mathf.Abs(cachedIntensity - Intensity) > 0.001f || parametersChanged)
            {
                cachedIntensity = Intensity;
                GTAOMaterial.SetFloat(ShaderIDs.AO_Intensity, Intensity);
            }

            if (Mathf.Abs(cachedRadius - Radius) > 0.001f || parametersChanged)
            {
                cachedRadius = Radius;
                GTAOMaterial.SetFloat(ShaderIDs.AO_Radius, Radius);
            }

            if (Mathf.Abs(cachedPower - Power) > 0.001f || parametersChanged)
            {
                cachedPower = Power;
                GTAOMaterial.SetFloat(ShaderIDs.AO_Power, Power);
            }

            if (Mathf.Abs(cachedSharpeness - Sharpeness) > 0.001f || parametersChanged)
            {
                cachedSharpeness = Sharpeness;
                GTAOMaterial.SetFloat(ShaderIDs.AO_Sharpeness, Sharpeness);
            }

            if (Mathf.Abs(cachedTemporalScale - TemporalScale) > 0.001f || parametersChanged)
            {
                cachedTemporalScale = TemporalScale;
                GTAOMaterial.SetFloat(ShaderIDs.AO_TemporalScale, TemporalScale);
            }

            if (Mathf.Abs(cachedTemporalResponse - TemporalResponse) > 0.001f || parametersChanged)
            {
                cachedTemporalResponse = TemporalResponse;
                GTAOMaterial.SetFloat(ShaderIDs.AO_TemporalResponse, TemporalResponse);
            }

            if (cachedMultiBounce != MultiBounce || parametersChanged)
            {
                cachedMultiBounce = MultiBounce;
                GTAOMaterial.SetInt(ShaderIDs.AO_MultiBounce, MultiBounce ? 1 : 0);
            }

            // Проверка изменения Debug режима
            if (cachedDebug != Debug)
            {
                cachedDebug = Debug;
                needsBufferRebuild = true; // ← Буферы зависят от Debug режима
            }

            // FOV и проекционные параметры
            float fovRad = RenderCamera.fieldOfView * Mathf.Deg2Rad;
            float invHalfTanFov = 1 / Mathf.Tan(fovRad * 0.5f);
            Vector2 focalLen = new Vector2(invHalfTanFov * ((float)RenderResolution.y / (float)RenderResolution.x), invHalfTanFov);
            Vector2 invFocalLen = new Vector2(1 / focalLen.x, 1 / focalLen.y);
            GTAOMaterial.SetVector(ShaderIDs.AO_UVToView, new Vector4(2 * invFocalLen.x, 2 * invFocalLen.y, -1 * invFocalLen.x, -1 * invFocalLen.y));

            float projScale = (float)RenderResolution.y / (Mathf.Tan(fovRad * 0.5f) * 2) * 0.5f;
            GTAOMaterial.SetFloat(ShaderIDs.AO_HalfProjScale, projScale);

            oneOverSize_Size = new Vector4(1 / (float)RenderResolution.x, 1 / (float)RenderResolution.y, (float)RenderResolution.x, (float)RenderResolution.y);
            GTAOMaterial.SetVector(ShaderIDs.AO_RT_TexelSize, oneOverSize_Size);

            // Temporal параметры обновляются каждый кадр
            float temporalRotation = m_temporalRotations[m_sampleStep % 6];
            float temporalOffset = m_spatialOffsets[(m_sampleStep / 6) % 4];
            GTAOMaterial.SetFloat(ShaderIDs.AO_TemporalDirections, temporalRotation / 360);
            GTAOMaterial.SetFloat(ShaderIDs.AO_TemporalOffsets, temporalOffset);
            m_sampleStep++;

            // Пересоздание RT только при изменении разрешения
            if (resolutionChanged)
            {
                if (AO_BentNormal_RT[0] != null)
                {
                    AO_BentNormal_RT[0].Release();
                    DestroyImmediate(AO_BentNormal_RT[0]);
                }
                if (AO_BentNormal_RT[1] != null)
                {
                    AO_BentNormal_RT[1].Release();
                    DestroyImmediate(AO_BentNormal_RT[1]);
                }
                AO_BentNormal_RT[0] = new RenderTexture((int)RenderResolution.x, (int)RenderResolution.y, 0, RenderTextureFormat.RGHalf);
                AO_BentNormal_RT[1] = new RenderTexture((int)RenderResolution.x, (int)RenderResolution.y, 0, RenderTextureFormat.ARGBHalf);
                AO_BentNormal_ID[0] = AO_BentNormal_RT[0].colorBuffer;
                AO_BentNormal_ID[1] = AO_BentNormal_RT[1].colorBuffer;

                if (Prev_RT != null)
                {
                    Prev_RT.Release();
                    DestroyImmediate(Prev_RT);
                }
                Prev_RT = new RenderTexture((int)RenderResolution.x, (int)RenderResolution.y, 0, RenderTextureFormat.RGHalf);
                Prev_RT.filterMode = FilterMode.Point;

                CameraSize = currentResolution;
            }

            propertiesDirty = false;
        }

        private void RenderSSAO()
        {
            // Пересоздаём буферы только при необходимости
            if (needsBufferRebuild)
            {
                BuildCommandBuffers();
                needsBufferRebuild = false;
            }

            LastFrameViewProjectionMatrix = View_ProjectionMatrix;
        }

        private void BuildCommandBuffers()
        {
            // Очищаем буферы перед пересборкой
            GTAOBufferCompute.Clear();
            GTAOBufferDebug.Clear();

            // Resolve GTAO 
            GTAOBufferCompute.SetGlobalTexture(ShaderIDs.GTAO_Texture, AO_BentNormal_RT[0]);
            GTAOBufferCompute.SetGlobalTexture(ShaderIDs.BentNormal_Texture, AO_BentNormal_RT[1]);
            GTAOBufferCompute.BlitMRT(AO_BentNormal_ID, BuiltinRenderTextureType.CameraTarget, GTAOMaterial, 0);

            // Spatial filter
            GTAOBufferCompute.GetTemporaryRT(ShaderIDs.GTAO_Spatial_Texture, (int)RenderResolution.x, (int)RenderResolution.y, 0, FilterMode.Point, RenderTextureFormat.RGHalf);
            GTAOBufferCompute.BlitSRT(ShaderIDs.GTAO_Spatial_Texture, GTAOMaterial, 1);
            GTAOBufferCompute.CopyTexture(ShaderIDs.GTAO_Spatial_Texture, AO_BentNormal_RT[0]);
            GTAOBufferCompute.BlitSRT(ShaderIDs.GTAO_Spatial_Texture, GTAOMaterial, 2);

            // Temporal filter
            GTAOBufferCompute.SetGlobalTexture(ShaderIDs.PrevRT, Prev_RT);
            GTAOBufferCompute.GetTemporaryRT(ShaderIDs.CurrRT, (int)RenderResolution.x, (int)RenderResolution.y, 0, FilterMode.Point, RenderTextureFormat.RGHalf);
            GTAOBufferCompute.BlitSRT(ShaderIDs.CurrRT, GTAOMaterial, 3);
            GTAOBufferCompute.CopyTexture(ShaderIDs.CurrRT, Prev_RT);
            // GTRO consumes _CurrRT during DeferredReflections. Keep the global
            // binding alive after releasing the temporary temporal target.
            GTAOBufferCompute.SetGlobalTexture(ShaderIDs.CurrRT, Prev_RT);

            // Normal mode only supplies reflection occlusion to GTRO. Debug
            // modes may still replace the camera output for inspection.
            if (Debug != OutPass.OFF)
            {
                GTAOBufferDebug.GetTemporaryRT(ShaderIDs.Combien_AO_RT, (int)RenderResolution.x, (int)RenderResolution.y, 0, FilterMode.Point, RenderTextureFormat.DefaultHDR);
                GTAOBufferDebug.BlitSRT(ShaderIDs.Combien_AO_RT, BuiltinRenderTextureType.CameraTarget, GTAOMaterial, (int)Debug);
                GTAOBufferDebug.ReleaseTemporaryRT(ShaderIDs.Combien_AO_RT);
            }

            GTAOBufferCompute.ReleaseTemporaryRT(ShaderIDs.GTAO_Spatial_Texture);
            GTAOBufferCompute.ReleaseTemporaryRT(ShaderIDs.CurrRT);
        }

        public void MarkDirty()
        {
            propertiesDirty = true;
            needsBufferRebuild = true;
        }
    }
}
