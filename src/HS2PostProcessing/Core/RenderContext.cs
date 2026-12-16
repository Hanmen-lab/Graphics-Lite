using System.Collections.Generic;
using HS2PostProcessing.Rendering;
using UnityEngine;
using GamePostProcessLayer = UnityEngine.Rendering.PostProcessing.PostProcessLayer;

namespace HS2PostProcessing.Core
{
    /// <summary>
    /// The PPv2 3.0.3 stack and the camera it runs on. It owns the one global volume and its profile,
    /// keeps this plugin's PostProcessLayer on <c>Camera.main</c>, and keeps the game's own layer
    /// switched off while it does - which also takes every game PostProcessVolume out of play, since
    /// they only feed the game's layer.
    /// </summary>
    internal sealed class RenderContext
    {
        private readonly PostProcessResources _resources;
        private GamePostProcessLayer _gameLayer;
        private bool _gameLayerWasEnabled;
        private bool _bypassed;
        private ViewportOutput _viewportOutput;
        /// <summary>How often the game's own layer had to be turned off, and when that was last logged.</summary>
        private int _gameLayerTakeovers;
        private float _gameLayerLogAt;

        public PostProcessProfile Profile { get; }
        /// <summary>The PPv2 resources, for a layer on another camera (a reflection's).</summary>
        public PostProcessResources Resources => _resources;
        public Camera Camera { get; private set; }
        /// <summary>This plugin's layer on <see cref="Camera"/>, or null while there is no camera.</summary>
        public PostProcessLayer Layer { get; private set; }

        /// <summary>How the game had set up <see cref="Camera"/> before any module touched it.</summary>
        public RenderingPath GameRenderingPath { get; private set; }
        public bool GameHDR { get; private set; }
        public bool GameMSAA { get; private set; }

        /// <summary>
        /// Depth of field switched off from the toolbar or its hotkey, as Graphics' DoF toggle did: a
        /// switch over the look, not part of it, so neither saved nor changed by loading a scene.
        /// </summary>
        public bool DepthOfFieldOff { get; set; }

        /// <summary>Raised when the stack moves to a new camera, so layer-level settings can be re-applied.</summary>
        public event System.Action CameraChanged;

        public RenderContext(PostProcessResources resources)
        {
            _resources = resources;

            Profile = ScriptableObject.CreateInstance<PostProcessProfile>();
            Profile.name = "HS2PostProcessing Profile";

            var volumeObject = new GameObject("HS2PostProcessing Volume");
            Object.DontDestroyOnLoad(volumeObject);
            volumeObject.layer = VolumeLayer;
            var volume = volumeObject.AddComponent<PostProcessVolume>();
            volume.isGlobal = true;
            volume.priority = 100f;
            volume.weight = 1f;
            volume.sharedProfile = Profile;

            Camera.onPreCull += KeepGameLayerOff;
        }

        /// <summary>
        /// Update turns the game's layer off once a frame, but the game or another plugin can turn it back
        /// on later in the frame (LateUpdate, a coroutine, a screenshot restoring state), and both stacks
        /// would then render. Checked again right before our camera renders.
        /// </summary>
        private void KeepGameLayerOff(Camera camera)
        {
            if (_bypassed || camera != Camera || Camera == null)
                return;
            if (_gameLayer != null && _gameLayer.enabled)
                _gameLayer.enabled = false;
        }

        /// <summary>The settings of one effect in the profile, added on first use.</summary>
        public T Get<T>() where T : PostProcessEffectSettings
        {
            return Profile.TryGetSettings(out T settings) ? settings : Profile.AddSettings<T>();
        }

        /// <summary>
        /// Shows the game's own post-processing instead of this stack, for A/B comparison. Not saved:
        /// the plugin always starts with its own stack.
        /// </summary>
        public bool Bypassed
        {
            get { return _bypassed; }
            set
            {
                if (_bypassed == value)
                    return;
                _bypassed = value;
                if (Layer != null)
                    Layer.enabled = value == false;
                if (_viewportOutput != null)
                    _viewportOutput.enabled = value == false;
                if (_gameLayer != null)
                    _gameLayer.enabled = value && _gameLayerWasEnabled;
            }
        }

        // The game reserves a "PostProcessing" layer for its volumes; Default is the fallback.
        private static int VolumeLayer
        {
            get
            {
                int layer = LayerMask.NameToLayer("PostProcessing");
                return layer >= 0 ? layer : 0;
            }
        }

        /// <summary>Follows Camera.main and keeps the game's layer off. Cheap enough to call every frame.</summary>
        public void Update()
        {
            Camera main = Camera.main;
            if (main != Camera)
            {
                Detach();
                if (main != null)
                    Attach(main);
                CameraChanged?.Invoke();
                return;
            }
            if (Camera == null || _bypassed)
                return;

            // Game code and other plugins switch the game's layer back on (scene loads, the screenshot
            // plugin restoring state), and Graphics destroys and re-adds it to reorder components, so
            // it is looked up again rather than trusted from a cached reference.
            GamePostProcessLayer gameLayer = Camera.GetComponent<GamePostProcessLayer>();
            if (gameLayer != _gameLayer)
            {
                _gameLayer = gameLayer;
                if (gameLayer != null && gameLayer.enabled)
                    _gameLayerWasEnabled = true;
            }
            if (_gameLayer != null && _gameLayer.enabled)
            {
                _gameLayer.enabled = false;
                // Counted and said out loud, because it is the one sign that the game's own stack is
                // still in the fight: once at a scene load means the game turned its layer back on and
                // there were frames where its grading - not this stack's - was what the camera rendered.
                // Steady re-enabling would mean something else owns the camera.
                ++_gameLayerTakeovers;
                if (_gameLayerTakeovers == 1 || Time.unscaledTime >= _gameLayerLogAt)
                {
                    _gameLayerLogAt = Time.unscaledTime + 5f;
                    Plugin.Logger.LogDebug("The game's own post-processing layer was on (" + _gameLayerTakeovers
                        + " time(s) so far); this stack turns it off, so its grading is the one that renders.");
                }
            }
        }

        /// <summary>
        /// Each camera's own path, HDR and MSAA, read the first time it is seen: when Camera.main comes
        /// back to a camera, the modules' values are still on it.
        /// </summary>
        private readonly Dictionary<int, (RenderingPath Path, bool HDR, bool MSAA)> _gameCameras = new Dictionary<int, (RenderingPath, bool, bool)>();

        private void Attach(Camera camera)
        {
            (RenderingPath Path, bool HDR, bool MSAA) game;
            if (_gameCameras.TryGetValue(camera.GetInstanceID(), out game) == false)
                _gameCameras[camera.GetInstanceID()] = game = (camera.renderingPath, camera.allowHDR, camera.allowMSAA);
            GameRenderingPath = game.Path;
            GameHDR = game.HDR;
            GameMSAA = game.MSAA;
            _gameLayer = camera.GetComponent<GamePostProcessLayer>();
            _gameLayerWasEnabled = _gameLayer != null && _gameLayer.enabled;

            Layer = camera.GetComponent<PostProcessLayer>() ?? camera.gameObject.AddComponent<PostProcessLayer>();
            Layer.Init(_resources);
            Layer.volumeTrigger = camera.transform;
            Layer.volumeLayer = 1 << VolumeLayer;
            Layer.stopNaNPropagation = true;
            EffectOrder.Apply(Layer);
            Layer.enabled = _bypassed == false;
            _viewportOutput = camera.GetComponent<ViewportOutput>() ?? camera.gameObject.AddComponent<ViewportOutput>();
            _viewportOutput.enabled = _bypassed == false;
            if (_gameLayer != null)
                _gameLayer.enabled = _bypassed && _gameLayerWasEnabled;

            // Only now: an attach that failed part way is tried again next frame instead of being taken as done.
            Camera = camera;
            Plugin.Logger.LogDebug("Attached PPv2 3.0.3 to camera '" + camera.name + "'.");
        }

        // The old camera is usually destroyed with its scene, but when Camera.main merely moves to
        // another camera the old one keeps rendering, so it gets the game's stack back.
        private void Detach()
        {
            if (_viewportOutput != null)
                _viewportOutput.enabled = false;
            _viewportOutput = null;
            if (Layer != null)
                Layer.enabled = false;
            if (_gameLayer != null)
                _gameLayer.enabled = _gameLayerWasEnabled;
            Layer = null;
            _gameLayer = null;
            Camera = null;
        }
    }
}
