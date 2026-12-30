using System;
using System.IO;
using UnityEngine.SceneManagement;

namespace HS2PostProcessing.Core
{
    /// <summary>
    /// A map's own lights and reflection probes, saved and loaded independently of the look. The file
    /// lives in a mapLightPresets/ folder beside the presets folder, one per scene (and per H map), as
    /// Graphics did - so a custom light setup for a map comes back whenever that map loads, without
    /// dragging the whole look with it.
    ///
    /// It is the same text format as a preset, but only the object sections ([DirectionalLights @ ...],
    /// [PointLights @ ...], [SpotLights @ ...], [ReflectionProbes @ ...]) - nothing of the look itself.
    /// </summary>
    internal static class MapLightPreset
    {
        public const string Extension = ".light";

        /// <summary>mapLightPresets/ beside the presets folder.</summary>
        public static string Folder
        {
            get
            {
                string parent = Path.GetDirectoryName(Plugin.Instance.PresetFolder.Value);
                return Path.Combine(string.IsNullOrEmpty(parent) ? Plugin.Instance.PresetFolder.Value : parent, "mapLightPresets");
            }
        }

        public static string SceneName => SceneManager.GetActiveScene().name;

        /// <summary>The H scene's map, so two maps in the same scene do not share one preset; null outside an H scene.</summary>
        public static string MapName
        {
            get
            {
#if AI
                // AI-Shoujo has no H maps to tell apart, as in Graphics.
                return null;
#else
                // Asked for by the Presets page as it is built: a map the table does not know must not
                // take the page down with it.
                try
                {
                    if (Manager.HSceneManager.isHScene)
                        return Manager.BaseMap.infoTable[Singleton<Manager.HSceneManager>.Instance.mapID].MapNames[0];
                }
                catch (Exception)
                {
                }
                return null;
#endif
            }
        }

        private static string FileName(bool original) =>
            SceneName + (MapName == null ? "" : "-" + MapName) + (original ? "-original" : "") + Extension;

        public static bool Exists(bool original) => File.Exists(Path.Combine(Folder, FileName(original)));

        public static void Save(bool original)
        {
            string text = Preset.WriteObjects(Plugin.Instance.Modules);
            string path = Path.Combine(Folder, FileName(original));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text);
            Plugin.Logger.LogDebug("Saved map light preset " + Path.GetFileName(path) + ".");
        }

        public static bool Load(bool original)
        {
            string path = Path.Combine(Folder, FileName(original));
            if (File.Exists(path) == false)
                return false;
            try
            {
                Preset.ReadObjects(File.ReadAllText(path), Plugin.Instance.Modules, null);
                Plugin.Logger.LogDebug("Loaded map light preset " + Path.GetFileName(path) + ".");
                return true;
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("Could not load map light preset '" + Path.GetFileName(path) + "': " + e.Message);
                return false;
            }
        }

        /// <summary>Back to the map's own lights: the -original remembered on first entry, if it was saved.</summary>
        public static bool Reset()
        {
            if (Load(true))
                return true;
            Plugin.Logger.LogDebug("No -original map light preset to reset to for " + FileName(false) + ".");
            return false;
        }
    }
}
