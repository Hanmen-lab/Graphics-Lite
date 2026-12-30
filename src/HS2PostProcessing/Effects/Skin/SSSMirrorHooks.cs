using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace HS2PostProcessing.Effects.Skin
{
    /// <summary>
    /// Adds the screen-space SSS to the reflection cameras the game's own mirror scripts make -
    /// the vanilla MirrorReflection, NiceMirrorReflection and RockyScript.MonPlane - as Graphics did
    /// (its SSSMirrorHooks), so skin seen in a mirror is scattered the same as in the picture rather
    /// than pale. The SkinScattering module drives each instance's values and on/off state through
    /// <see cref="Mirrors"/>.
    /// </summary>
    internal static class SSSMirrorHooks
    {
        private static readonly List<SSS> _mirrors = new List<SSS>();

        /// <summary>The mirror SSS instances made so far. Null entries mean the mirror is gone; callers prune.</summary>
        public static List<SSS> Mirrors => _mirrors;

        public static void Install(Harmony harmony)
        {
            Type nice = null, mon = null;
            try { nice = AccessTools.TypeByName("NiceMirrorReflection"); } catch { }
            try { mon = AccessTools.TypeByName("RockyScript.MonPlane"); } catch { }

            var postfix = new HarmonyMethod(typeof(SSSMirrorHooks), nameof(AddMirror));
            try
            {
                Type mirror = AccessTools.TypeByName("MirrorReflection");
                if (mirror != null)
                    harmony.Patch(AccessTools.Method(mirror, "CreateMirrorObjects"), postfix: postfix);
            }
            catch (Exception e) { Plugin.Logger.LogWarning("SSS mirror hook (MirrorReflection) skipped: " + e.Message); }

            if (nice != null)
                try { harmony.Patch(AccessTools.Method(nice, "CreateMirrorObjects"), postfix: postfix); } catch { }

            if (mon != null)
                try
                {
                    harmony.Patch(AccessTools.Method(mon, "Start"),
                        postfix: new HarmonyMethod(typeof(SSSMirrorHooks), nameof(AddMonPlane)));
                }
                catch { }
        }

        /// <summary>MirrorReflection.CreateMirrorObjects(ref currentCamera, ref reflectionCamera) and its NiceMirror twin.</summary>
        private static void AddMirror(Camera currentCamera, Camera reflectionCamera)
        {
            AddTo(reflectionCamera);
        }

        /// <summary>MonPlane.Start: its reflection camera is the planeCam field.</summary>
        private static void AddMonPlane(object __instance)
        {
            try
            {
                Camera cam = __instance.GetType().GetField("planeCam")?.GetValue(__instance) as Camera;
                AddTo(cam);
            }
            catch { }
        }

        private static void AddTo(Camera camera)
        {
            Register(camera, true);
        }

        /// <summary>Adds a screen-space SSS to a camera the module should drive, unless it already has one.</summary>
        internal static void Register(Camera camera, bool mirror)
        {
            if (camera == null || camera.GetComponent<SSS>() != null)
                return;
            SSS sss = camera.gameObject.AddComponent<SSS>();
            sss.MirrorSSS = mirror;
            sss.enabled = false;   // the module turns it on only while the screen-space engine is active
            _mirrors.Add(sss);
        }
    }
}
