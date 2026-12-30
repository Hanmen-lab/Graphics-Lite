using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace HS2PostProcessing.Core
{
    /// <summary>
    /// The window's languages. Everything the plugin says is written in English in the code, and
    /// that English is the key: a table (Resources/Graphics/lang.tsv, one line a string, one column
    /// a language) gives its Japanese, Korean and Chinese, and a string the table does not have is
    /// shown as it is. So nothing has to be named or registered to be translated, a module's keys
    /// and config entries stay English whatever the language, and a missing translation is English
    /// rather than a hole.
    ///
    /// Translation happens where text is put on screen (the UI kit's text, the tooltip), not where it
    /// is declared.
    /// </summary>
    internal static class Lang
    {
        // Named as Graphics' languages: the config holds the names.
        public enum Language { Auto, English, Japanese, Korean, ChineseSimplified }

        /// <summary>The table's columns after the English one, in this order.</summary>
        private static readonly Language[] Columns = { Language.Japanese, Language.Korean, Language.ChineseSimplified };

        private static Language _current = Language.Auto;
        private static Language _loadedFor = Language.English;
        private static Dictionary<string, string> _table;

        /// <summary>The language chosen in Settings; Auto follows the system's.</summary>
        public static Language Current
        {
            get { return _current; }
            set { _current = value; }
        }

        /// <summary>The language in effect: <see cref="Current"/>, or the system's when that is Auto.</summary>
        public static Language Effective
        {
            get
            {
                if (_current != Language.Auto)
                    return _current;
                switch (Application.systemLanguage)
                {
                    case SystemLanguage.Japanese: return Language.Japanese;
                    case SystemLanguage.Korean: return Language.Korean;
                    case SystemLanguage.Chinese:
                    case SystemLanguage.ChineseSimplified:
                    case SystemLanguage.ChineseTraditional: return Language.ChineseSimplified;
                    default: return Language.English;
                }
            }
        }

        /// <summary>A string of the interface in the language in effect, or itself when there is no translation.</summary>
        public static string T(string english)
        {
            if (string.IsNullOrEmpty(english))
                return english;
            Language language = Effective;
            if (language == Language.English)
                return english;
            if (_table == null || _loadedFor != language)
            {
                _table = Load(language);
                _loadedFor = language;
            }
            string translated;
            return _table.TryGetValue(english, out translated) ? translated : english;
        }

        private static Dictionary<string, string> Load(Language language)
        {
            var table = new Dictionary<string, string>();
            int column = System.Array.IndexOf(Columns, language) + 1;
            if (column <= 0)
                return table;
            try
            {
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("HS2PostProcessing.Graphics.lang.tsv"))
                {
                    if (stream == null)
                        return table;
                    using (var reader = new StreamReader(stream, Encoding.UTF8))
                    {
                        string line;
                        while ((line = reader.ReadLine()) != null)
                        {
                            if (line.Length == 0 || line[0] == '#')
                                continue;
                            string[] cells = line.Split('\t');
                            if (cells.Length <= column || cells[column].Length == 0)
                                continue;
                            table[Unescape(cells[0])] = Unescape(cells[column]);
                        }
                    }
                }
            }
            catch (IOException e)
            {
                Plugin.Logger.LogWarning("Could not read the translations: " + e.Message);
            }
            return table;
        }

        /// <summary>A cell as written in the table: a line break is \n and a backslash is \\, so a string stays on one line.</summary>
        private static string Unescape(string cell)
        {
            if (cell.IndexOf('\\') < 0)
                return cell;
            var b = new StringBuilder(cell.Length);
            for (int i = 0; i < cell.Length; ++i)
            {
                char c = cell[i];
                if (c == '\\' && i + 1 < cell.Length)
                {
                    char next = cell[++i];
                    b.Append(next == 'n' ? '\n' : next);
                }
                else
                    b.Append(c);
            }
            return b.ToString();
        }
    }
}
