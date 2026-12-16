using System;
using System.Collections;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HS2PostProcessing.Capture
{
    /// <summary>
    /// Screencap (BepisPlugins' Screenshot Manager) and VideoExport, reached by reflection since
    /// neither is a dependency. Screencap keeps the size, supersampling, alpha and file settings; with
    /// the engine on, its render capture is handed to <see cref="CaptureEngine"/>, and VideoExport's
    /// frames are taken from the engine's target. With the engine off Screencap runs as it is, after a
    /// few frames at the capture's aspect so temporal anti-aliasing has history to blend.
    /// </summary>
    internal static class ScreencapHooks
    {
        private static Type _screencap;
        private static CaptureEngine _engine;
        private static Func<bool> _on;

        public static bool Installed => _screencap != null;

        public static void Install(Harmony harmony, CaptureEngine engine, Func<bool> on)
        {
            _engine = engine;
            _on = on;
            _screencap = AccessTools.TypeByName("Screencap.ScreenshotManager");
            if (_screencap == null)
                return;

            Patch(harmony, _screencap, "TakeRenderScreenshot", nameof(TakeRenderPrefix), nameof(TakeRenderPostfix));
            Patch(harmony, _screencap, "CaptureScreen", nameof(CaptureScreenPrefix), nameof(CaptureScreenPostfix));

            Type video = AccessTools.TypeByName("VideoExport.VideoExport") ?? AccessTools.TypeByName("VideoExport");
            if (video != null)
            {
                Patch(harmony, video, "RecordVideo", null, nameof(RecordVideoPostfix));
                Patch(harmony, video, "StopRecording", null, nameof(StopRecordingPostfix));
            }
        }

        private static void Patch(Harmony harmony, Type type, string method, string prefix, string postfix)
        {
            MethodInfo target = AccessTools.Method(type, method);
            if (target == null)
            {
                Plugin.Logger.LogWarning(type.Name + "." + method + " not found; captures through it are left as they are.");
                return;
            }
            harmony.Patch(target,
                prefix: prefix != null ? new HarmonyMethod(typeof(ScreencapHooks), prefix) : null,
                postfix: postfix != null ? new HarmonyMethod(typeof(ScreencapHooks), postfix) : null);
        }

        // ---- Screencap's settings

        private static T Setting<T>(string name, T fallback)
        {
            PropertyInfo p = _screencap != null ? AccessTools.Property(_screencap, name) : null;
            ConfigEntryBase entry = p != null ? p.GetValue(null, null) as ConfigEntryBase : null;
            if (entry == null)
                return fallback;
            object value = entry.BoxedValue;
            return value is T ? (T)value : (T)Convert.ChangeType(value, typeof(T));
        }

        public static void Size(out int width, out int height, out int supersampling)
        {
            width = Setting("ResolutionX", Screen.width);
            height = Setting("ResolutionY", Screen.height);
            supersampling = Mathf.Max(1, Setting("DownscalingRate", 1));
        }

        /// <summary>A transparent capture: asked for in Screencap, and allowed where Screencap allows it.</summary>
        public static bool AlphaWanted()
        {
            if (_screencap == null || Convert.ToInt32(Setting<object>("CaptureAlphaMode", 0)) == 0)
                return false;
            return KKAPI.Studio.StudioAPI.InsideStudio || SceneManager.GetActiveScene().name == "CharaCustom";
        }

        /// <summary>Screencap's Disable AO: always (0), when supersampling (1), never (2).</summary>
        public static bool DisableAo(int supersampling)
        {
            int rule = Convert.ToInt32(Setting<object>("DisableAO", 2));
            return rule == 0 || rule == 1 && supersampling > 1;
        }

        public static string Filename(out bool jpg, out int quality)
        {
            jpg = Setting("UseJpg", false);
            quality = Setting("JpgQuality", 100);
            MethodInfo unique = _screencap != null ? AccessTools.Method(_screencap, "GetUniqueFilename") : null;
            if (unique != null)
                return (string)unique.Invoke(null, new object[] { "Render", jpg });
            return System.IO.Path.Combine(BepInEx.Paths.GameRootPath, "UserData/cap/" + DateTime.Now.ToString("yyyy-MM-dd-HH-mm-ss") + (jpg ? ".jpg" : ".png"));
        }

        /// <summary>Screencap's events for plugins that hide or change things during a capture.</summary>
        public static void Fire(bool pre)
        {
            MethodInfo fire = _screencap != null ? AccessTools.Method(_screencap, pre ? "FirePreCapture" : "FirePostCapture") : null;
            fire?.Invoke(null, null);
        }

        public static void ToggleWindow()
        {
            UnityEngine.Object manager = _screencap != null ? UnityEngine.Object.FindObjectOfType(_screencap) : null;
            if (manager == null)
                return;
            Traverse show = Traverse.Create(manager).Field("_uiShow");
            show.SetValue(!show.GetValue<bool>());
        }

        // ---- Patches

        private static bool TakeRenderPrefix(bool in3D, ref IEnumerator __result)
        {
            // The engine makes one flat picture; Screencap's 3D shots stay its own.
            if (_on() == false || in3D)
                return true;
            __result = _engine.Still();
            return false;
        }

        private static void TakeRenderPostfix(bool in3D, ref IEnumerator __result)
        {
            if ((_on() == false || in3D) && __result != null)
                __result = Vanilla(__result);
        }

        private static IEnumerator Vanilla(IEnumerator capture)
        {
            Camera camera = Plugin.Instance.Context.Camera;
            int width, height, supersampling;
            Size(out width, out height, out supersampling);
            if (camera != null)
                camera.aspect = (float)width / height;
            // The aspect goes back also when Screencap's own capture fails part way.
            try
            {
                for (int i = 0; i < 16; ++i)
                    yield return null;
                while (capture.MoveNext())
                    yield return capture.Current;
            }
            finally
            {
                if (camera != null)
                    camera.ResetAspect();
            }
        }

        private static bool CaptureScreenPrefix(int width, int height, bool alpha, ref RenderTexture __result)
        {
            if (_on() && _engine.Recording)
            {
                RenderTexture rt = RenderTexture.GetTemporary(width, height, 32, alpha ? RenderTextureFormat.ARGB32 : RenderTextureFormat.Default);
                _engine.VideoFrame(rt);
                __result = rt;
                return false;
            }
            Camera camera = Plugin.Instance.Context.Camera;
            if (camera != null)
                camera.aspect = (float)width / height;
            return true;
        }

        private static void CaptureScreenPostfix()
        {
            if (_engine.Recording)
                return;
            Camera camera = Plugin.Instance.Context.Camera;
            if (camera != null)
                camera.ResetAspect();
        }

        private static void RecordVideoPostfix()
        {
            if (_on())
                _engine.BeginVideo();
        }

        private static void StopRecordingPostfix()
        {
            _engine.EndVideo();
        }
    }
}
