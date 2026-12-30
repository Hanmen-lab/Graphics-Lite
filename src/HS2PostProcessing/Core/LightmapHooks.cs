using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace HS2PostProcessing.Core
{
    /// <summary>
    /// "Disable Baked Lighting" has to hold on the map it was switched on for, and the game writes its
    /// lightmaps back on its own: every map object tree carries a LightmapPrefab that puts its saved
    /// lightmap index and scale/offset onto its renderers when it starts (LightmapPrefab.Start ->
    /// Resetup), a frame or more after the map has reported itself loaded - so a scan done at the load
    /// is undone right after it. The write is followed instead of raced with: that tree is taken off
    /// again as soon as the game has written it, while the setting is on
    /// (see EnvironmentLighting.ClearBakedLighting). A map change turns the setting off by itself, so
    /// none of this reaches a new map (see Plugin.OnMapLoaded).
    /// </summary>
    internal static class LightmapHooks
    {
        public static void Install(Harmony harmony)
        {
            try
            {
                // By name: the game's own type, and AI-Shoujo's build is the same source.
                System.Type type = AccessTools.TypeByName("LightmapPrefab");
                MethodInfo target = type != null ? AccessTools.Method(type, "Resetup") : null;
                if (target == null)
                {
                    Plugin.Logger.LogDebug("LightmapPrefab.Resetup not found; a map change leaves its " +
                        "baked lighting on until the next scene load re-scans it.");
                    return;
                }
                harmony.Patch(target, postfix: new HarmonyMethod(typeof(LightmapHooks), nameof(AfterResetup)));
            }
            catch (System.Exception e)
            {
                Plugin.Logger.LogWarning("Map lightmap hook skipped: " + e.Message);
            }
        }

        private static void AfterResetup(MonoBehaviour __instance)
        {
            Plugin.Instance?.ClearBakedLighting(__instance.gameObject);
        }
    }
}
