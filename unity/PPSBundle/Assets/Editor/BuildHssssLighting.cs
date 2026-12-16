using System.IO;
using UnityEditor;
using UnityEngine;

public static class BuildHssssLighting
{
    public static void Build()
    {
        string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../Build"));
        Directory.CreateDirectory(output);
        var builds = new[] {
            new AssetBundleBuild {
                assetBundleName = "hssss-deferred.unity3d",
                assetNames = new[] {
                    "Assets/HSSSS/Shaders/Hidden/InternalDeferredShading.shader",
                    "Assets/HSSSS/NGSS/Shaders/Hidden/InternalDeferredShadingNGSS.shader"
                }
            },
            new AssetBundleBuild {
                assetBundleName = "hssss-deferredstandard.unity3d",
                assetNames = new[] { "Assets/HSSSS/Shaders/Hidden/InternalDeferredShadingStandard.shader" }
            },
            new AssetBundleBuild {
                assetBundleName = "hssss-pass.unity3d",
                assetNames = new[] {
                    "Assets/HSSSS/Shaders/PostFX/SSS/SSSPrePass.shader",
                    "Assets/HSSSS/Shaders/PostFX/SSS/SSSMainPass.shader"
                }
            }
        };
        var manifest = BuildPipeline.BuildAssetBundles(output, builds,
            BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.ForceRebuildAssetBundle,
            BuildTarget.StandaloneWindows64);
        if (manifest == null) throw new IOException("HSSSS lighting shader build failed.");
        foreach (var build in builds)
            File.Copy(Path.Combine(output, build.assetBundleName),
                Path.GetFullPath(Path.Combine(Application.dataPath, "../../../src/HS2PostProcessing/Resources/Graphics", build.assetBundleName)), true);
    }
}
