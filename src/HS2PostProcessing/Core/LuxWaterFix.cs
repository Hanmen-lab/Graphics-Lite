using System.Collections;
using HarmonyLib;
using LuxWater;
using UnityEngine;

namespace HS2PostProcessing.Core
{
    /// <summary>
    /// LuxWater's planar reflection reads its shared material once and can then stay on a stale one.
    /// Graphics re-fetched it the frame after the component enabled (Shared/Patch/Studio.cs:113-122).
    /// </summary>
    internal static class LuxWaterFix
    {
        public static void Install(Harmony harmony)
        {
            try
            {
                harmony.Patch(AccessTools.Method(typeof(LuxWater_PlanarReflection), "OnEnable"),
                    postfix: new HarmonyMethod(typeof(LuxWaterFix), nameof(OnEnablePostfix)));
                harmony.Patch(AccessTools.Method(typeof(LuxWater_PlanarReflection), "RenderHelpCameras", new[] { typeof(Camera) }),
                    prefix: new HarmonyMethod(typeof(LuxWaterFix), nameof(ShouldRenderReflection)));
            }
            catch (System.Exception e)
            {
                Plugin.Logger.LogWarning("LuxWater planar reflection fix skipped: " + e.Message);
            }
        }

        // LuxWater reuses a single reflection camera and texture across all callers.
        // A SEGI voxel/shadow draw must not replace the water reflection with its orthographic view.
        private static bool ShouldRenderReflection(Camera __0)
        {
            var proxy = Effects.SEGI.SEGI.RenderingProxy;
            return proxy == null || proxy != __0;
        }

        private static void OnEnablePostfix(LuxWater_PlanarReflection __instance)
        {
            __instance.StartCoroutine(RefreshMaterial(__instance));
        }

        private static IEnumerator RefreshMaterial(LuxWater_PlanarReflection instance)
        {
            yield return null;
            Renderer r = instance.GetComponent<Renderer>();
            if (r != null)
                instance.m_SharedMaterial = r.sharedMaterial;
        }
    }
}
