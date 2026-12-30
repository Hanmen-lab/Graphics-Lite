using UnityEngine;
using UnityEngine.Rendering;

namespace HS2PostProcessing.Core
{
    /// <summary>
    /// Graphics' replacement for Unity's deferred reflections pass ("Hidden/GTRO-DeferredReflections",
    /// from its defref bundle), installed for good as Graphics did. With its switches off it shades
    /// probe reflections as Unity's own; GTAO turns on GTRO_ENABLED so reflections fade in its
    /// occlusion, and SEGI turns on DoReflections to add its traced reflections.
    /// </summary>
    internal static class DeferredReflections
    {
        public static readonly int GtroEnabled = Shader.PropertyToID("GTRO_ENABLED");
        public static readonly int DoReflections = Shader.PropertyToID("DoReflections");
        private static readonly int StochasticSSREnabled = Shader.PropertyToID("StochasticSSREnabled");

        public static void Install()
        {
            Shader shader = Bundles.Load<Shader>("defref.unity3d", "Assets/GTAO/Shaders/GTRO-DeferredReflections.shader");
            if (shader == null || shader.isSupported == false)
                return;
            Shader.SetGlobalInt(GtroEnabled, 0);
            Shader.SetGlobalInt(DoReflections, 0);
            Shader.SetGlobalInt(StochasticSSREnabled, 0);
            GraphicsSettings.SetShaderMode(BuiltinShaderType.DeferredReflections, BuiltinShaderMode.UseCustom);
            GraphicsSettings.SetCustomShader(BuiltinShaderType.DeferredReflections, shader);
        }
    }
}
