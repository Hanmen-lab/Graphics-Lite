using System.Text;
using UnityEngine;

namespace HS2PostProcessing.Core
{
    /// <summary>
    /// Where an object is in the scene, as text that finds it again after a reload: the names from
    /// the root down, "Map/Probes/Reflection Probe". A name shared with earlier siblings carries its
    /// place among them from the second on, "Reflection Probe#2", so copies of the same Studio item
    /// keep apart. The format is Graphics' (its planar reflection plane path), so its paths resolve.
    /// </summary>
    internal static class ScenePath
    {
        public static string Of(Transform t)
        {
            var path = new StringBuilder();
            for (; t != null; t = t.parent)
                path.Insert(0, path.Length > 0 ? Part(t) + "/" : Part(t));
            return path.ToString();
        }

        /// <summary>A path without the copy numbers ("#2") given to same-named siblings.</summary>
        public static string Unnumbered(string path)
        {
            return System.Text.RegularExpressions.Regex.Replace(path ?? "", "#[0-9]+", "");
        }

        private static string Part(Transform t)
        {
            int same = 0;
            Transform parent = t.parent;
            if (parent == null)
            {
                if (t.gameObject.scene.IsValid())
                    foreach (GameObject root in t.gameObject.scene.GetRootGameObjects())
                    {
                        if (root.transform == t)
                            break;
                        if (root.name == t.name)
                            ++same;
                    }
            }
            else
            {
                int index = t.GetSiblingIndex();
                for (int i = 0; i < index; ++i)
                    if (parent.GetChild(i).name == t.name)
                        ++same;
            }
            return same == 0 ? t.name : t.name + "#" + (same + 1);
        }

        /// <summary>The object at a path, or null while there is none (yet).</summary>
        public static GameObject Find(string path)
        {
            if (string.IsNullOrEmpty(path))
                return null;
            if (path.IndexOf('#') < 0)
                return GameObject.Find(path);
            // GameObject.Find takes the first of a name, so a numbered copy needs a sweep.
            string leaf = path.Substring(path.LastIndexOf('/') + 1);
            int hash = leaf.IndexOf('#');
            if (hash >= 0)
                leaf = leaf.Substring(0, hash);
            foreach (Transform t in Object.FindObjectsOfType<Transform>())
                if (t.name == leaf && Of(t) == path)
                    return t.gameObject;
            return null;
        }
    }
}
