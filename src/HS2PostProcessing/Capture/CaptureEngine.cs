using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HS2PostProcessing.Core;
using HS2PostProcessing.Effects.CTAA;
using HS2PostProcessing.Modules;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace HS2PostProcessing.Capture
{
    /// <summary>
    /// Graphics' screenshot engine (its TemporalScreenshotTool). The main camera renders the capture
    /// itself, into a target of the capture's size, for as many frames as the anti-aliasing needs to
    /// build the picture; then the last frame is downsampled, read back and written where Screencap
    /// would have written it.
    ///
    /// For the length of a capture every module raises its own quality (<see cref="Module.Capture"/>),
    /// and all of it is put back when the capture ends - finished, failed or cancelled.
    /// </summary>
    internal sealed class CaptureEngine : MonoBehaviour
    {
        private Plugin _plugin;
        private Modules.Screenshot _settings;
        private readonly LoadingOverlay _overlay = new LoadingOverlay();
        private ComputeShader _copy;
        private Shader _maskShader;

        private bool _running;
        private CaptureScope _scope;
        private Camera _camera;
        private RenderTexture _target, _previousTarget;
        private Rect _previousRect = new Rect(0f, 0f, 1f, 1f);
        private int _cascades = -1;
        private readonly List<KeyValuePair<Light, int>> _shadowSizes = new List<KeyValuePair<Light, int>>();
        private int _warmupCascades = -1;
        private readonly List<KeyValuePair<Light, int>> _warmupShadowSizes = new List<KeyValuePair<Light, int>>();
        private bool _axis, _axisHidden;

        public bool Recording { get; private set; }

        /// <summary>
        /// Whether the engine is rendering into its own capture target right now. Its captures hold
        /// that target for as many frames as the temporal modes need (see <see cref="Still"/> and
        /// <see cref="BeginVideo"/>), so the layer must leave FSR3 on for them instead of falling back
        /// to SMAA - without this nothing the plugin renders could ever be captured with FSR3.
        /// </summary>
        public static bool CaptureTarget { get; private set; }

        /// <summary>
        /// True during a still's warmup frames, which only build the temporal anti-aliasing's history:
        /// the stack stops right after the AA point then (PostProcessLayer.Render) and only the frame
        /// that is saved runs it whole. In Graphics 2.9 FSR3 and CTAA were image effects after the
        /// whole stack, so every warmup frame had to render all of it; here FSR3 runs where TAA would
        /// and CTAA first before the stack, so what comes after them is wasted until the last frame.
        /// </summary>
        public static bool WarmupFastPath { get; private set; }

        /// <summary>Frames the stack actually cut short this capture (PostProcessLayer counts them), for the log.</summary>
        public static int FastFrames { get; set; }

        /// <summary>The fewest warmup frames an adaptive warmup renders: half of CTAA's 16-entry jitter table, one cycle of FSR3's at native size.</summary>
        private const int MinAdaptiveFrames = 8;

        /// <summary>How often an adaptive warmup samples the picture: each sample costs about a third of a frame at 8K.</summary>
        private const int SampleEvery = 4;

        public void Init(Plugin plugin, Modules.Screenshot settings)
        {
            _plugin = plugin;
            _settings = settings;
        }

        private T Find<T>() where T : Module
        {
            return _plugin.Modules.OfType<T>().FirstOrDefault();
        }

        // ---- A still

        public IEnumerator Still()
        {
            if (_running || Recording)
                yield break;
            Camera camera = _plugin.Context.Camera;
            if (camera == null)
                yield break;
            if (LoadShaders() == false)
            {
                Plugin.Logger.LogError("The screenshot engine's shaders are missing; take the shot with the engine off.");
                yield break;
            }

            _running = true;
            ScreencapHooks.Fire(true);
            _overlay.Show();
            int width, height, supersampling;
            bool alpha = ScreencapHooks.AlphaWanted();
            RenderTexture mask = null;
            try
            {
                Begin(camera, false, out width, out height, out supersampling);

                // The modules take their capture values in the next frame's update.
                yield return null;
                SetTarget(width * supersampling, height * supersampling);
                // CTAA's accumulation is sized for the camera's target, which has just changed: start it
                // clean rather than blending the first captured frame into what the viewport left behind.
                ResetCtaa();

                int frames = Mathf.Max(_scope.Temporal ? Mathf.RoundToInt(_settings.Warmup.Value) : 1, _scope.SettleFrames);
                // Each yield below lets one frame render; the one saved is rendered after the loop, before
                // the end of frame waited for, so the fast path is dropped just before it.
                WarmupFastPath = _settings.FastWarmup.Value;
                FastFrames = 0;
                // The warmup's frames only build the anti-aliasing's history, so all but the last few
                // render with the cheapest shadows (no cascades, 256 maps). The capture's shadows - the
                // overrides' where they apply - return for the tail frames the history is taken from,
                // or the shot blends the cheap ones in (ghosting).
                int tail = _settings.CheapWarmupShadows.Value && frames > 1
                    ? Mathf.Clamp(Mathf.RoundToInt(_settings.WarmupFullFrames.Value), 1, frames - 1) : 0;
                if (tail > 0)
                    CheapenWarmupShadows();
                int restoreAt = frames - tail, stopAt = frames, cheap = 0;
                bool tailing = false;
                // Adaptive: from the frames the modules need to settle (probes) and a floor under the
                // jitter cycle, the shot is taken once the picture stops changing; Warmup Frames stays
                // the most it waits.
                int least = Mathf.Max(MinAdaptiveFrames, _scope.SettleFrames);
                WarmupConvergence convergence = _settings.AdaptiveWarmup.Value && _scope.Temporal && frames > least
                    ? new WarmupConvergence(_settings.AdaptiveThreshold.Value) : null;
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var laps = new List<long>(frames + 1);
                long lap = 0;
                int rendered = 0;
                for (int i = 0; i < frames; ++i)
                {
                    if (i == restoreAt)
                    {
                        RestoreWarmupShadows();
                        cheap = i;
                    }
                    _overlay.Progress(i + 1, frames, "Warmup");
                    yield return null;
                    HoldTarget();
                    laps.Add(clock.ElapsedMilliseconds - lap);
                    lap = clock.ElapsedMilliseconds;
                    rendered = i + 1;
                    if (tailing)
                    {
                        if (rendered >= stopAt)
                            break;
                        continue;
                    }
                    if (convergence == null)
                        continue;
                    // The first sample is a baseline one interval before the least frames, so the first
                    // comparison lands on them; a readback arrives a couple of frames after its sample.
                    int first = least - SampleEvery;
                    // The frame before this point has been drawn into the target: sample it.
                    if (rendered >= first && (rendered - first) % SampleEvery == 0)
                        convergence.Sample(_target, rendered);
                    if (rendered >= least && convergence.Settled)
                    {
                        if (rendered >= restoreAt)
                            break;
                        // Settled before the full-quality tail: put the shadows back now and render the
                        // tail from here, so the history the shot blends has the shadows settled in it.
                        RestoreWarmupShadows();
                        cheap = rendered;
                        stopAt = rendered + tail;
                        tailing = true;
                    }
                }
                WarmupFastPath = false;
                yield return new WaitForEndOfFrame();
                clock.Stop();
                long last = clock.ElapsedMilliseconds - lap;
                // The frames include the saved one; a capture's cost is what Fast Warmup is judged by.
                Plugin.Logger.LogInfo("Capture: " + rendered + (convergence != null ? " of " + frames : "") + " warmup frames at "
                    + _target.width + "x" + _target.height + " in " + clock.ElapsedMilliseconds + " ms ("
                    + (clock.ElapsedMilliseconds / (float)(rendered + 1)).ToString("0.0")                    + " ms a frame), Fast Warmup "
                    + (_settings.FastWarmup.Value ? "on (" + FastFrames + " frames cut short)" : "off")
                    + (tail > 0 ? ", shadows cheap for " + cheap + " frames" : "")
                    + ", first frame " + (laps.Count > 0 ? laps[0] : 0) + " ms, warmup frames " + Median(laps, 1) + " ms (median), saved frame " + last + " ms"
                    + (convergence != null
                        ? ", adaptive " + (convergence.Settled ? "settled" : "did not settle") + " (last change "
                            + convergence.LastChange.ToString("0.00000") + " against " + _settings.AdaptiveThreshold.Value.ToString("0.00000")
                            + ", " + convergence.Samples + " comparisons)"
                        : "") + ".");
                Plugin.Logger.LogInfo("Capture: frame times (ms) " + string.Join(" ", laps.Select(l => l.ToString()).ToArray()) + " | saved " + last
                    + (convergence != null ? " | sampled every " + SampleEvery + " from frame " + (least - SampleEvery) : "") + ".");

                Sound();
                if (alpha)
                    mask = RenderMask(camera, width, height);
                Save(Downsample(_target, width, height), mask);
            }
            finally
            {
                End();
                _overlay.Hide();
                ScreencapHooks.Fire(false);
                _running = false;
            }
        }

        /// <summary>Screencap's size and supersampling, and every module's capture values for it.</summary>
        private void Begin(Camera camera, bool video, out int width, out int height, out int supersampling)
        {
            _camera = camera;
            // FSR3 keeps the camera's viewport shrunk between its calls; take its own rect back first,
            // so what is read here (and put back at the end) is the camera's, and what FSR3 records
            // during the capture is the capture's full rect.
            if (_plugin.Context != null && _plugin.Context.Layer != null)
                _plugin.Context.Layer.ReleaseViewport();
            _previousTarget = camera.targetTexture;
            _previousRect = camera.rect;
            ScreencapHooks.Size(out width, out height, out supersampling);
            CaptureQuality quality = _settings.Quality();
            AntiAliasing aa = Find<AntiAliasing>();
            // Anti-aliasing that asks to supersample the capture cannot do it from inside the stack (the
            // camera's size is not its to change), so its request is honoured here: twice the picture,
            // and the pass resolves at that size. Screencap's own Downscaling Rate is a floor, never
            // lowered - a mode asking for 4x is not something this engine does.
            if (aa != null && aa.CtaaSupersamples(quality))
                supersampling = Mathf.Max(supersampling, 2);
            // FSR3 is not supersampled: a capture already runs it at NativeAA, at the picture's full size,
            // and Screencap's upsampling on top multiplies that render (an 8K shot at 2x is 15360x8640) -
            // far past what video memory holds, so the capture crawls. Graphics 2.9 ignored the ratio under
            // FSR3 as well.
            else if (aa != null && aa.Fsr3 && supersampling > 1)
            {
                Plugin.Logger.LogInfo("Capture: Screencap upsampling " + supersampling + "x ignored with FSR3 (it renders the picture at full size).");
                supersampling = 1;
            }

            _scope = new CaptureScope(quality, video, width * supersampling, height * supersampling, Screen.width, ScreencapHooks.DisableAo(supersampling));
            foreach (Module m in _plugin.Modules)
            {
                try
                {
                    m.Capture(_scope);
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogWarning(m.Name + " could not prepare the capture: " + e.Message);
                }
            }
            ShadowOverrides();
            HideAxis(true);
        }

        private void SetTarget(int width, int height)
        {
            _target = new RenderTexture(width, height, 32, GraphicsFormat.R16G16B16A16_UNorm) { name = "HS2PostProcessing Capture" };
            _target.Create();
            _camera.targetTexture = _target;
            // The whole target: a camera docked into a smaller viewport (Timeline's) keeps its rect, and
            // would draw the capture into that part of the target only - a 16:9 shot squeezed into the
            // dock's shape. ViewportOutput stands aside during a capture, so this is the engine's to do.
            _camera.rect = new Rect(0f, 0f, 1f, 1f);
            _camera.aspect = (float)width / height;
            CaptureTarget = true;
            // The stack renders at the capture's size, so CTAA's accumulation and resolve run there too,
            // and on the screenshot tab that is what its Supersampling switch asked the engine for (as
            // Graphics' switch put the component into a CINA mode). The pass is told, so it can say so.
            Ctaa.Supersampling = _scope != null && _scope.Width * _scope.Height > width * height;
            // Said once per capture, because nothing visible says it: the camera renders into a bigger
            // target and the viewport does not move (unlike FSR3, which shrinks it), so the size and the
            // pass's own view of it are the only way to tell what a capture actually did.
            Plugin.Logger.LogDebug("Capture: camera renders " + width + "x" + height
                + ", picture " + (_scope != null ? _scope.Width / Mathf.Max(1, width) : 1) + "x"
                + ", CTAA supersampling " + Ctaa.Supersampling + ".");
        }

        /// <summary>
        /// The capture's rect and aspect again, every warmup frame. Something outside the plugin (a
        /// docked Timeline viewport) puts the camera's docked rect back in its Update; under FSR3 the
        /// layer then records that rect as the viewport in LateUpdate and renders the shot into it,
        /// squeezed. A coroutine resumes after every Update and before LateUpdate, so this is the
        /// last word before FSR3 reads it.
        /// </summary>
        private void HoldTarget()
        {
            if (_camera == null || _target == null || _camera.targetTexture != _target)
                return;
            if (_camera.rect != new Rect(0f, 0f, 1f, 1f))
                _camera.rect = new Rect(0f, 0f, 1f, 1f);
            _camera.aspect = (float)_target.width / _target.height;
        }

        /// <summary>The median of the laps from <paramref name="from"/> on: a warmup frame's cost, without the first frame's setup.</summary>
        private static long Median(List<long> laps, int from)
        {
            if (laps.Count <= from)
                return laps.Count > 0 ? laps[laps.Count - 1] : 0;
            List<long> rest = laps.GetRange(from, laps.Count - from);
            rest.Sort();
            return rest[rest.Count / 2];
        }

        private void End()
        {
            WarmupFastPath = false;
            CaptureTarget = false;
            Ctaa.Supersampling = false;
            if (_camera != null)
            {
                _camera.targetTexture = _previousTarget;
                _camera.rect = _previousRect;
                _camera.ResetAspect();
            }
            if (_target != null)
            {
                _target.Release();
                Destroy(_target);
                _target = null;
            }
            HideAxis(false);
            // A capture cut short mid-warmup still holds the cheap shadows: back to the capture's
            // values first, then RestoreShadows puts the scene's own over them.
            RestoreWarmupShadows();
            RestoreShadows();
            if (_scope != null)
            {
                try
                {
                    _scope.Restore();
                }
                finally
                {
                    _scope = null;
                }
            }
            ResetCtaa();
        }

        // ---- VideoExport

        public void BeginVideo()
        {
            if (_running || Recording)
                return;
            Camera camera = _plugin.Context.Camera;
            if (camera == null)
                return;
            int width, height, supersampling;
            Begin(camera, true, out width, out height, out supersampling);
            SetTarget(width * supersampling, height * supersampling);
            if (_target.IsCreated() == false)
            {
                Plugin.Logger.LogError("Could not make a " + _target.width + "x" + _target.height + " target for the recording.");
                End();
                return;
            }
            Recording = true;
            ResetCtaa();
        }

        /// <summary>
        /// One recorded frame into <paramref name="destination"/>. The pass accumulates with the frames
        /// the camera renders, so what is recorded is the last resolved picture.
        ///
        /// The history is NOT dropped between recorded frames: recording rarely renders more frames
        /// between captures than CTAA's stability (VideoCtaaSubPasses, which the capture sets), so a
        /// reset left every recorded frame un-accumulated - a raw jittered picture - and effects that
        /// read CTAA's output flickered on every frame (Beautify Bloom's threshold). Ghosting is kept
        /// in check by that lowered stability instead, which is what it was set for.
        /// </summary>
        public void VideoFrame(RenderTexture destination)
        {
            if (Recording == false || _target == null)
                return;
            UnityEngine.Graphics.Blit(_target, destination);
        }

        public void EndVideo()
        {
            if (Recording == false)
                return;
            Recording = false;
            End();
        }

        private void ResetCtaa()
        {
            AntiAliasing aa = Find<AntiAliasing>();
            Ctaa ctaa = aa != null ? aa.Ctaa : null;
            if (ctaa != null)
                ctaa.ResetHistory();
        }

        // ---- Shadows and the Studio gizmo

        private void ShadowOverrides()
        {
            int cascades = (int)_settings.ShadowCascades.Value;
            if (cascades >= 0)
            {
                // Through the Shadow Quality module when it is on, or it puts its own count back.
                Modules.ShadowQuality quality = Find<Modules.ShadowQuality>();
                if (quality == null || quality.CaptureCascades(_scope, cascades) == false)
                {
                    _cascades = QualitySettings.shadowCascades;
                    QualitySettings.shadowCascades = cascades;
                }
            }
            int size = (int)_settings.ShadowResolution.Value;
            if (size <= 0)
                return;
            foreach (Light light in FindObjectsOfType<Light>())
            {
                if (light.enabled == false)
                    continue;
                ShadowResolutionKeeper keeper = light.GetComponent<ShadowResolutionKeeper>();
                _shadowSizes.Add(new KeyValuePair<Light, int>(light, keeper != null ? keeper.Resolution : light.shadowCustomResolution));
                if (keeper != null)
                    keeper.Resolution = size;
                light.shadowCustomResolution = size;
            }
        }

        /// <summary>
        /// The capture's shadows (the overrides' where they apply, the scene's own otherwise) saved and
        /// dropped to nothing for the warmup: its frames only build the anti-aliasing's history, and the
        /// full shadows return for the tail frames that history is taken from.
        /// </summary>
        private void CheapenWarmupShadows()
        {
            _warmupCascades = QualitySettings.shadowCascades;
            QualitySettings.shadowCascades = 0;
            foreach (Light light in FindObjectsOfType<Light>())
            {
                // A light casting none renders no shadow map, so nothing is saved by touching it.
                if (light.enabled == false || light.shadows == LightShadows.None)
                    continue;
                ShadowResolutionKeeper keeper = light.GetComponent<ShadowResolutionKeeper>();
                _warmupShadowSizes.Add(new KeyValuePair<Light, int>(light, keeper != null ? keeper.Resolution : light.shadowCustomResolution));
                if (keeper != null)
                    keeper.Resolution = 256;
                light.shadowCustomResolution = 256;
            }
        }

        private void RestoreWarmupShadows()
        {
            if (_warmupCascades >= 0)
            {
                QualitySettings.shadowCascades = _warmupCascades;
                _warmupCascades = -1;
            }
            foreach (KeyValuePair<Light, int> pair in _warmupShadowSizes)
            {
                if (pair.Key == null)
                    continue;
                ShadowResolutionKeeper keeper = pair.Key.GetComponent<ShadowResolutionKeeper>();
                if (keeper != null)
                    keeper.Resolution = pair.Value;
                pair.Key.shadowCustomResolution = pair.Value;
            }
            _warmupShadowSizes.Clear();
        }

        private void RestoreShadows()
        {
            if (_cascades >= 0)
            {
                QualitySettings.shadowCascades = _cascades;
                _cascades = -1;
            }
            foreach (KeyValuePair<Light, int> pair in _shadowSizes)
            {
                if (pair.Key == null)
                    continue;
                ShadowResolutionKeeper keeper = pair.Key.GetComponent<ShadowResolutionKeeper>();
                if (keeper != null)
                    keeper.Resolution = pair.Value;
                pair.Key.shadowCustomResolution = pair.Value;
            }
            _shadowSizes.Clear();
        }

        private void HideAxis(bool hide)
        {
            StudioScene scene = KKAPI.Studio.StudioAPI.InsideStudio ? FindObjectOfType<StudioScene>() : null;
            if (scene == null || Studio.Studio.Instance == null)
                return;
            if (hide)
            {
                _axis = Studio.Studio.Instance.workInfo.visibleAxis;
                _axisHidden = true;
                scene.cameraInfo.axis = false;
            }
            else if (_axisHidden)
            {
                // Only what this capture hid: an End after a Begin that failed early has nothing to
                // put back, and would otherwise switch the gizmo off for good.
                _axisHidden = false;
                scene.cameraInfo.axis = _axis;
            }
        }

        // ---- Reading the picture back

        private bool LoadShaders()
        {
            if (_copy == null)
                _copy = Bundles.Load<ComputeShader>("temporalscreen.unity3d", "Assets/temporal screenshot/Resources/RawTextureCopy.compute");
            if (_maskShader == null)
                _maskShader = Bundles.Load<Shader>("temporalscreen.unity3d", "Assets/temporal screenshot/Resources/CharMaskPassReplacement.shader");
            return _copy != null;
        }

        /// <summary>
        /// The supersampled picture down to the capture's size, halving while it is more than twice
        /// as large, so every source pixel counts (one bilinear step from 3x or 4x skips most of them).
        /// </summary>
        private static RenderTexture Downsample(RenderTexture source, int width, int height)
        {
            RenderTexture current = source;
            while (current.width != width || current.height != height)
            {
                int w = current.width > width * 2 ? current.width / 2 : width;
                int h = current.height > height * 2 ? current.height / 2 : height;
                RenderTexture next = RenderTexture.GetTemporary(w, h, 0, current.format);
                UnityEngine.Graphics.Blit(current, next);
                if (current != source)
                    RenderTexture.ReleaseTemporary(current);
                current = next;
            }
            return current;
        }

        /// <summary>
        /// Characters only, white on black, from a camera matching the main one: the alpha of a
        /// transparent shot. Hanmen and NEXT-GEN shaders carry the tag the replacement pass needs.
        /// </summary>
        private RenderTexture RenderMask(Camera main, int width, int height)
        {
            if (_maskShader == null)
                return null;
            int scale = Mathf.Max(1, _target.width / width);
            var target = new RenderTexture(width * scale, height * scale, 24, GraphicsFormat.R8_UNorm)
            {
                antiAliasing = _settings.AlphaMsaa.Value ? 2 : 1,
                name = "HS2PostProcessing Capture Mask",
            };
            target.Create();
            var go = new GameObject("HS2PostProcessing Capture Mask");
            try
            {
                Camera mask = go.AddComponent<Camera>();
                mask.CopyFrom(main);
                mask.enabled = false;
                // The whole target: the main camera's rect can be a docked viewport's again by now.
                mask.rect = new Rect(0f, 0f, 1f, 1f);
                mask.renderingPath = RenderingPath.Forward;
                mask.clearFlags = CameraClearFlags.SolidColor;
                mask.backgroundColor = Color.black;
                mask.cullingMask = 1 << LayerMask.NameToLayer("Chara");
                mask.allowMSAA = _settings.AlphaMsaa.Value;
                mask.allowHDR = false;
                mask.targetTexture = target;
                mask.aspect = (float)target.width / target.height;
                mask.RenderWithShader(_maskShader, "RenderType");
            }
            finally
            {
                Destroy(go);
            }
            RenderTexture resolved = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.R8);
            UnityEngine.Graphics.Blit(target, resolved);
            target.Release();
            Destroy(target);
            return resolved;
        }

        /// <summary>
        /// The picture (and the alpha mask) to a file. Read back as 8-bit sRGB when it can be - the file
        /// is 8-bit either way - which is a quarter of the float path's memory on the GPU and in RAM
        /// (an 8K float buffer is about 530 MB, and the float path holds three copies of that size). The
        /// float path stays for gamma colour space, where the GPU would not convert to sRGB on write.
        /// </summary>
        private void Save(RenderTexture picture, RenderTexture mask)
        {
            if (QualitySettings.activeColorSpace != ColorSpace.Linear || SystemInfo.supportsAsyncGPUReadback == false)
                SaveFloat(picture, mask);
            else
                SaveBytes(picture, mask);
        }

        /// <summary>
        /// The 8-bit path: the GPU converts to sRGB as it writes an sRGB target (what the copy shader did
        /// by hand), both images come back asynchronously, and the mask becomes the alpha on the CPU.
        /// </summary>
        private void SaveBytes(RenderTexture picture, RenderTexture mask)
        {
            bool jpg;
            int quality;
            string file = ScreencapHooks.Filename(out jpg, out quality);
            int width = picture.width, height = picture.height;
            RenderTexture srgb = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            UnityEngine.Graphics.Blit(picture, srgb);
            if (picture != _target)
                RenderTexture.ReleaseTemporary(picture);

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            bool colourReady = false, maskReady = mask == null, failed = false;
            byte[] alpha = null;
            Action finish = () =>
            {
                if (failed || colourReady == false || maskReady == false)
                    return;
                try
                {
                    NativeArray<uint> pixels = texture.GetRawTextureData<uint>();
                    unsafe
                    {
                        uint* p = (uint*)NativeArrayUnsafeUtility.GetUnsafePtr(pixels);
                        int count = pixels.Length;
                        // RGBA32 little-endian: alpha is the top byte.
                        if (alpha != null)
                            for (int i = 0; i < count; ++i)
                                p[i] = (p[i] & 0x00FFFFFFu) | ((uint)alpha[i] << 24);
                        else
                            for (int i = 0; i < count; ++i)
                                p[i] |= 0xFF000000u;
                    }
                    Write(file, jpg ? texture.EncodeToJPG(quality) : texture.EncodeToPNG(), alpha != null);
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogError("Could not save the capture: " + e);
                }
                finally
                {
                    Destroy(texture);
                }
            };
            Action<string> fail = what =>
            {
                if (failed)
                    return;
                failed = true;
                Plugin.Logger.LogError("Could not read the capture's " + what + " back from the GPU.");
                Destroy(texture);
            };

            if (mask != null)
            {
                RenderTexture maskTexture = mask;
                AsyncGPUReadback.Request(maskTexture, 0, TextureFormat.R8, request =>
                {
                    RenderTexture.ReleaseTemporary(maskTexture);
                    try
                    {
                        var data = request.GetData<byte>();
                        if (request.hasError || data.IsCreated == false)
                        {
                            fail("alpha mask");
                            return;
                        }
                        alpha = data.ToArray();
                        maskReady = true;
                        finish();
                    }
                    catch (Exception e)
                    {
                        Plugin.Logger.LogError("Could not save the capture: " + e);
                        fail("alpha mask");
                    }
                });
            }
            AsyncGPUReadback.Request(srgb, 0, TextureFormat.RGBA32, request =>
            {
                RenderTexture.ReleaseTemporary(srgb);
                try
                {
                    var data = request.GetData<byte>();
                    if (request.hasError || data.IsCreated == false || failed)
                    {
                        fail("picture");
                        return;
                    }
                    texture.LoadRawTextureData(data);
                    colourReady = true;
                    finish();
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogError("Could not save the capture: " + e);
                    fail("picture");
                }
            });
        }

        private static void Write(string file, byte[] data, bool transparent)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllBytes(file, data);
            Plugin.Logger.LogMessage("Writing " + (transparent ? "rendered alpha" : "rendered") + " screenshot to " + Shorten(file));
        }

        /// <summary>The float path, as Graphics read a capture back: the copy shader into a float buffer.</summary>
        private void SaveFloat(RenderTexture picture, RenderTexture mask)
        {
            bool jpg;
            int quality;
            string file = ScreencapHooks.Filename(out jpg, out quality);
            int width = picture.width, height = picture.height;

            var buffer = new ComputeBuffer(width * height, sizeof(float) * 4);
            int kernel = _copy.FindKernel(mask != null ? "CSMainWithMask" : "CSMain");
            _copy.SetBuffer(kernel, "Output", buffer);
            _copy.SetTexture(kernel, "Input", picture);
            if (mask != null)
                _copy.SetTexture(kernel, "MaskInput", mask);
            _copy.Dispatch(kernel, (width + 7) / 8, (height + 7) / 8, 1);
            if (picture != _target)
                RenderTexture.ReleaseTemporary(picture);
            if (mask != null)
                RenderTexture.ReleaseTemporary(mask);

            bool transparent = mask != null;
            AsyncGPUReadback.Request(buffer, request =>
            {
                try
                {
                    if (request.hasError)
                    {
                        Plugin.Logger.LogError("Could not read the capture back from the GPU.");
                        return;
                    }
                    // The copy shader's CSMain already wrote an alpha of 1; straight into the texture, no
                    // managed copy of the picture in between.
                    var texture = new Texture2D(width, height, TextureFormat.RGBAFloat, false);
                    texture.LoadRawTextureData(request.GetData<Color>());
                    byte[] data = jpg ? texture.EncodeToJPG(quality) : texture.EncodeToPNG();
                    Destroy(texture);
                    Write(file, data, transparent);
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogError("Could not save the capture: " + e);
                }
                finally
                {
                    buffer.Dispose();
                }
            });
        }

        private static string Shorten(string file)
        {
            string root = BepInEx.Paths.GameRootPath;
            return file.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? file.Substring(root.Length) : file;
        }

        private static void Sound()
        {
            try
            {
#if AI
                Singleton<Manager.Resources>.Instance.SoundPack.Play(AIProject.SoundPack.SystemSE.Photo);
#else
                Illusion.Game.Utils.Sound.Play(Illusion.Game.SystemSE.photo);
#endif
            }
            catch (Exception)
            {
                // No sound outside the game's scenes.
            }
        }
    }
}
