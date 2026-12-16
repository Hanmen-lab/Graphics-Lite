using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using Studio;
using UnityEngine;

namespace Knife.DeferredDecals
{
    /// <summary>
    /// What Graphics hooked in Studio for decal items (its Hooks/StudioReset): an item's visibility
    /// switch shows or hides its decal, and a selected decal draws its box. Installed by
    /// HS2PostProcessing; the coroutines run on the object it passes.
    /// </summary>
    public static class DecalHooks
    {
        private static MonoBehaviour _host;
        private static readonly List<DecalProxy> _selected = new List<DecalProxy>();

        public static void Install(string harmonyId, MonoBehaviour host)
        {
            if (_host != null)
                return;
            _host = host;
            var harmony = new Harmony(harmonyId + ".decals");
            harmony.Patch(AccessTools.Method(typeof(OCIItem), "set_visible"), postfix: new HarmonyMethod(typeof(DecalHooks), nameof(ItemVisible)));
            harmony.Patch(AccessTools.Method(typeof(AdvancedStudioUI.StudioItemControl), "MakeForm"), postfix: new HarmonyMethod(typeof(DecalHooks), nameof(MakeForm)));
            var deselect = new HarmonyMethod(typeof(DecalHooks), nameof(ClearSelection));
            harmony.Patch(AccessTools.Method(typeof(HooahComponents.Hooks.Hooks), "OnSelectStudioItem"), prefix: deselect);
            harmony.Patch(AccessTools.Method(typeof(HooahComponents.Hooks.Hooks), "OnDeselectStudioItem"), prefix: deselect);
        }

        private static void ItemVisible(OCIItem __instance, bool __0)
        {
            if (_host != null)
                _host.StartCoroutine(SetVisible(__instance, __0));
        }

        private static IEnumerator SetVisible(OCIItem item, bool visible)
        {
            // A scene load sets visibility before the decal has made its proxy.
            for (int i = 0; i < 5; ++i)
                yield return null;
            DecalProxy decal = item.objectItem != null ? item.objectItem.GetComponent<DecalProxy>() : null;
            if (decal != null && decal.SourceDecal != null)
                decal.SourceDecal.enabled = visible;
        }

        private static void MakeForm(GameObject[] gameObjects)
        {
            if (gameObjects != null)
                foreach (GameObject go in gameObjects)
                {
                    DecalProxy proxy = go != null ? go.GetComponent<DecalProxy>() : null;
                    if (proxy != null)
                        _selected.Add(proxy);
                }
            foreach (DecalProxy decal in _selected)
                if (decal != null && decal.SourceDecal != null)
                    decal.SourceDecal.NeedDrawGizmo = true;
        }

        private static void ClearSelection()
        {
            foreach (DecalProxy decal in _selected)
                if (decal != null && decal.SourceDecal != null)
                    decal.SourceDecal.NeedDrawGizmo = false;
            _selected.Clear();
        }
    }
}
