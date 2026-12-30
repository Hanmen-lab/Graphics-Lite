using System.Collections.Generic;
using Cinemachine;
using HarmonyLib;
using HS2PostProcessing.Core;
using KKAPI.Studio;
using UnityEngine;

namespace HS2PostProcessing.Modules
{
    /// <summary>
    /// How the main camera renders: its rendering path, HDR, background, field of view, clip planes
    /// and culling (Graphics' Settings tab). FOV follows the active game/scene camera and is
    /// written only when edited here. Clip planes can be overridden separately.
    /// </summary>
    internal sealed class CameraRendering : Module
    {
        public enum Path { Game, Forward, Deferred }
        public enum Background { Game, Sky, Color, Depth, Nothing }

        public override string Id => "Camera";
        public override string Name => "Camera";
        public override Tab Tab => Tab.Settings;

        private readonly ChoiceParam<Path> _path;
        private readonly BoolParam _hdr;
        private readonly ChoiceParam<Background> _background;
        private readonly ColorParam _color;
        private readonly BoolParam _clip, _occlusion, _depth, _physical, _dynamicResolution;
        private readonly FloatParam _near, _far, _fov;
        private bool _fovPending, _readingFov;
        private Camera _fovCamera;
        private float _nextCameraWarning;

        /// <summary>
        /// A camera's own values, read the first time this module sees it: when Camera.main comes back
        /// to a camera, this module's values are still on it.
        /// </summary>
        private sealed class GameCamera
        {
            public CameraClearFlags Flags;
            public Color Color;
            public bool Physical, DynamicResolution;
            public bool HasClip;
            public float Near, Far;
        }

        private readonly Dictionary<int, GameCamera> _gameCameras = new Dictionary<int, GameCamera>();
        private Camera _camera;
        private GameCamera _game = new GameCamera();
        private bool _clipSet;

        /// <summary>Whether the background is left to the game, which a skybox then takes over.</summary>
        public bool GameBackground => _background.Value == Background.Game;

        /// <summary>
        /// Puts the background on the sky: a sky picked by hand is meant to be seen, and a colour,
        /// depth or nothing here would hide it. What Graphics' Clear Flags set to Skybox on a pick did.
        /// </summary>
        public void BackgroundToSky()
        {
            _background.Value = Background.Sky;
        }

        /// <summary>
        /// The camera's own state again at the end of the frame. How a camera renders is engine state a
        /// scene load can put back, and it is not the post-processing stack: a rendering path that
        /// changed under the look changes how every light shades - strongest on skin and hair, the
        /// surfaces that stood out here - and HDR changes the whole frame's tone at once. Both survive
        /// switching the stack off, which is exactly what the owner's comparison found, and both depend
        /// on when a scene's own setup lands, which is why only the first load came out wrong.
        /// </summary>
        public override void LateUpdate(RenderContext context)
        {
            Camera camera = context.Camera;
            // Values read into the module since this frame's Update (a scene's look arrives from a
            // coroutine) are applied in the next one, as is a camera not set up yet. Until then a
            // difference is this module's own pending change, not somebody else's write.
            if (camera == null || camera != _camera || Dirty)
                return;
            // Whoever writes the camera may write it every frame: said once a while, put back each time.
            bool say = Time.unscaledTime >= _nextCameraWarning;
            if (_path.Value != Path.Game)
            {
                UnityEngine.RenderingPath want = Resolve(_path.Value, context);
                if (camera.renderingPath != want)
                {
                    if (say)
                    {
                        _nextCameraWarning = Time.unscaledTime + 30f;
                        Plugin.Logger.LogWarning("Camera: the rendering path was " + camera.renderingPath
                            + " at the end of the frame, not the look's " + want + ". Put back; something is writing the camera.");
                    }
                    camera.renderingPath = want;
                }
            }
            if (camera.allowHDR != _hdr.Value)
            {
                if (say)
                {
                    _nextCameraWarning = Time.unscaledTime + 30f;
                    Plugin.Logger.LogWarning("Camera: HDR was " + camera.allowHDR + " at the end of the frame, not the look's "
                        + _hdr.Value + ". Put back.");
                }
                camera.allowHDR = _hdr.Value;
            }
            if (camera.useOcclusionCulling != _occlusion.Value)
                camera.useOcclusionCulling = _occlusion.Value;
        }

        public CameraRendering()
        {
            _path = Add(new ChoiceParam<Path>("RenderingPath", Path.Game,
                new[] { Path.Game, Path.Forward, Path.Deferred }, new[] { "Game", "Forward", "Deferred" },
                label: "Rendering Path",
                tooltip: "Game keeps what the scene set up. Deferred is needed by screen-space effects that read the G-buffer;\nForward allows MSAA and suits scenes with few lights."));
            _hdr = Add(new BoolParam("HDR", true, tooltip: "High dynamic range. Bloom, tonemapping and exposure need it to work properly."));
            _background = Add(new ChoiceParam<Background>("Background", Background.Game,
                new[] { Background.Game, Background.Sky, Background.Color, Background.Depth, Background.Nothing },
                new[] { "Game", "Sky", "Color", "Depth", "Nothing" },
                tooltip: "What the camera shows where there is nothing. Game keeps the scene's own.\nDepth and Nothing leave the previous picture behind, for layered cameras."));
            _color = Add(new ColorParam("BackgroundColor", ColorParam.Rgb(0x202226), label: "Color"))
                .When(() => _background.Value == Background.Color);

            _clip = Add(new BoolParam("ClipPlanes", false, "Set Clip Planes", "Off keeps the game's. A larger near plane gives depth effects (fog, AO, DoF) more precision.")).Under("Clipping");
            _near = Add(new FloatParam("NearClip", 0.1f, 0.01f, 10f, "0.00", "Near", "Nothing closer to the camera than this is drawn.")).When(() => _clip.Value);
            _far = Add(new FloatParam("FarClip", 1000f, 10f, 150000f, "0", "Far", "Nothing farther than this is drawn.")).When(() => _clip.Value);
            _fov = Add(new FloatParam("Fov", 23f, 1f, 179f, "0.0", "Field of View",
                "The active game/scene camera's vertical field of view, in degrees. Editing changes that camera; Graphics presets do not override it.")).Under("Lens");
            // The host owns and saves this value. Mirror excludes stale Fov/SetFov payloads
            // from look resets, serialization and reads while retaining an editable live slider.
            _fov.Mirror = true;
            _fov.Changed += () => { if (!_readingFov) _fovPending = true; };
            _physical = Add(new BoolParam("PhysicalCamera", false, "Physical Camera", "The camera's physical properties (sensor size, lens shift) shape its projection.")).Adv();
            _dynamicResolution = Add(new BoolParam("DynamicResolution", false, "Dynamic Resolution", "Lets the camera render at a scaled resolution when Unity's dynamic resolution is in use.")).Adv();
            _occlusion = Add(new BoolParam("OcclusionCulling", true, "Occlusion Culling", "Skips what is hidden behind baked occluders, on maps that have them.")).Adv();
            _depth = Add(new BoolParam("DepthTexture", false, "Depth Texture", "Always render the camera's depth, for shaders that read it (soft particles, water edges).")).Adv();
        }

        /// <summary>
        /// Studio's camera is a Cinemachine virtual camera whose lens sets the clip planes every frame,
        /// so they are set on its lens (and the state it last computed) as well as on the camera.
        /// </summary>
        private static void SetClip(Camera camera, float near, float far)
        {
            CinemachineBrain brain = camera.GetComponent<CinemachineBrain>();
            var control = brain != null ? brain.ActiveVirtualCamera as Studio.CameraControl : null;
            if (control != null)
            {
                Traverse t = Traverse.Create(control);
                LensSettings lens = t.Field("lensSettings").GetValue<LensSettings>();
                lens.NearClipPlane = near;
                lens.FarClipPlane = far;
                t.Field("lensSettings").SetValue(lens);
                CameraState state = t.Field("cameraState").GetValue<CameraState>();
                state.Lens = lens;
                t.Field("cameraState").SetValue(state);
            }
            camera.nearClipPlane = near;
            camera.farClipPlane = far;
        }

        private void ApplyClip(Camera camera)
        {
            // A VR camera keeps its own near plane, which the eyes need.
            bool on = _clip.Value && camera.stereoEnabled == false;
            if (on)
            {
                if (_clipSet == false)
                {
                    _clipSet = true;
                    if (_game.HasClip == false)
                    {
                        _game.HasClip = true;
                        _game.Near = camera.nearClipPlane;
                        _game.Far = camera.farClipPlane;
                    }
                }
                SetClip(camera, _near.Value, Mathf.Max(_far.Value, _near.Value + 1f));
            }
            else if (_clipSet)
            {
                _clipSet = false;
                SetClip(camera, _game.Near, _game.Far);
            }
        }

        protected override void OnLookReset()
        {
            _fovPending = false;
        }

        private void ReadFov(Camera camera)
        {
            CinemachineBrain brain = camera.GetComponent<CinemachineBrain>();
            var control = brain != null ? brain.ActiveVirtualCamera as Studio.CameraControl : null;
            float value = control != null ? control.fieldOfView : camera.fieldOfView;
            if (Mathf.Approximately(_fov.Value, value))
                return;
            bool dirty = Dirty;
            _readingFov = true;
            try { _fov.Value = value; }
            finally { _readingFov = false; Dirty = dirty; }
        }

        /// <summary>
        /// Studio's camera is a Cinemachine virtual camera with a field of view of its own, set there as
        /// Graphics did. False while, in Studio, the camera has a brain but no Studio virtual camera yet
        /// (early in loading): the brain would put its own field of view back, so it is tried again.
        /// </summary>
        private static bool SetFov(Camera camera, float fov)
        {
            if (camera.stereoEnabled)
                return true;
            CinemachineBrain brain = camera.GetComponent<CinemachineBrain>();
            var control = brain != null ? brain.ActiveVirtualCamera as Studio.CameraControl : null;
            if (control != null)
                control.fieldOfView = fov;
            else
                camera.fieldOfView = fov;
            return control != null || brain == null || StudioAPI.InsideStudio == false;
        }

        public override void Update(RenderContext context)
        {
            // Studio puts its own planes back when it loads a camera; they are set again.
            Camera camera = context.Camera;
            if (_clipSet && camera != null && Mathf.Abs(camera.nearClipPlane - _near.Value) > 0.0001f)
                Dirty = true;
            if (camera == null)
                return;
            if (_fovCamera != camera)
            {
                _fovCamera = camera;
                _fovPending = false;
            }
            if (_fovPending)
                Dirty = true;
            else
                ReadFov(camera);
        }

        private static RenderingPath Resolve(Path path, RenderContext context)
        {
            switch (path)
            {
                case Path.Forward: return RenderingPath.Forward;
                case Path.Deferred: return RenderingPath.DeferredShading;
                default: return context.GameRenderingPath;
            }
        }

        public override void Apply(RenderContext context)
        {
            Camera camera = context.Camera;
            if (camera == null)
                return;
            // Apply runs before Update: discard edits aimed at a camera that was replaced.
            if (_fovCamera != camera)
            {
                _fovCamera = camera;
                _fovPending = false;
                ReadFov(camera);
            }
            if (camera != _camera)
            {
                _camera = camera;
                if (_gameCameras.TryGetValue(camera.GetInstanceID(), out _game) == false)
                {
                    _gameCameras[camera.GetInstanceID()] = _game = new GameCamera
                    {
                        Flags = camera.clearFlags,
                        Color = camera.backgroundColor,
                        Physical = camera.usePhysicalProperties,
                        DynamicResolution = camera.allowDynamicResolution,
                    };
                }
                // Back on a camera whose planes this module had set: they are put back when Clip goes off.
                _clipSet = _game.HasClip;
            }
            ApplyClip(camera);
            if (_fovPending)
                _fovPending = SetFov(camera, _fov.Value) == false;
            // Off leaves the game's.
            camera.usePhysicalProperties = _physical.Value || _game.Physical;
            camera.allowDynamicResolution = _dynamicResolution.Value || _game.DynamicResolution;
            camera.useOcclusionCulling = _occlusion.Value;
            if (_depth.Value)
                camera.depthTextureMode |= DepthTextureMode.Depth;
            camera.renderingPath = Resolve(_path.Value, context);
            camera.allowHDR = _hdr.Value;
            switch (_background.Value)
            {
                case Background.Sky:
                    camera.clearFlags = CameraClearFlags.Skybox;
                    break;
                case Background.Color:
                    camera.clearFlags = CameraClearFlags.SolidColor;
                    camera.backgroundColor = _color.Value;
                    break;
                case Background.Depth:
                    camera.clearFlags = CameraClearFlags.Depth;
                    break;
                case Background.Nothing:
                    camera.clearFlags = CameraClearFlags.Nothing;
                    break;
                default:
                    camera.clearFlags = _game.Flags;
                    camera.backgroundColor = _game.Color;
                    break;
            }
        }
    }

    /// <summary>
    /// Unity's quality and lighting settings Graphics kept with the look: pixel lights, anisotropic
    /// filtering, and how light colours meet intensity. Off leaves the game's.
    /// </summary>
    internal sealed class RenderQuality : Module
    {
        public override string Id => "RenderQuality";
        public override string Name => "Rendering";
        public override Tab Tab => Tab.Settings;

        private readonly FloatParam _pixelLights;
        private readonly ChoiceParam<AnisotropicFiltering> _anisotropic;
        private readonly BoolParam _linear, _temperature;
        private bool _saved, _gameLinear, _gameTemperature;
        private int _gamePixelLights;
        private AnisotropicFiltering _gameAnisotropic;

        public RenderQuality()
        {
            Switch(false);
            _pixelLights = Add(new FloatParam("PixelLightCount", 4f, 0f, 64f, "0", "Pixel Lights",
                "How many lights light each object per pixel in Forward rendering; the rest are cheaper per-vertex. Deferred lights everything per pixel."));
            _anisotropic = Add(new ChoiceParam<AnisotropicFiltering>("Anisotropic", AnisotropicFiltering.Enable,
                new[] { AnisotropicFiltering.Disable, AnisotropicFiltering.Enable, AnisotropicFiltering.ForceEnable }, new[] { "Off", "Per Texture", "Forced" },
                "Anisotropic Textures", "Keeps textures sharp at grazing angles. Forced applies it to every texture."));
            _linear = Add(new BoolParam("LinearLightIntensity", false, "Linear Light Intensity",
                "Light colours are made linear before the intensity multiplies them. Off, a bright coloured light comes out stronger and more saturated.")).Under("Lights");
            _temperature = Add(new BoolParam("LightColorTemperature", false, "Color Temperature", "Lights are tinted by their colour temperature as well as their colour."));
        }

        public override void Apply(RenderContext context)
        {
            if (Enabled.Value == false)
            {
                if (_saved)
                {
                    _saved = false;
                    QualitySettings.pixelLightCount = _gamePixelLights;
                    QualitySettings.anisotropicFiltering = _gameAnisotropic;
                    UnityEngine.Rendering.GraphicsSettings.lightsUseLinearIntensity = _gameLinear;
                    UnityEngine.Rendering.GraphicsSettings.lightsUseColorTemperature = _gameTemperature;
                }
                return;
            }
            if (_saved == false)
            {
                _saved = true;
                _gamePixelLights = QualitySettings.pixelLightCount;
                _gameAnisotropic = QualitySettings.anisotropicFiltering;
                _gameLinear = UnityEngine.Rendering.GraphicsSettings.lightsUseLinearIntensity;
                _gameTemperature = UnityEngine.Rendering.GraphicsSettings.lightsUseColorTemperature;
            }
            QualitySettings.pixelLightCount = Mathf.RoundToInt(_pixelLights.Value);
            QualitySettings.anisotropicFiltering = _anisotropic.Value;
            UnityEngine.Rendering.GraphicsSettings.lightsUseLinearIntensity = _linear.Value;
            UnityEngine.Rendering.GraphicsSettings.lightsUseColorTemperature = _temperature.Value;
            ForceLightPush();
        }

        /// <summary>
        /// Pushes every Studio light's properties again, so Unity takes the linear light intensity into
        /// account for them. The mode travels with a light's own state rather than with the frame: that is
        /// why toggling it does nothing until a light is touched, and why the owner had to edit each light
        /// by hand before the change showed. Studio's own refresh does the same, with _force
        /// (OCILight.SetIntensity(..., true) in its OCILight). Without this, a scene keeps the lights it
        /// pushed before the look set the flag - a first load lit differently from a reload while every
        /// value this plugin holds agrees, and while bypassing its whole stack changes nothing, because
        /// the lights are the engine's, not the stack's.
        /// </summary>
        private static void ForceLightPush()
        {
            var pushed = new System.Collections.Generic.HashSet<int>();
            Studio.Studio studio = Studio.Studio.Instance;
            if (studio != null && studio.dicObjectCtrl != null)
            {
                foreach (object value in studio.dicObjectCtrl.Values)
                {
                    var light = value as Studio.OCILight;
                    if (light == null || light.light == null || light.lightInfo == null)
                        continue;
                    pushed.Add(light.light.GetInstanceID());
                    try
                    {
                        light.SetIntensity(light.lightInfo.intensity, true);
                    }
                    catch (System.Exception)
                    {
                    }
                }
            }
            // Everything else as well: the map's lights, and the ones plugins build for a character - the
            // warm volumetric_char_* lights in the owner's scene come from HooahPlugins. They are not
            // Studio objects, so nothing re-pushed them and they kept the linear mode they were pushed
            // with, which left the character darker and less warm on the first load while the head and
            // hair, lit through other shaders, matched. Writing a light's own values back is what makes
            // Unity read the mode again.
            foreach (UnityEngine.Light light in UnityEngine.Object.FindObjectsOfType<UnityEngine.Light>())
            {
                if (light == null || light.enabled == false || pushed.Contains(light.GetInstanceID()))
                    continue;
                try
                {
                    light.intensity = light.intensity;
                    light.color = light.color;
                    light.bounceIntensity = light.bounceIntensity;
                }
                catch (System.Exception)
                {
                }
            }
        }

        /// <summary>
        /// These four are engine globals, not per-camera state, so anything can write them: another
        /// plugin, the game, a scene load. Two of them decide how every light in the frame is computed,
        /// so a write from outside is the whole picture changing brightness. Each frame, put back what
        /// this module's own values say - a difference is always somebody else's write, because a value
        /// the user sets goes through the parameter itself and so already agrees. This is why it is not
        /// the same as putting the look back: that would take the user's own edits away with it.
        /// </summary>
        public override void Update(RenderContext context)
        {
            if (Enabled.Value == false)
                return;
            if (UnityEngine.Rendering.GraphicsSettings.lightsUseLinearIntensity != _linear.Value)
                UnityEngine.Rendering.GraphicsSettings.lightsUseLinearIntensity = _linear.Value;
            if (UnityEngine.Rendering.GraphicsSettings.lightsUseColorTemperature != _temperature.Value)
                UnityEngine.Rendering.GraphicsSettings.lightsUseColorTemperature = _temperature.Value;
            int lights = Mathf.RoundToInt(_pixelLights.Value);
            if (QualitySettings.pixelLightCount != lights)
                QualitySettings.pixelLightCount = lights;
            if (QualitySettings.anisotropicFiltering != _anisotropic.Value)
                QualitySettings.anisotropicFiltering = _anisotropic.Value;
        }

        /// <summary>
        /// The same two engine globals again at the end of the frame. Update runs early, and the game or
        /// another plugin can write them after it - then theirs is the value that reaches rendering, which
        /// is why a first load and a reload could come out differently while every value the look holds
        /// was identical, and why bypassing this plugin's whole stack did not change it either: the flag
        /// belongs to the engine, not to the stack. Being the last writer is what keeps the scene's own
        /// value in force. The one warning says the effective value was not the look's, once per run of
        /// mismatches, so a load that differs says so in the log instead of only in a screenshot.
        /// </summary>
        public override void LateUpdate(RenderContext context)
        {
            // Not while a change of this module's own is still to be applied (a look read after this
            // frame's Update): writing the flags here would beat Apply to it, and Apply would then
            // remember the look's values as the game's and put those back when switched off.
            if (Enabled.Value == false || Dirty)
                return;
            bool linear = UnityEngine.Rendering.GraphicsSettings.lightsUseLinearIntensity;
            bool temperature = UnityEngine.Rendering.GraphicsSettings.lightsUseColorTemperature;
            if (linear == _linear.Value && temperature == _temperature.Value)
            {
                _reportedLinearFight = false;
                return;
            }
            if (_reportedLinearFight == false)
            {
                _reportedLinearFight = true;
                Plugin.Logger.LogWarning("Rendering: the engine's linear light intensity was " + linear + "/" + temperature
                    + " at the end of the frame, not the look's " + _linear.Value + "/" + _temperature.Value
                    + ". Put back; another plugin is writing it.");
            }
            UnityEngine.Rendering.GraphicsSettings.lightsUseLinearIntensity = _linear.Value;
            UnityEngine.Rendering.GraphicsSettings.lightsUseColorTemperature = _temperature.Value;
            // The flag only reaches the lights when their properties are pushed again.
            ForceLightPush();
        }

        /// <summary>Says the mismatch once per run of them, not once a frame.</summary>
        private bool _reportedLinearFight;

        /// <summary>
        /// Same rule as the ambient in Environment.cs: the game's values are saved when this module
        /// takes over, and a look from another scene must not put that scene's back over this one's -
        /// which is what made a scene come out right only from its second load. lightsUseLinearIntensity
        /// is the whole image's lighting, so a stale pair here is a global brightness and saturation
        /// change, not a subtle one.
        /// </summary>
        protected override void OnLookReset()
        {
            _saved = false;
        }
    }
}
