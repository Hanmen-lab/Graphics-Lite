using System;
using System.Collections;
using System.Collections.Generic;
using ExtensibleSaveFormat;
using KKAPI.Studio.SaveLoad;
using KKAPI.Utilities;
using Studio;
using UnityEngine;

namespace HS2PostProcessing.Core
{
    /// <summary>
    /// Keeps the look with a Studio scene. A scene stores the same text a preset file holds, so a
    /// scene and a preset can never disagree about what a setting means. Lights and other scene
    /// objects are in it too, one section each.
    ///
    /// The plugin shares Graphics' GUID (ore.graphics), so a scene saved by Graphics arrives here too.
    /// Its look ("bytes") and its lights ("lightDataBytes") are converted by <see cref="GraphicsImport"/>;
    /// everything Graphics stored is kept and written back on save, so the scene still opens in
    /// Graphics as it was.
    ///
    /// The text is read three frames after the scene, as Graphics did: Studio finishes setting its
    /// lights up after it reports the scene loaded.
    /// </summary>
    internal sealed class SceneData : SceneCustomFunctionController
    {
        private const string Key = "hs2pp";
        private const int Version = 2;

        /// <summary>What Graphics stored in the scene last loaded, written back unchanged on save.</summary>
        private static Dictionary<string, object> _graphicsData;

        protected override void OnSceneSave()
        {
            var data = new PluginData { version = Version };
            if (_graphicsData != null)
                foreach (KeyValuePair<string, object> pair in _graphicsData)
                    data.data[pair.Key] = pair.Value;
            data.data[Key] = Plugin.Instance.WritePreset();
            SetExtendedData(data);
        }

        protected override void OnSceneLoad(SceneOperationKind operation, ReadOnlyDictionary<int, ObjectCtrlInfo> loadedItems)
        {
            if (operation != SceneOperationKind.Import)
            {
                TimelineIntegration.SceneChanging();
                Plugin.Instance.ResetTemporaryDepthOfField();
            }
            PluginData data = operation == SceneOperationKind.Clear ? null : GetExtendedData();
            Plugin.Instance.StartCoroutine(AfterLoad(operation, data, loadedItems));
        }

        /// <summary>
        /// A copied Studio light gets its source's settings - shadows, volumetrics, cookie, the camera
        /// light and the rest - as Graphics did: the sources' sections, read back under the copies' keys.
        /// </summary>
        protected override void OnObjectsCopied(ReadOnlyDictionary<int, ObjectCtrlInfo> copiedItems)
        {
            Plugin.Instance.StartCoroutine(AfterCopy(copiedItems));
        }

        private static IEnumerator AfterCopy(ReadOnlyDictionary<int, ObjectCtrlInfo> copiedItems)
        {
            yield return null;   // the copies are set up and can be listed
            Plugin.Instance.ReadObjects(Plugin.Instance.WritePreset(), key => Rekey(key, copiedItems));
            Plugin.Instance.RefreshBakedLighting();
        }

        private static IEnumerator AfterLoad(SceneOperationKind operation, PluginData data, ReadOnlyDictionary<int, ObjectCtrlInfo> loadedItems)
        {
            yield return null;
            yield return null;
            yield return null;

            if (operation == SceneOperationKind.Import)
            {
                // Importing merges another scene's objects into this one: the look stays this
                // scene's, and the imported lights bring their settings under their new keys.
                string text = data == null ? null : Text(data, false);
                if (text != null)
                    Plugin.Instance.ReadObjects(text, key => Rekey(key, loadedItems));
                Plugin.Instance.RefreshBakedLighting();
                yield break;
            }

            _graphicsData = null;
            if (data != null)
            {
                foreach (KeyValuePair<string, object> pair in data.data)
                {
                    if (pair.Key == Key)
                        continue;
                    if (_graphicsData == null)
                        _graphicsData = new Dictionary<string, object>();
                    _graphicsData[pair.Key] = pair.Value;
                }
            }

            int load = ++_loads;
            string look = data == null ? null : Text(data, true);
            ApplyLook(look);
            // The scene's own answer to "Disable Baked Lighting" now rules, for as long as its map can
            // still be on its way in (see Plugin.HoldSceneBakedLighting).
            Plugin.Instance.HoldSceneBakedLighting();
            Plugin.Instance.RefreshBakedLighting();

            // FSR3 begins again for this scene. Its context holds temporal accumulation and the auto
            // exposure, so the same scene loaded a second time would otherwise reuse what the first load
            // left behind and settle somewhere else - the one measured difference left between a first
            // load and a reload, with every value the look carries identical. Once per load, not once per
            // re-apply: resetting it every second would leave the exposure no time to converge at all.
            if (Plugin.Instance.Context != null && Plugin.Instance.Context.Layer != null
                && Plugin.Instance.Context.Layer.superResolution != null)
                Plugin.Instance.Context.Layer.superResolution.ResetContext();

            // Read once more after the scene has settled: Studio goes on setting its lights up for a
            // moment after it reports the scene loaded.
            float until = Time.unscaledTime + 2f;
            while (Time.unscaledTime < until)
                yield return null;
            if (load != _loads)
                yield break;   // another scene has been loaded since
            // Read the text again rather than re-applying the first one: the conversion asks the game's
            // profile for some of what it writes, so a profile that turned up in the meantime changes it.
            string again = data == null ? null : Text(data, false);
            if (again != null)
                look = again;
            ApplyLook(look);
            Plugin.Instance.HoldSceneBakedLighting();
            Plugin.Instance.ReapplyAll();
            Plugin.Instance.RefreshBakedLighting();
        }

        private static int _loads;
        private static void ApplyLook(string look)
        {
            if (look != null)
                Plugin.Instance.ReadPreset(look);
            else
                // A scene saved without this plugin, or a cleared one: start from the default look.
                Plugin.Instance.LoadDefaultPreset();
        }

        /// <summary>The scene's text: this plugin's own, or Graphics' converted.</summary>
        private static string Text(PluginData data, bool report)
        {
            object value;
            if (data.data.TryGetValue(Key, out value) && value is string preset)
                return preset;
            if (data.data.TryGetValue("bytes", out value) && value is byte[] bytes && bytes.Length > 0)
            {
                try
                {
                    string imported = GraphicsImport.ToPreset(bytes, HasLegacyDofTarget()) ?? "";
                    if (data.data.TryGetValue("lightDataBytes", out value) && value is byte[] lights && lights.Length > 0)
                        imported += GraphicsImport.LightsToPreset(lights);
                    if (data.data.TryGetValue("volumetricLights2Bytes", out value) && value is byte[] volumes && volumes.Length > 0)
                        imported += GraphicsImport.VolumetricsToPreset(volumes);
                    bool keepDefault = data.data.TryGetValue("containsDefaultReflectionProbeData", out value) && value is bool kept && kept;
                    data.data.TryGetValue("reflectionProbeBytes", out value);
                    imported += GraphicsImport.ProbesToPreset(value as byte[], keepDefault);
                    if (report)
                        Plugin.Logger.LogDebug("Loaded the scene's Graphics look.");
                    return imported;
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogWarning("Could not read the scene's Graphics look: " + e.Message);
                }
            }
            return null;
        }

        private static bool HasLegacyDofTarget()
        {
            var objects = Studio.Studio.Instance?.dicObjectCtrl;
            if (objects == null)
                return false;
            foreach (ObjectCtrlInfo info in objects.Values)
                if (info is OCIFolder folder && folder.objectItem != null
                    && folder.objectItem.activeInHierarchy
                    && (folder.name == "DOF Target" || folder.objectItem.name == "DOF Target"))
                    return true;
            return false;
        }

        /// <summary>An object's key in the scene it came from, as its key now (null: not one of these objects).</summary>
        private static string Rekey(string key, ReadOnlyDictionary<int, ObjectCtrlInfo> loadedItems)
        {
            const string studio = "studio ";
            int old;
            ObjectCtrlInfo info;
            if (key.StartsWith(studio, StringComparison.Ordinal) == false
                || int.TryParse(key.Substring(studio.Length), out old) == false
                || loadedItems.TryGetValue(old, out info) == false || info?.objectInfo == null)
                return null;
            return studio + info.objectInfo.dicKey;
        }
    }
}
