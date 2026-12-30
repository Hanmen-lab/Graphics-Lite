using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace HS2PostProcessing.Core
{
    /// <summary>
    /// A look, as text: one INI section per module, one "Key = value" line per param.
    ///
    ///   [Bloom]
    ///   Enabled = true
    ///   Intensity = 1.5
    ///
    /// Readable, diffable and tolerant across versions: a section or key this build does not know is
    /// skipped, and anything the text leaves out falls back to its default. The same text is what a
    /// Studio scene stores.
    /// </summary>
    internal static class Preset
    {
        private const string Header = "# Graphics preset";

        public static string Write(IEnumerable<Module> modules, bool includeObjects = true)
        {
            var b = new StringBuilder();
            b.AppendLine(Header);
            foreach (Module m in modules)
            {
                if (m.InConfig)
                    continue;
                b.AppendLine();
                b.Append('[').Append(m.Id).AppendLine("]");
                foreach (Param p in m.AllParams())
                    if (p.PerObject == false && p.Mirror == false)
                        b.Append(p.Key).Append(" = ").AppendLine(p.Write());
                if (includeObjects)
                    (m as IObjectModule)?.WriteObjects(b);
            }
            return b.ToString();
        }

        /// <summary>
        /// Only the objects' sections - lights and reflection probes, no look - so a map light preset
        /// saves exactly what belongs to the map and leaves every module's own values alone when read.
        /// </summary>
        public static string WriteObjects(IEnumerable<Module> modules)
        {
            var b = new StringBuilder();
            b.AppendLine(Header);
            foreach (Module m in modules)
                (m as IObjectModule)?.WriteObjects(b);
            return b.ToString();
        }

        /// <summary>
        /// True while a preset or scene is being read. A module whose values normally follow what the
        /// user just picked (a skybox's own colours, say) leaves the read values alone instead.
        /// </summary>
        public static bool Reading { get; private set; }

        /// <summary>Resets every module, then applies whatever the text sets.</summary>
        public static void Read(string text, IEnumerable<Module> modules, bool includeObjects = true)
        {
            Reading = true;
            try
            {
                ReadText(text, modules, true, null, includeObjects);
            }
            finally
            {
                Reading = false;
            }
        }

        /// <summary>
        /// Only the objects' sections of a text, through a map of their keys, leaving the look alone:
        /// a scene imported into another brings its lights' settings, under the keys Studio gave them
        /// there. A key the map returns null for is skipped.
        /// </summary>
        public static void ReadObjects(string text, IEnumerable<Module> modules, Func<string, string> rekey)
        {
            Reading = true;
            try
            {
                ReadText(text, modules, false, rekey);
            }
            finally
            {
                Reading = false;
            }
        }

        /// <summary>A module's own params by key. Keys ignore case, so two that differ only in case would clash: the first is kept, and a warning names the other.</summary>
        private static Dictionary<string, Param> Keys(Module m)
        {
            var keys = new Dictionary<string, Param>(StringComparer.OrdinalIgnoreCase);
            foreach (Param p in m.AllParams())
            {
                if (p.PerObject || p.Mirror)
                    continue;
                if (keys.ContainsKey(p.Key))
                    Plugin.Logger.LogWarning(m.Id + " has two params keyed '" + p.Key + "'; the second is not read.");
                else
                    keys[p.Key] = p;
            }
            return keys;
        }

        private static void ReadText(string text, IEnumerable<Module> modules, bool look, Func<string, string> rekey, bool includeObjects = true)
        {
            Dictionary<string, Module> byId = modules.Where(m => m.InConfig == false).ToDictionary(m => m.Id, StringComparer.OrdinalIgnoreCase);
            if (includeObjects)
                foreach (Module m in byId.Values)
                    (m as IObjectModule)?.BeginRead();
            if (look)
                foreach (Module m in byId.Values)
                    m.ResetLook();

            Dictionary<string, Param> section = null;
            // An object's section, "[Module @ key]": its lines go to the module once the section ends.
            IObjectModule objects = null;
            string objectKey = null;
            var objectValues = new List<KeyValuePair<string, string>>();
            Action flush = () =>
            {
                if (objects != null)
                    objects.ReadObject(objectKey, objectValues);
                objects = null;
                objectValues.Clear();
            };
            using (var reader = new StringReader(text ?? ""))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    line = line.Trim();
                    if (line.Length == 0 || line[0] == '#' || line[0] == ';')
                        continue;

                    if (line[0] == '[' && line[line.Length - 1] == ']')
                    {
                        flush();
                        string name = line.Substring(1, line.Length - 2).Trim();
                        int at = name.IndexOf(" @ ", StringComparison.Ordinal);
                        Module m;
                        if (at > 0)
                        {
                            section = null;
                            if (includeObjects == false)
                                continue;
                            string key = name.Substring(at + 3).Trim();
                            if (rekey != null)
                                key = rekey(key);
                            if (key != null && byId.TryGetValue(name.Substring(0, at).Trim(), out m) && m is IObjectModule om)
                            {
                                objects = om;
                                objectKey = key;
                            }
                            continue;
                        }
                        section = look == false ? null : byId.TryGetValue(name, out m) ? Keys(m) : null;
                        continue;
                    }

                    int eq = line.IndexOf('=');
                    if (objects != null && eq > 0)
                    {
                        objectValues.Add(new KeyValuePair<string, string>(line.Substring(0, eq).Trim(), line.Substring(eq + 1).Trim()));
                        continue;
                    }
                    Param param;
                    if (section != null && eq > 0 && section.TryGetValue(line.Substring(0, eq).Trim(), out param))
                    {
                        param.Read(line.Substring(eq + 1).Trim());
                        param.Stated = true;
                    }
                }
            }
            flush();
        }
    }

    /// <summary>The presets folder: one .preset file per look.</summary>
    internal sealed class PresetStore
    {
        public const string Extension = ".preset";
        private readonly Func<string> _folder;

        public PresetStore(Func<string> folder)
        {
            _folder = folder;
        }

        public string Folder => _folder();

        public List<string> List()
        {
            if (Directory.Exists(Folder) == false)
                return new List<string>();

            // Subfolders included, as "Subfolder/Name": Graphics' preset list nested, and the name is
            // what Save and Load take, so a preset in a subfolder round-trips.
            var names = new List<string>();
            foreach (string file in Directory.GetFiles(Folder, "*" + Extension, SearchOption.AllDirectories))
            {
                string rel = file.Substring(Folder.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                names.Add(rel.Substring(0, rel.Length - Extension.Length).Replace('\\', '/'));
            }
            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
        }

        public bool Exists(string name)
        {
            return string.IsNullOrEmpty(name) == false && File.Exists(PathOf(name));
        }

        /// <summary>
        /// A preset's text, whichever plugin saved the file: this one's is the text itself, one of
        /// Graphics' (a MessagePack file under the same extension, in the same folder) is converted.
        /// </summary>
        public string Load(string name)
        {
            return LoadFile(PathOf(name));
        }

        /// <summary>Graphics .default files use the same MessagePack payload as .preset files.</summary>
        internal static string LoadFile(string path)
        {
            return LoadBytes(File.ReadAllBytes(path), Path.GetFileName(path));
        }

        /// <summary>Reads a preset from raw bytes (either this plugin's text or Graphics' MessagePack).</summary>
        internal static string LoadBytes(byte[] bytes, string name)
        {
            int start = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
            if (IsText(bytes, start))
                return Encoding.UTF8.GetString(bytes, start, bytes.Length - start);
            string imported;
            try
            {
                imported = GraphicsImport.ToPreset(bytes);
            }
            catch (Exception e) when ((e is IOException) == false)
            {
                throw new IOException("\"" + name + "\" could not be read as a Graphics preset: " + e.Message);
            }
            if (imported == null)
                throw new IOException("\"" + name + "\" is neither this plugin's preset nor one of Graphics'.");
            return imported;
        }

        /// <summary>This plugin's presets are text that opens with a comment or a section; Graphics' open with a MessagePack map.</summary>
        private static bool IsText(byte[] bytes, int start)
        {
            for (int i = start; i < bytes.Length; ++i)
            {
                byte b = bytes[i];
                if (b == ' ' || b == '\t' || b == '\r' || b == '\n')
                    continue;
                return b == '#' || b == '[' || b == ';';
            }
            return true;    // empty: a look that says nothing
        }

        public void Save(string name, string text)
        {
            string path = PathOf(name);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text, new UTF8Encoding(false));
        }

        public void Delete(string name)
        {
            if (Exists(name))
                File.Delete(PathOf(name));
        }

        /// <summary>
        /// A name typed by the user, with anything Windows would refuse taken out. A slash keeps its
        /// meaning - "Folder/Name" is the preset Name in the subfolder Folder, as the list shows it -
        /// so a preset in a subfolder is saved back where it is.
        /// </summary>
        public static string Clean(string name)
        {
            if (name == null)
                return "";
            var parts = new List<string>();
            foreach (string raw in name.Split('/', '\\'))
            {
                string part = raw;
                foreach (char c in Path.GetInvalidFileNameChars())
                    part = part.Replace(c.ToString(), "");
                part = part.Trim().TrimEnd('.');
                if (part.Length > 0)
                    parts.Add(part);
            }
            return string.Join("/", parts.ToArray());
        }

        private string PathOf(string name)
        {
            return Path.Combine(Folder, name + Extension);
        }
    }
}
