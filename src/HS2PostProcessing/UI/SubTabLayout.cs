using System;
using System.Collections.Generic;
using System.Linq;
using HS2PostProcessing.Core;

namespace HS2PostProcessing.UI
{
    /// <summary>
    /// Where each module's card is shown: on the sub-tab its module names, unless the user has moved
    /// it onto a sub-tab of their own. A sub-tab is only a page of cards - nothing a look or a scene
    /// stores - so the arrangement is the window's, kept in its config as one line:
    /// "Tab/Name=ModuleId,ModuleId;Tab/Name=" in the order the sub-tabs were added.
    /// </summary>
    internal sealed class SubTabLayout
    {
        private readonly List<KeyValuePair<Tab, string>> _added = new List<KeyValuePair<Tab, string>>();
        /// <summary>Module id to the added sub-tab its card was moved onto.</summary>
        private readonly Dictionary<string, string> _moved = new Dictionary<string, string>();

        /// <summary>The sub-tab a module's card is on.</summary>
        public string SubOf(Module module)
        {
            string sub;
            return _moved.TryGetValue(module.Id, out sub) && IsAdded(module.Tab, sub) ? sub : module.Sub;
        }

        /// <summary>The sub-tabs the user added to a tab, in the order they were added.</summary>
        public IEnumerable<string> Added(Tab tab)
        {
            return _added.Where(a => a.Key == tab).Select(a => a.Value);
        }

        public bool IsAdded(Tab tab, string sub)
        {
            return _added.Any(a => a.Key == tab && a.Value == sub);
        }

        /// <summary>Adds a sub-tab; false when the name is empty or the tab already has one of that name.</summary>
        public bool Add(Tab tab, string name)
        {
            name = Clean(name);
            if (name.Length == 0 || IsAdded(tab, name) || Tabs.Subs(tab).Contains(name, StringComparer.OrdinalIgnoreCase))
                return false;
            _added.Add(new KeyValuePair<Tab, string>(tab, name));
            return true;
        }

        /// <summary>Takes an added sub-tab away; the cards on it go back to where their modules put them.</summary>
        public void Remove(Tab tab, string name, IEnumerable<Module> modules)
        {
            _added.RemoveAll(a => a.Key == tab && a.Value == name);
            foreach (Module m in modules)
            {
                string sub;
                if (m.Tab == tab && _moved.TryGetValue(m.Id, out sub) && sub == name)
                    _moved.Remove(m.Id);
            }
        }

        /// <summary>Moves a module's card onto a sub-tab of its tab; onto its own again when that is where it goes.</summary>
        public void Move(Module module, string sub)
        {
            if (sub == module.Sub || IsAdded(module.Tab, sub) == false)
                _moved.Remove(module.Id);
            else
                _moved[module.Id] = sub;
        }

        // The characters the stored line is built from cannot be part of a name.
        private static string Clean(string name)
        {
            name = (name ?? "").Replace("=", "").Replace(";", "").Replace(",", "").Replace("/", "").Trim();
            return name.Length > 24 ? name.Substring(0, 24).Trim() : name;
        }

        public string Write()
        {
            return string.Join(";", _added.Select(a => a.Key + "/" + a.Value + "="
                + string.Join(",", _moved.Where(m => m.Value == a.Value).Select(m => m.Key).ToArray())).ToArray());
        }

        public void Read(string text)
        {
            _added.Clear();
            _moved.Clear();
            foreach (string entry in (text ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int slash = entry.IndexOf('/'), equals = entry.IndexOf('=');
                if (slash <= 0 || equals < slash)
                    continue;
                Tab tab;
                try
                {
                    tab = (Tab)Enum.Parse(typeof(Tab), entry.Substring(0, slash), true);
                }
                catch (ArgumentException)
                {
                    continue;   // a tab this version does not have
                }
                string name = Clean(entry.Substring(slash + 1, equals - slash - 1));
                if (name.Length == 0 || IsAdded(tab, name))
                    continue;
                _added.Add(new KeyValuePair<Tab, string>(tab, name));
                foreach (string id in entry.Substring(equals + 1).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                    _moved[id.Trim()] = name;
            }
        }
    }
}
