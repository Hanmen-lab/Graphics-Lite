using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace HS2PostProcessing.Core
{
    /// <summary>
    /// A file picked from a folder (a lens dirt, a cookie, a cubemap), stored by its name without the
    /// extension so a preset works on any install that has the same file. "None" is the empty name.
    /// The folder is listed when the window asks, so files added while the game runs show up.
    ///
    /// A recursive one also looks in subfolders, by name, as Graphics found its cubemaps. One with
    /// previews is shown as a gallery: the image of a file is the .png of the same name beside it.
    /// </summary>
    internal sealed class FileParam : Param, IChoice
    {
        private readonly Func<string> _folder;
        private readonly string _pattern;
        private string _value = "";
        private string[] _names = { "None" };
        private float _listedAt = -10f;

        public readonly bool Recursive, Previews;
        /// <summary>Width over height of this folder's previews, which shapes the gallery's cells: a sky's is square, a lens dirt's a screen.</summary>
        public readonly float PreviewAspect;
        private readonly Dictionary<string, string> _paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public FileParam(string key, Func<string> folder, string pattern = "*.png", string label = null, string tooltip = null,
            bool recursive = false, bool previews = false, float previewAspect = 16f / 9f)
            : base(key, label, tooltip)
        {
            PreviewAspect = previewAspect;
            _folder = folder;
            _pattern = pattern;
            Recursive = recursive;
            Previews = previews;
        }

        /// <summary>The preview image of a listed file: the .png beside it, or null.</summary>
        public string PreviewPath(string name)
        {
            string path = PathOf(name);
            if (path == null)
                return null;
            if (IsImage(path))
                return path;    // a picture is its own preview
            string png = System.IO.Path.ChangeExtension(path, ".png");
            return File.Exists(png) ? png : null;
        }

        private static bool IsImage(string path)
        {
            string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            return ext == ".png" || ext == ".jpg" || ext == ".jpeg";
        }

        /// <summary>The patterns, several separated by '|' ("*.png|*.jpg").</summary>
        private string[] Patterns => _pattern.Split('|');

        public string Folder => _folder();

        /// <summary>The picked file's name, or "" for none.</summary>
        public string Value
        {
            get { return _value; }
            set
            {
                value = value ?? "";
                if (value == _value)
                    return;
                _value = value;
                RaiseChanged();
            }
        }

        /// <summary>The picked file's full path, or null when none is picked or it is missing.</summary>
        public string Path => PathOf(_value);

        private string PathOf(string name)
        {
            if (string.IsNullOrEmpty(name))
                return null;
            string path;
            if (_paths.TryGetValue(name, out path) && File.Exists(path))
                return path;
            string folder = _folder();
            if (string.IsNullOrEmpty(folder) || Directory.Exists(folder) == false)
                return null;
            try
            {
                path = Directory.GetFiles(folder, name + ".*", Recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly)
                    .FirstOrDefault(f => Patterns.Any(p => MatchesPattern(f, p)));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                path = null;
            }
            if (path != null)
                _paths[name] = path;
            return path;
        }

        private static bool MatchesPattern(string file, string pattern)
        {
            string ext = System.IO.Path.GetExtension(pattern);
            return ext == ".*" || string.Equals(System.IO.Path.GetExtension(file), ext, StringComparison.OrdinalIgnoreCase);
        }

        public string[] Names
        {
            get
            {
                // Listed at most once a second: the window reads this on every refresh.
                if (Time.unscaledTime - _listedAt > 1f)
                {
                    _listedAt = Time.unscaledTime;
                    var names = new List<string> { "None" };
                    try
                    {
                        string folder = _folder();
                        if (string.IsNullOrEmpty(folder) == false && Directory.Exists(folder))
                        {
                            _paths.Clear();
                            foreach (string file in Patterns.SelectMany(p => Directory.GetFiles(folder, p, Recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly)))
                            {
                                string n = System.IO.Path.GetFileNameWithoutExtension(file);
                                if (_paths.ContainsKey(n))
                                    continue;   // the first of two same-named files in different folders wins, as in Graphics
                                _paths[n] = file;
                                names.Add(n);
                            }
                            names.Sort(1, names.Count - 1, StringComparer.OrdinalIgnoreCase);
                        }
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                    {
                    }
                    // A file the preset names but this install lacks still shows, so it is not lost on save.
                    if (_value.Length > 0 && names.Contains(_value) == false)
                        names.Add(_value);
                    _names = names.ToArray();
                }
                return _names;
            }
        }

        public int Index
        {
            get { return _value.Length == 0 ? 0 : Math.Max(0, Array.IndexOf(Names, _value)); }
            set
            {
                string[] names = Names;
                Value = value <= 0 || value >= names.Length ? "" : names[value];
            }
        }

        public override bool IsDefault => _value.Length == 0;
        public override void Reset() { Value = ""; }
        public override string Write() { return _value; }
        public override void Read(string text) { Value = (text ?? "").Trim(); }
    }

    /// <summary>One effect's disk texture. Replaced/disabled textures have explicit ownership.</summary>
    internal sealed class TextureSlot
    {
        private string _path;
        private bool _linear;
        public Texture2D Current { get; private set; }

        public Texture2D Load(string path, bool linear = false)
        {
            if (string.Equals(path, _path, StringComparison.OrdinalIgnoreCase) && linear == _linear)
                return Current;
            if (Current != null)
                UnityEngine.Object.Destroy(Current);
            Current = null;
            _path = path;
            _linear = linear;
            if (string.IsNullOrEmpty(path))
                return null;
            Texture2D tex = null;
            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                tex = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear)
                    { name = System.IO.Path.GetFileName(path), wrapMode = TextureWrapMode.Clamp };
                if (tex.LoadImage(bytes, true))
                {
                    Current = tex;
                    tex = null;
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Plugin.Logger.LogWarning("Could not read " + path + ": " + e.Message);
            }
            finally
            {
                if (tex != null)
                    UnityEngine.Object.Destroy(tex);
            }
            return Current;
        }
    }
}
