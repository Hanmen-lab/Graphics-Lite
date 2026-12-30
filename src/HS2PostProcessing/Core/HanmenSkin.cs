using UnityEngine;
using UnityEngine.Rendering;

namespace HS2PostProcessing.Core
{
    /// <summary>
    /// What Hanmen's skin shaders expect of the renderer when screen-space SSS is not running.
    ///
    /// Graphics set all of this up at startup and kept it, with SSS and HSSSS both off, which is
    /// why skin was lit there and black here:
    ///  - the deferred lighting pass. The skin shaders pack their subsurface data into the G-buffer
    ///    in a layout Unity's built-in Internal-DeferredShading does not read (DeferredShaderManager
    ///    installed Hanmen_DeferredShading unless NGSS or HSSSS asked for a variant of their own);
    ///  - the SCENE_VIEW keyword. Without it the skin reads the blurred lighting textures that only
    ///    the SSS pass renders; Graphics' SSS component turned it off just for its own render
    ///    (OnPreRender to OnPostRender) and on again the rest of the time;
    ///  - the skin globals. SSSManager wrote SkinSettings' defaults whatever the SSS switch said;
    ///    left unset they read as 0, with no subsurface colour and no transmission.
    /// HSSSS needs its own variant of the deferred pass (its skin lighting is done there);
    /// <see cref="Hssss"/> picks it, as Graphics' DeferredShaderManager did.
    /// </summary>
    internal static class HanmenSkin
    {
        private const string SceneView = "SCENE_VIEW";
        private static bool _hssss;

        /// <summary>Whether the deferred pass is HSSSS' (set while its component runs).</summary>
        public static bool Hssss
        {
            get { return _hssss; }
            set
            {
                if (_hssss == value)
                    return;
                _hssss = value;
                InstallPass();
            }
        }

        public static void Install()
        {
            InstallPass();

            Shader.EnableKeyword(SceneView);

            // SkinSettings' defaults, as Graphics loaded them with SSS off.
            Shader.SetGlobalInt("SSSGlobals", 0);
            Shader.SetGlobalFloat("SubsurfaceAlbedoOpacity", 0.35f);
            Shader.SetGlobalFloat("SubsurfaceAlbedoSaturation", 1f);
            Shader.SetGlobalFloat("SSSIntensity", 1.3f);
            Shader.SetGlobalFloat("TransAmbient", 0.2f);
            Shader.SetGlobalFloat("TransDirect", 1f);
            Shader.SetGlobalFloat("ScatteringScale", 0.5f);
        }

        private static void InstallPass()
        {
            Shader shader;
            if (_hssss)
                shader = Bundles.Load<Shader>("hssss-deferred.unity3d", "Assets/HSSSS/Shaders/Hidden/InternalDeferredShading.shader", false)
                    ?? Bundles.Load<Shader>("hssss-deferredstandard.unity3d", "Assets/HSSSS/Shaders/Hidden/InternalDeferredShadingStandard.shader");
            else
                shader = Bundles.Load<Shader>("hanmendeferred.unity3d", "Assets/Psychose Interactive/NGSS/Shaders/Hanmen_DeferredShading.shader");
            if (shader != null && shader.isSupported)
            {
                GraphicsSettings.SetShaderMode(BuiltinShaderType.DeferredShading, BuiltinShaderMode.UseCustom);
                GraphicsSettings.SetCustomShader(BuiltinShaderType.DeferredShading, shader);
            }
            else
                Plugin.Logger.LogWarning((_hssss ? "HSSSS" : "Hanmen") + " deferred shading is missing or unsupported; skin with Hanmen shaders may render dark.");
        }
    }
}
