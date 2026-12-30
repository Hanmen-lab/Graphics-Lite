using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace HS2PostProcessing.Core
{
    /// <summary>
    /// Graphics' own preset files (.preset, its MessagePack Preset, the same block a scene stores),
    /// read from Graphics' preset folder and loaded the way Graphics loaded them: through its
    /// "Preset Filters", which keep the current sky, GI, shadows and the rest unless ticked. The
    /// folder and the filters are the ones in Graphics' config, which is this plugin's too.
    /// </summary>
    internal static class GraphicsPresets
    {
        public const string Extension = ".preset";

        /// <summary>A filter of Graphics' config, its default there, and this plugin's modules it covers.</summary>
        internal static readonly (string Key, bool Default, string[] Modules)[] Filters =
        {
            ("Load Preset Skybox", false, new[] { "Sky" }),
            ("Load Preset SEGI", false, new[] { "SEGI" }),
            ("Load Preset SSS", true, new[] { "SkinScattering" }),
            ("Load Preset Shadows", false, new[] { "ShadowQuality" }),
            ("Load Preset Aura", false, new[] { "Aura" }),
            ("Load Preset Volumetrics", false, new[] { "VolumetricLights" }),
            ("Load Preset LuxWater", false, new[] { "Underwater" }),
            ("Load Preset Height Fog", true, new[] { "GlobalFog" }),
            ("Load Preset Depth of Field", false, new[] { "DepthOfField" }),
        };

        /// <summary>Whether a filter is on (load that setting) in this plugin's own config, so it is editable in the window.</summary>
        internal static bool FilterOn(string key)
        {
            return Plugin.Instance.PresetFilters[key].Value;
        }

        /// <summary>
        /// A preset's text with the current look kept for whatever the filters leave out, so the filters
        /// apply to Graphics' presets and this plugin's own alike.
        /// </summary>
        public static string ApplyFilters(string preset, string current)
        {
            var keep = new HashSet<string>(Filters.Where(f => FilterOn(f.Key) == false).SelectMany(f => f.Modules),
                StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> now = Sections(current, out _);
            Dictionary<string, string> sections = Sections(preset, out List<string> order);
            foreach (string id in keep)
            {
                string text;
                if (now.TryGetValue(id, out text))
                {
                    if (sections.ContainsKey(id) == false)
                        order.Add(id);
                    sections[id] = text;
                }
                else
                    sections.Remove(id);
            }
            // The objects' settings (each light's, "[Module @ key]") are the scene's, not the look's.
            foreach (KeyValuePair<string, string> section in now)
            {
                if (section.Key.Contains(" @ ") == false)
                    continue;
                if (sections.ContainsKey(section.Key) == false)
                    order.Add(section.Key);
                sections[section.Key] = section.Value;
            }
            if (keep.Contains("Sky"))
            {
                string camera;
                sections.TryGetValue("Camera", out camera);
                if (camera == null)
                    order.Add("Camera");
                sections["Camera"] = SetLine(camera ?? "", "Background", "Sky");
            }

            var b = new StringBuilder();
            foreach (string id in order)
            {
                string text;
                if (sections.TryGetValue(id, out text))
                    b.AppendLine().Append('[').Append(id).AppendLine("]").Append(text);
            }
            return b.ToString();
        }

        /// <summary>
        /// A text's sections by module id, each the lines under its header. A module can have more than
        /// one section - a converted Graphics preset writes [Bloom] for PPv2's bloom and again for
        /// Beautify's values - and they are joined, as reading the text in order would apply them:
        /// keeping only the last one dropped the first's Engine and Enabled, so a 2.9 preset's Beautify
        /// Bloom came back as Standard with Beautify's numbers.
        /// </summary>
        private static Dictionary<string, string> Sections(string text, out List<string> order)
        {
            var sections = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            order = new List<string>();
            string id = null;
            var body = new StringBuilder();
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                string trimmed = line.Trim();
                if (trimmed.StartsWith("[") && trimmed.EndsWith("]") && trimmed.Contains("=") == false)
                {
                    if (id != null)
                        Put(sections, id, body.ToString());
                    id = trimmed.Substring(1, trimmed.Length - 2).Trim();
                    if (sections.ContainsKey(id) == false)
                        order.Add(id);
                    body.Length = 0;
                }
                else if (id != null && trimmed.Length > 0)
                    body.AppendLine(line);
            }
            if (id != null)
                Put(sections, id, body.ToString());
            return sections;
        }

        private static void Put(Dictionary<string, string> sections, string id, string body)
        {
            string before;
            sections[id] = sections.TryGetValue(id, out before) ? before + body : body;
        }

        private static string SetLine(string section, string key, string value)
        {
            var lines = section.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0).ToList();
            int at = lines.FindIndex(l => l.Split('=')[0].Trim().Equals(key, StringComparison.OrdinalIgnoreCase));
            string line = key + " = " + value;
            if (at >= 0)
                lines[at] = line;
            else
                lines.Add(line);
            return string.Join(Environment.NewLine, lines) + Environment.NewLine;
        }
    }
}
