using System.IO;
using System.Reflection;
using HS2PostProcessing.Rendering;
using UnityEngine;

namespace HS2PostProcessing
{
    /// <summary>
    /// Builds the PostProcessResources the stack renders with.
    ///
    /// The package's PostProcessResources.asset cannot be shipped as-is: it is a ScriptableObject,
    /// so its serialized script reference would bind to the GAME's PostProcessResources class (same
    /// assembly name, same type name) rather than this plugin's. The bundle therefore carries only
    /// the shaders, compute shaders and textures - assets with no script references - and the
    /// object is assembled here from them, field by field, using the map generated from the
    /// package's own .asset (ResourceMap.g.cs).
    /// </summary>
    internal static partial class ResourceLoader
    {
        private const string BundleResource = "HS2PostProcessing.pps303.unity3d";
        // The fixed LUT 3D baker (the display grade in sRGB, see Assets/Grading/Lut3DBaker.compute),
        // shipped as its own bundle so it can be swapped without rebuilding all of pps303.
        private const string LutBakerResource = "HS2PostProcessing.lutbaker303.unity3d";

        private static AssetBundle _bundle;

        public static PostProcessResources Load()
        {
            if (_bundle == null)
            {
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(BundleResource))
                {
                    if (stream == null)
                    {
                        Plugin.Logger.LogError("Embedded resource " + BundleResource + " is missing.");
                        return null;
                    }

                    var bytes = new byte[stream.Length];
                    int read = 0;
                    while (read < bytes.Length)
                    {
                        int n = stream.Read(bytes, read, bytes.Length - read);
                        if (n <= 0) break;
                        read += n;
                    }
                    _bundle = AssetBundle.LoadFromMemory(bytes);
                }

                if (_bundle == null)
                {
                    Plugin.Logger.LogError("Could not load the PPv2 shader bundle.");
                    return null;
                }
            }

            var resources = ScriptableObject.CreateInstance<PostProcessResources>();
            resources.name = "HS2PostProcessing Resources";
            resources.hideFlags = HideFlags.DontUnloadUnusedAsset;

            int missing = Fill(resources);
            resources.computeShaders.fsr3Upscaler = Fsr3Shaders(ref missing);
            ComputeShader baker = Lut3DBaker();
            if (baker != null)
                resources.computeShaders.lut3DBaker = baker;
            if (missing > 0)
                Plugin.Logger.LogWarning(missing + " PPv2 resource(s) were not found in the bundle; the effects using them will not render.");

            // Without these the layer cannot draw at all and would throw every frame, so the game's own
            // stack is left in charge instead.
            PostProcessResources.Shaders s = resources.shaders;
            if (s.uber == null || s.finalPass == null || s.copy == null || s.copyStd == null || s.discardAlpha == null
                || s.uber.isSupported == false || s.finalPass.isSupported == false)
            {
                Plugin.Logger.LogError("The PPv2 bundle lacks its core shaders (uber, final pass, copy); the plugin stays inactive.");
                Object.Destroy(resources);
                return null;
            }

            return resources;
        }

        /// <summary>The FSR3 upscaler's passes, from unity/PPSBundle/Assets/FSR (see tools/patches.js).</summary>
        private static FidelityFX.FSR3.Fsr3UpscalerShaders Fsr3Shaders(ref int missing)
        {
            const string root = "Assets/FSR/ffx_fsr3upscaler_";
            return new FidelityFX.FSR3.Fsr3UpscalerShaders
            {
                prepareInputsPass = Get<ComputeShader>(root + "prepare_inputs_pass.compute", ref missing),
                lumaPyramidPass = Get<ComputeShader>(root + "luma_pyramid_pass.compute", ref missing),
                shadingChangePyramidPass = Get<ComputeShader>(root + "shading_change_pyramid_pass.compute", ref missing),
                shadingChangePass = Get<ComputeShader>(root + "shading_change_pass.compute", ref missing),
                prepareReactivityPass = Get<ComputeShader>(root + "prepare_reactivity_pass.compute", ref missing),
                lumaInstabilityPass = Get<ComputeShader>(root + "luma_instability_pass.compute", ref missing),
                accumulatePass = Get<ComputeShader>(root + "accumulate_pass.compute", ref missing),
                sharpenPass = Get<ComputeShader>(root + "rcas_pass.compute", ref missing),
                autoGenReactivePass = Get<ComputeShader>(root + "autogen_reactive_pass.compute", ref missing),
                tcrAutoGenPass = Get<ComputeShader>(root + "tcr_autogen_pass.compute", ref missing),
                debugViewPass = Get<ComputeShader>(root + "debug_view_pass.compute", ref missing),
            };
        }

        /// <summary>
        /// The fixed LUT 3D baker from the optional lutbaker303 bundle, or null to keep pps303's own.
        /// Loaded by name, not by path: the bundle was built from a different project, so its asset
        /// paths are not pps303's.
        /// </summary>
        private static ComputeShader Lut3DBaker()
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(LutBakerResource))
            {
                if (stream == null)
                    return null;

                var bytes = new byte[stream.Length];
                int read = 0;
                while (read < bytes.Length)
                {
                    int n = stream.Read(bytes, read, bytes.Length - read);
                    if (n <= 0) break;
                    read += n;
                }

                AssetBundle bundle = AssetBundle.LoadFromMemory(bytes);
                if (bundle == null)
                {
                    Plugin.Logger.LogWarning("Could not load the " + LutBakerResource + " bundle; the pps303 LUT baker stays in use.");
                    return null;
                }

                foreach (ComputeShader candidate in bundle.LoadAllAssets<ComputeShader>())
                {
                    if (candidate != null && candidate.name == "Lut3DBaker")
                        return candidate;
                }
                Plugin.Logger.LogWarning("The lutbaker303 bundle holds no Lut3DBaker compute shader; the pps303 one stays in use.");
                return null;
            }
        }

        private static T Get<T>(string path, ref int missing) where T : Object
        {
            T asset = _bundle.LoadAsset<T>(path);
            if (asset == null)
            {
                missing++;
                Plugin.Logger.LogWarning("Missing PPv2 resource: " + path);
            }
            return asset;
        }

        /// <summary>
        /// An asset from the plugin's own pps303 bundle, by path. This is the bundle the PPv2 resources
        /// are built from, and it is embedded under a different resource name than the Graphics bundles
        /// Bundles.Load reads - so an asset that only lives here (the CTAA downscale shader) cannot be
        /// reached through Bundles at all, and calling Bundles for it fails with "Could not load the
        /// pps303.unity3d bundle".
        /// </summary>
        public static T Asset<T>(string path) where T : Object
        {
            if (_bundle == null)
                Load();
            return _bundle != null ? _bundle.LoadAsset<T>(path) : null;
        }
    }
}
