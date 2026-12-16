using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace HS2PostProcessing.Core
{
    /// <summary>
    /// Shaders and textures from Graphics' prebuilt asset bundles, embedded under Resources/Graphics.
    /// Their sources are not all available, but a compiled shader does not depend on Graphics' code
    /// or on the game's PPv2, so the bundles are reused as they are and only the C# is new.
    ///
    /// A bundle is loaded on first use and kept, since several effects take more than one asset from
    /// the same bundle. A missing asset is logged once and returns null; the effect then passes the
    /// image through.
    /// </summary>
    internal static class Bundles
    {
        private static readonly Dictionary<string, AssetBundle> _bundles = new Dictionary<string, AssetBundle>();
        private static readonly Dictionary<string, Object> _assets = new Dictionary<string, Object>();

        public static T Load<T>(string bundle, string path, bool required = true) where T : Object
        {
            string key = bundle + "|" + path;
            Object cached;
            // A cached asset someone destroyed (Unity's null) is loaded again rather than handed out dead.
            if (_assets.TryGetValue(key, out cached) && (cached != null || ReferenceEquals(cached, null)))
                return cached as T;

            T asset = null;
            AssetBundle b = Bundle(bundle);
            if (b != null)
                asset = b.LoadAsset<T>(path);
            // Also when the bundle exists but does not hold this asset: our own bundle refusing to load
            // (Unity will not load a second bundle carrying assets another loaded one already has) used
            // to leave nothing to fall back on, and CTAA's whole pass - shaders, materials, and so no
            // resolve at all - silently became a pass-through. The asset may still be reachable by path
            // from whatever bundle is loaded.
            if (asset == null)
                asset = FromLoaded<T>(path);
            if (asset == null && required)
                Plugin.Logger.LogError("Missing " + typeof(T).Name + " '" + path + "' in " + bundle + ".");
            _assets[key] = asset;
            return asset;
        }

        /// <summary>Every asset of a type in a bundle, by name (Graphics' AgX LUTs).</summary>
        public static T[] LoadAll<T>(string bundle) where T : Object
        {
            AssetBundle b = Bundle(bundle);
            return b != null ? b.LoadAllAssets<T>() : new T[0];
        }

        /// <summary>An embedded image (not in a bundle), as a texture.</summary>
        public static Texture2D Image(string file)
        {
            string key = "image|" + file;
            Object cached;
            if (_assets.TryGetValue(key, out cached))
                return cached as Texture2D;
            Texture2D tex = null;
            byte[] bytes = Read(file);
            if (bytes != null)
            {
                tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true) { name = file, hideFlags = HideFlags.HideAndDontSave };
                if (tex.LoadImage(bytes) == false)
                {
                    Object.Destroy(tex);
                    tex = null;
                }
            }
            _assets[key] = tex;
            return tex;
        }

        /// <summary>
        /// An asset by path from any loaded bundle, or null, with the name as a second chance. For a
        /// shader of ours that another plugin also ships - CTAA's two live in both this plugin's bundle
        /// and Graphics' ctaav3.unity3d - because Unity will not load a second bundle carrying assets an
        /// already-loaded one holds: ours then never loads at all, and without this the effect silently
        /// becomes a pass-through of an over-sized frame.
        /// </summary>
        public static T Find<T>(string path) where T : Object
        {
            string key = "find|" + path;
            Object cached;
            // A cached asset someone destroyed (Unity's null) is loaded again rather than handed out dead.
            if (_assets.TryGetValue(key, out cached) && (cached != null || ReferenceEquals(cached, null)))
                return cached as T;

            T asset = FromLoaded<T>(path);
            if (asset == null)
            {
                // Also by name: the same shader can sit at a different path in the other plugin's copy
                // of the bundle, and only its name is the shader's own.
                string name = System.IO.Path.GetFileNameWithoutExtension(path);
                foreach (AssetBundle loaded in AssetBundle.GetAllLoadedAssetBundles())
                {
                    if (loaded == null || loaded.isStreamedSceneAssetBundle)
                        continue;
                    foreach (T candidate in loaded.LoadAllAssets<T>())
                    {
                        if (candidate != null && candidate.name == name)
                        {
                            asset = candidate;
                            break;
                        }
                    }
                    if (asset != null)
                        break;
                }
            }

            _assets[key] = asset;
            return asset;
        }
        /// <summary>
        /// Unity refuses a bundle whose contents another loaded bundle already has (another plugin
        /// shipping the same Graphics bundle); the asset is then taken from that one.
        /// </summary>
        private static T FromLoaded<T>(string path) where T : Object
        {
            foreach (AssetBundle loaded in AssetBundle.GetAllLoadedAssetBundles())
            {
                if (loaded != null && loaded.isStreamedSceneAssetBundle == false && loaded.Contains(path))
                {
                    T asset = loaded.LoadAsset<T>(path);
                    if (asset != null)
                        return asset;
                }
            }
            return null;
        }

        private static readonly List<Object> _preloaded = new List<Object>();

        /// <summary>
        /// The shaders whose keywords must be registered before any scene, loaded at startup.
        ///
        /// Unity has room for 256 shader keywords in all, and a scene's materials can fill it: a
        /// shader loaded after that loses its keywords and runs the wrong variant - the screen-space
        /// SSS lit nothing at all. Graphics loaded these when the
        /// game started, so they won their keywords and a few of a heavy scene's material keywords
        /// lost out instead; measured on the Halloween scene, this list reproduces Graphics' set.
        /// Loading every bundle instead took keywords hair and emission maps need, so it is only these.
        /// </summary>
        private static readonly string[] Early =
        {
            "sss", "profile.unity3d",                                   // screen-space SSS
            "hssss-pass.unity3d", "hssss-deferred.unity3d", "hssss-deferredstandard.unity3d",
            "hanmendeferred.unity3d",
            "volumetrics.unity3d",                                      // volumetric lights' HEIGHT_FOG and NOISE
        };

        public static void PreloadShaders()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            int shaders = 0;
            foreach (string name in Early)
            {
                AssetBundle b = Bundle(name);
                if (b == null)
                    continue;
                foreach (Shader s in b.LoadAllAssets<Shader>())
                {
                    _preloaded.Add(s);
                    ++shaders;
                }
            }
            Plugin.Logger.LogDebug("Preloaded " + shaders + " shaders in " + watch.ElapsedMilliseconds + " ms.");
        }

        /// <summary>Whether the plugin carries a bundle of that name, for the optional ones (vlights2.unity3d).</summary>
        public static bool Exists(string name)
        {
            return _bundles.TryGetValue(name, out AssetBundle loaded) && loaded != null
                || Assembly.GetExecutingAssembly().GetManifestResourceInfo("HS2PostProcessing.Graphics." + name) != null;
        }

        public static AssetBundle Bundle(string name)
        {
            AssetBundle bundle;
            if (_bundles.TryGetValue(name, out bundle))
                return bundle;
            byte[] bytes = Read(name);
            bundle = bytes != null ? AssetBundle.LoadFromMemory(bytes) : null;
            if (bundle == null)
            {
                // Deliberately not remembered: Unity refuses to load a bundle whose assets another
                // loaded bundle already holds, and that other plugin can unload later. Caching the
                // failure made every asset of this bundle unreachable for the rest of the session -
                // which is how CTAA's shaders went missing while the bundle itself was fine.
                Plugin.Logger.LogError("Could not load the " + name + " bundle.");
                return null;
            }
            _bundles[name] = bundle;
            return bundle;
        }

        private static byte[] Read(string file)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("HS2PostProcessing.Graphics." + file))
            {
                if (stream == null)
                    return null;
                var bytes = new byte[stream.Length];
                int read = 0;
                while (read < bytes.Length)
                {
                    int n = stream.Read(bytes, read, bytes.Length - read);
                    if (n <= 0)
                        break;
                    read += n;
                }
                return bytes;
            }
        }
    }
}
