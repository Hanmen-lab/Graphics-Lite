using System.Reflection;
using HarmonyLib;

namespace HS2PostProcessing.Core
{
    /// <summary>
    /// Tells the plugin when Studio has finished loading a map. For a scene load that is before the
    /// scene's look is read, so there is nothing to do; for a map changed by hand it is when the map's
    /// own sky, ambient and fog have just been written over the look (see Plugin.OnMapLoaded).
    /// </summary>
    internal static class MapLoadHook
    {
        public static void Install(Harmony harmony)
        {
            MethodInfo target = null;
            System.Type map = AccessTools.TypeByName("Studio.Map");
            if (map != null)
                target = AccessTools.Method(map, "OnLoadAfter");
            if (target == null)
            {
                Plugin.Logger.LogWarning("Studio.Map.OnLoadAfter not found; changing the map leaves its own lighting over the look.");
                return;
            }
            harmony.Patch(target, postfix: new HarmonyMethod(typeof(MapLoadHook), nameof(AfterMapLoad)));
            StudioPanelHook.DisableMapPostVolume();
        }

        private static void AfterMapLoad()
        {
            StudioPanelHook.DisableMapPostVolume();
            Plugin.Instance?.OnMapLoaded();
        }
    }
}
