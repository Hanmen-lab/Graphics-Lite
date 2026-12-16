using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using HS2PostProcessing.Modules;
using UnityEngine;

namespace HS2PostProcessing.Capture
{
    /// <summary>
    /// The two small pictures the game takes of itself, taken properly: the thumbnail of a Studio scene
    /// (Studio.GameScreenShot.CreatePngScreen - the picture a saved scene's PNG shows) and the card of a
    /// character in the Maker (CharaCustom.CustomCapture.CreatePng). Graphics patched both
    /// (Shared/Hooks/CreatePngScreenController.cs); this is that, with its sizes and frame counts.
    ///
    /// The game renders the camera once, straight at the picture's size - 320 x 180 for a scene. One
    /// frame at that size is aliased whatever the anti-aliasing is, and a temporal mode has nothing to
    /// build its picture from. Here the camera renders at twice the size the picture will have, as many
    /// times as the anti-aliasing needs, and the result is brought down. The scene's thumbnail can also
    /// be larger than the game's, and the card is the 504 x 704 the game renders before it halves it.
    ///
    /// Both types are looked up by name: neither is in every executable, and a build that renames one
    /// costs a log line, not a broken save. A capture that fails leaves the game's own picture.
    /// </summary>
    internal static class ThumbnailHooks
    {
        /// <summary>Renders of the main camera for one picture, as Graphics had them.</summary>
        private const int SceneFrames = 16;
        private const int CardFrames = 4;

        // The Maker's capture: a 1280 x 720 frame, and the card cut from the middle of it.
        private const int FrameWidth = 1280, FrameHeight = 720;
        private const int CardWidth = 504, CardHeight = 704;

        private static Plugin _plugin;
        private static Screenshot _settings;

        public static void Install(Harmony harmony, Plugin plugin, Screenshot settings)
        {
            _plugin = plugin;
            _settings = settings;
            Patch(harmony, "Studio.GameScreenShot", "CreatePngScreen", nameof(SceneThumbnail), prefix: true);
            Patch(harmony, "CharaCustom.CustomCapture", "CreatePng", nameof(Card), prefix: false);
        }

        private static void Patch(Harmony harmony, string typeName, string method, string ours, bool prefix)
        {
            Type type = AccessTools.TypeByName(typeName);
            if (type == null)
                return; // Studio's in Studio, the Maker's in the main game.
            MethodInfo target = AccessTools.Method(type, method);
            if (target == null)
            {
                Plugin.Logger.LogWarning(typeName + "." + method + " not found; that picture is left to the game.");
                return;
            }
            try
            {
                var patch = new HarmonyMethod(typeof(ThumbnailHooks), ours);
                harmony.Patch(target, prefix: prefix ? patch : null, postfix: prefix ? null : patch);
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning(typeName + "." + method + " could not be patched (" + e.Message + "); that picture is left to the game.");
            }
        }

        /// <summary>Temporal anti-aliasing builds its picture over frames, and so gets more of them.</summary>
        private static int Frames(int frames)
        {
            AntiAliasing aa = _plugin.Modules.OfType<AntiAliasing>().FirstOrDefault();
            return aa != null && aa.Temporal ? Mathf.Max(frames, SceneFrames) : frames;
        }

        // ---- A Studio scene's thumbnail

        private static bool SceneThumbnail(object __instance, ref byte[] __result, int _width, int _height, bool _ARGB, bool _cap)
        {
            int scale = (int)_settings.SceneThumbnail.Value;
            // Only a thumbnail. The same method takes Studio's own screenshot, at the screen's size or
            // a multiple of it, and that one is the game's (or Screencap's) to take.
            if (scale <= 0 || _width >= Screen.width || _height >= Screen.height)
                return true;
            try
            {
                __result = Thumbnail(__instance, _width * scale, _height * scale, _ARGB, _cap);
                return false;
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("The scene's thumbnail was left to the game: " + e.Message);
                return true;
            }
        }

        /// <summary>
        /// The game's CreatePngScreen, with a target twice the picture's size and the main camera
        /// rendered more than once. Everything else is as the game does it: every camera of the
        /// screenshot component in turn, Studio's camera gizmos hidden, the capture mark if asked for.
        /// </summary>
        private static byte[] Thumbnail(object shot, int width, int height, bool argb, bool mark)
        {
            Camera[] cameras = Traverse.Create(shot).Field("renderCam").GetValue<Camera[]>();
            if (cameras == null || cameras.Length == 0)
                throw new InvalidOperationException("the screenshot component has no cameras");
            Behaviour image = mark ? Traverse.Create(shot).Field("imageCap").GetValue<Behaviour>() : null;
            Camera main = _plugin.Context.Camera;
            int frames = Frames(SceneFrames);

            int samples = QualitySettings.antiAliasing == 0 ? 1 : QualitySettings.antiAliasing;
            RenderTexture big = RenderTexture.GetTemporary(width * 2, height * 2, 24, RenderTextureFormat.Default, RenderTextureReadWrite.Default, samples);
            RenderTexture small = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.Default, RenderTextureReadWrite.Default, 1);
            var picture = new Texture2D(width, height, argb ? TextureFormat.ARGB32 : TextureFormat.RGB24, false);
            bool srgb = GL.sRGBWrite;
            try
            {
                if (image != null)
                    image.enabled = true;
                Graphics.SetRenderTarget(big);
                GL.Clear(true, true, Color.black);
                Graphics.SetRenderTarget(null);
                GL.sRGBWrite = true;

                int gizmos = LayerMask.NameToLayer("Studio/Camera");
                foreach (Camera camera in cameras)
                {
                    if (camera == null)
                        continue;
                    int mask = camera.cullingMask;
                    bool enabled = camera.enabled;
                    RenderTexture target = camera.targetTexture;
                    Rect rect = camera.rect;
                    try
                    {
                        if (gizmos >= 0)
                            camera.cullingMask &= ~(1 << gizmos);
                        camera.enabled = true;
                        camera.targetTexture = big;
                        for (int i = camera == main ? frames : 1; i > 0; --i)
                            camera.Render();
                    }
                    finally
                    {
                        camera.targetTexture = target;
                        camera.rect = rect;
                        camera.enabled = enabled;
                        camera.cullingMask = mask;
                    }
                }
                GL.sRGBWrite = srgb;

                // Exactly two to one, so the bilinear copy is the average of each four pixels.
                Graphics.Blit(big, small);
                RenderTexture.active = small;
                picture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                picture.Apply();
                return picture.EncodeToPNG();
            }
            finally
            {
                GL.sRGBWrite = srgb;
                RenderTexture.active = null;
                if (image != null)
                    image.enabled = false;
                RenderTexture.ReleaseTemporary(big);
                RenderTexture.ReleaseTemporary(small);
                UnityEngine.Object.Destroy(picture);
                Resources.UnloadUnusedAssets();
            }
        }

        // ---- A character's card in the Maker

        private static void Card(ref byte[] pngData, Camera _camBG, Camera _camBackFrame, Camera _camMain, Camera _camFrontFrame)
        {
            if (_settings.MakerCard.Value == false || _camMain == null)
                return;
            try
            {
                pngData = RenderCard(_camBG, _camBackFrame, _camMain, _camFrontFrame);
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("The card's picture was left to the game: " + e.Message);
            }
        }

        /// <summary>
        /// The game's CreatePng as Graphics rewrote it: the character's camera into a target twice the
        /// frame's size, brought down into the frame, and the background and the two frames drawn over
        /// it as the game draws them.
        ///
        /// The game switches the camera's HDR off for its capture. That is not done here: this plugin's
        /// stack grades an HDR picture, and skin scattering reaches the picture through the HDR resolve
        /// - with it off the card is not the picture on screen, and skin comes out white.
        /// </summary>
        private static byte[] RenderCard(Camera background, Camera backFrame, Camera main, Camera frontFrame)
        {
            int samples = QualitySettings.antiAliasing == 0 ? 1 : QualitySettings.antiAliasing;
            RenderTexture frame = RenderTexture.GetTemporary(FrameWidth, FrameHeight, 24, RenderTextureFormat.Default, RenderTextureReadWrite.Default, samples);
            RenderTexture big = RenderTexture.GetTemporary(FrameWidth * 2, FrameHeight * 2, 24, RenderTextureFormat.Default, RenderTextureReadWrite.Default, 1);
            var picture = new Texture2D(CardWidth, CardHeight, TextureFormat.RGB24, false, true);
            bool srgb = GL.sRGBWrite;
            try
            {
                GL.sRGBWrite = true;

                RenderTexture target = main.targetTexture;
                try
                {
                    main.targetTexture = big;
                    for (int i = Frames(CardFrames); i > 0; --i)
                        main.Render();
                    Graphics.Blit(big, frame);
                }
                finally
                {
                    main.targetTexture = target;
                }

                if (background != null)
                {
                    bool hdr = background.allowHDR;
                    background.allowHDR = false;
                    background.targetTexture = frame;
                    background.Render();
                    background.targetTexture = null;
                    background.allowHDR = hdr;
                }
                Over(backFrame, frame);
                Over(frontFrame, frame);
                GL.sRGBWrite = srgb;

                RenderTexture.active = frame;
                picture.ReadPixels(new Rect((FrameWidth - CardWidth) / 2f, (FrameHeight - CardHeight) / 2f, CardWidth, CardHeight), 0, 0);
                picture.Apply();
                return picture.EncodeToPNG();
            }
            finally
            {
                GL.sRGBWrite = srgb;
                RenderTexture.active = null;
                RenderTexture.ReleaseTemporary(frame);
                RenderTexture.ReleaseTemporary(big);
                UnityEngine.Object.Destroy(picture);
            }
        }

        private static void Over(Camera camera, RenderTexture frame)
        {
            if (camera == null)
                return;
            camera.targetTexture = frame;
            camera.Render();
            camera.targetTexture = null;
        }
    }
}
