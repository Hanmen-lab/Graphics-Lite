using System.IO;
using System.Reflection;
using UnityEngine;

namespace Knife.DeferredDecals
{
    /// <summary>
    /// The decal shaders and default material, from the bundle embedded here, loaded once. Graphics
    /// loaded the bundle in two places without unloading the first copy, and Unity refuses a second
    /// copy of a loaded bundle.
    /// </summary>
    public static class DecalResources
    {
        private static AssetBundle _bundle;
        private static bool _tried;

        public static T Load<T>(string path) where T : Object
        {
            if (_bundle == null && _tried == false)
            {
                _tried = true;
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("HS2Graphics.decals-resources.unity3d"))
                {
                    if (stream != null)
                    {
                        var bytes = new byte[stream.Length];
                        int read = 0;
                        while (read < bytes.Length)
                        {
                            int n = stream.Read(bytes, read, bytes.Length - read);
                            if (n <= 0)
                                break;
                            read += n;
                        }
                        _bundle = AssetBundle.LoadFromMemory(bytes);
                    }
                }
                if (_bundle == null)
                    Debug.LogError("[HS2Graphics] Could not load the decal resources.");
            }
            return _bundle != null ? _bundle.LoadAsset<T>(path) : null;
        }
    }
}
