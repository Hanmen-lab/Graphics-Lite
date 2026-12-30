using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace HS2PostProcessing.Core
{
    /// <summary>
    /// Small previews of picture files, for the galleries. A gallery of lens dirts or cookies is a
    /// folder of pictures at their full size - 4K and beyond - and showing each as its own preview
    /// meant decoding every one and keeping it: seconds of stalls on opening, and gigabytes of textures
    /// held for as long as the game ran, which is what dragged the frame rate down afterwards.
    ///
    /// A preview is made once: the picture is decoded, drawn down to at most <see cref="Size"/> pixels
    /// and written to BepInEx/cache, and the full picture is released again. After that a gallery
    /// reads the small file. The cache is keyed by the file's path, size and date, so a picture that
    /// is replaced gets a new preview.
    /// </summary>
    internal static class Thumbnails
    {
        /// <summary>The longest side of a preview, in pixels: twice a gallery cell, for a doubled interface scale.</summary>
        private const int Size = 256;

        private static readonly Dictionary<string, Texture2D> _cache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private static string _folder;

        private static string Folder
        {
            get
            {
                if (_folder == null)
                {
                    _folder = Path.Combine(Path.Combine(BepInEx.Paths.CachePath, "HS2PostProcessing"), "thumbnails");
                    Directory.CreateDirectory(_folder);
                }
                return _folder;
            }
        }

        /// <summary>Whether the preview is already in memory or on disk, so that loading it costs next to nothing.</summary>
        public static bool Ready(string path)
        {
            if (string.IsNullOrEmpty(path))
                return true;
            Texture2D tex;
            if (_cache.TryGetValue(path, out tex) && tex != null)
                return true;
            try
            {
                return File.Exists(CacheFile(path));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>The preview of a picture file, made if there is none yet. Null when the file cannot be read.</summary>
        public static Texture2D Load(string path)
        {
            if (string.IsNullOrEmpty(path))
                return null;
            Texture2D tex = null;
            if (_cache.TryGetValue(path, out tex) && tex != null)
                return tex;
            try
            {
                string cached = CacheFile(path);
                tex = File.Exists(cached) ? Read(cached, false) : null;
                if (tex == null)
                {
                    tex = Make(path);
                    if (tex != null)
                        File.WriteAllBytes(cached, tex.EncodeToPNG());
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Plugin.Logger.LogWarning("Could not make a preview of " + path + ": " + e.Message);
                // Keep an already generated preview even if writing its disk cache failed.
            }
            if (tex != null)
                tex.Apply(false, true); // PNG encoding is complete; no CPU pixel copy is needed.
            _cache[path] = tex;
            return tex;
        }

        private static Texture2D Read(string file, bool mipmaps)
        {
            byte[] bytes = File.ReadAllBytes(file);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipmaps) { name = Path.GetFileName(file), wrapMode = TextureWrapMode.Clamp };
            try
            {
                if (tex.LoadImage(bytes))
                    return tex;
            }
            catch
            {
                UnityEngine.Object.Destroy(tex);
                throw;
            }
            UnityEngine.Object.Destroy(tex);
            return null;
        }

        private static Texture2D Make(string path)
        {
            Texture2D full = Read(path, true);
            if (full == null || full.width <= Size && full.height <= Size)
                return full;
            RenderTexture target = null;
            Texture2D small = null;
            RenderTexture previous = RenderTexture.active;
            try
            {
                float scale = Size / (float)Mathf.Max(full.width, full.height);
                int width = Mathf.Max(1, Mathf.RoundToInt(full.width * scale));
                int height = Mathf.Max(1, Mathf.RoundToInt(full.height * scale));
                target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(full, target);
                RenderTexture.active = target;
                small = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = full.name, wrapMode = TextureWrapMode.Clamp };
                small.ReadPixels(new Rect(0f, 0f, width, height), 0, 0, false);
                small.Apply(false, false);
                Texture2D result = small;
                small = null;
                return result;
            }
            finally
            {
                RenderTexture.active = previous;
                if (target != null) RenderTexture.ReleaseTemporary(target);
                if (small != null) UnityEngine.Object.Destroy(small);
                UnityEngine.Object.Destroy(full);
            }
        }

        /// <summary>After closing a gallery, retain displayed previews and at most 128 spare entries.</summary>
        public static void Trim(IEnumerable<Texture> displayed)
        {
            var keep = new HashSet<Texture>(displayed);
            int spare = 0;
            foreach (var pair in _cache.ToArray())
            {
                if (pair.Value != null && keep.Contains(pair.Value))
                    continue;
                if (pair.Value != null && spare++ < 128)
                    continue;
                if (pair.Value != null) UnityEngine.Object.Destroy(pair.Value);
                _cache.Remove(pair.Key);
            }
        }

        private static string CacheFile(string path)
        {
            var info = new FileInfo(path);
            string key = path.ToLowerInvariant() + "|" + info.Length + "|" + info.LastWriteTimeUtc.Ticks;
            // FNV-1a, 64 bit: a file name from the key, the same on every run.
            ulong hash = 14695981039346656037UL;
            foreach (char c in key)
            {
                hash ^= c;
                hash *= 1099511628211UL;
            }
            return Path.Combine(Folder, hash.ToString("x16") + ".png");
        }
    }
}
