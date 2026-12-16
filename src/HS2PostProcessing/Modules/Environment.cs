using System.Collections.Generic;
using HS2PostProcessing.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HS2PostProcessing.Modules
{
    /// <summary>
    /// The light that fills shadows (RenderSettings' ambient). Off leaves the map's own: switching it
    /// off puts back what the map had when it was switched on.
    /// </summary>
    internal sealed class EnvironmentLighting : Module
    {
        public enum Source { Sky, Gradient, Color }

        public override string Id => "Ambient";
        public override string Name => "Environment Lighting";
        public override Tab Tab => Tab.Environment;
        public override string Sub => "Ambient";

        private readonly ChoiceParam<Source> _source;
        private readonly FloatParam _intensity;
        private readonly ColorParam _sky, _horizon, _ground, _color;
        private readonly BoolParam _disableBakedLighting;
        private readonly Dictionary<Renderer, LightmapIndices> _savedLightmaps = new Dictionary<Renderer, LightmapIndices>();
        private int _lightmappedRendererCount;

        private struct LightmapIndices
        {
            public int Baked;
            public int Realtime;

            public LightmapIndices(int baked, int realtime)
            {
                Baked = baked;
                Realtime = realtime;
            }
        }

        private bool _saved;
        private AmbientMode _gameMode;
        private float _gameIntensity;
        private Color _gameSky, _gameHorizon, _gameGround, _gameColor;

        public EnvironmentLighting()
        {
            Switch(false);
            _source = Add(new ChoiceParam<Source>("Source", Source.Sky, new[] { Source.Sky, Source.Gradient, Source.Color },
                new[] { "Sky", "Gradient", "Color" }, tooltip: "Where the light that fills shadows comes from."));
            _intensity = Add(new FloatParam("Intensity", 1f, 0f, 8f, tooltip: "How strongly the ambient lights. The map sets this too, and sets it differently on a reload, so the look carries its own."));
            _sky = Add(new ColorParam("SkyColor", ColorParam.Rgb(0x8AA8D0), label: "Sky")).When(() => _source.Value == Source.Gradient);
            _horizon = Add(new ColorParam("HorizonColor", ColorParam.Rgb(0xA8A8A0), label: "Horizon")).When(() => _source.Value == Source.Gradient);
            _ground = Add(new ColorParam("GroundColor", ColorParam.Rgb(0x504840), label: "Ground")).When(() => _source.Value == Source.Gradient);
            _color = Add(new ColorParam("Color", ColorParam.Rgb(0x6A6E78))).When(() => _source.Value == Source.Color);
            _disableBakedLighting = Add(new BoolParam("DisableBakedLighting", false, "Disable Baked Lighting",
                "Removes baked and realtime lightmap assignments from every renderer in the loaded scenes, and " +
                "keeps them off while a map's objects are still coming up. Turning this off puts the original " +
                "assignments back. A map changed by hand turns this off by itself: the new map keeps its " +
                "baked lighting. A Studio scene keeps the answer it was saved with."));
            _disableBakedLighting.Changed += () =>
            {
                ApplyBakedLightingOverride();
                // A map's trees are switched on over the frames after it arrives, and each writes its
                // lightmaps as it starts, so a single scan is not enough: repeat it for a moment.
                _watchBakedUntil = _disableBakedLighting.Value ? Time.unscaledTime + 4f : 0f;
            };
        }

        /// <summary>
        /// Where the ambient comes from, writable from outside: picking a skybox is a change of source,
        /// and the Sky module sets it here rather than forcing the mode itself, so that the two agree
        /// instead of writing over each other every frame (see Sky.Show).
        /// </summary>
        public Source AmbientSource
        {
            get { return _source.Value; }
            set { _source.Value = value; }
        }

        public FloatParam Intensity => _intensity;

        /// <summary>
        /// The Intensity of the sky's card (Graphics had it there, with the sky's exposure): the same
        /// value as this module's. With this module off the value would do nothing, so moving it there
        /// switches this on, lit by the sky.
        /// </summary>
        public void SetFromSky(float intensity)
        {
            if (Enabled.Value == false)
            {
                _source.Value = Source.Sky;
                Enabled.Value = true;
            }
            _intensity.Value = intensity;
        }

        public override void Apply(RenderContext context)
        {
            if (Enabled.Value == false)
            {
                Restore();
                Report("off");
                return;
            }
            if (_saved == false)
            {
                _saved = true;
                _gameMode = RenderSettings.ambientMode;
                _gameIntensity = RenderSettings.ambientIntensity;
                _gameSky = RenderSettings.ambientSkyColor;
                _gameHorizon = RenderSettings.ambientEquatorColor;
                _gameGround = RenderSettings.ambientGroundColor;
                _gameColor = RenderSettings.ambientLight;
            }
            RenderSettings.ambientIntensity = _intensity.Value;
            switch (_source.Value)
            {
                case Source.Sky:
                    RenderSettings.ambientMode = AmbientMode.Skybox;
                    break;
                case Source.Gradient:
                    RenderSettings.ambientMode = AmbientMode.Trilight;
                    RenderSettings.ambientEquatorColor = _horizon.Value;
                    RenderSettings.ambientGroundColor = _ground.Value;
                    RenderSettings.ambientSkyColor = _sky.Value;
                    break;
                default:
                    RenderSettings.ambientMode = AmbientMode.Flat;
                    RenderSettings.ambientLight = _color.Value;
                    break;
            }
            Report(_source.Value.ToString());
        }

        /// <summary>
        /// What the ambient is in force - a look read applies this, and that is where a scene's own
        /// ambient can be lost: the log then shows whether this module or the map owns it. Only the
        /// changes are said, because the look is now held on top once a second for the whole of a load.
        /// </summary>
        private static void Report(string by)
        {
            string line = by + " " + RenderSettings.ambientMode
                + " sky " + ColorParam.Hex(RenderSettings.ambientSkyColor)
                + " horizon " + ColorParam.Hex(RenderSettings.ambientEquatorColor)
                + " ground " + ColorParam.Hex(RenderSettings.ambientGroundColor)
                + " flat " + ColorParam.Hex(RenderSettings.ambientLight);
            if (line == _reported)
                return;
            // A colour drag changes this every frame, so at most one line a second: every state the
            // ambient settles on is still recorded, and the log stays readable.
            if (Time.unscaledTime - _reportedAt < 1f)
                return;
            _reported = line;
            _reportedAt = Time.unscaledTime;
            Plugin.Logger.LogDebug("Ambient: " + line);
        }

        /// <summary>When the ambient was last reported, so a colour drag does not fill the log.</summary>
        private static float _reportedAt;

        /// <summary>The ambient as last reported, so a steady state says nothing.</summary>
        private static string _reported;

        /// <summary>
        /// The ambient is a RenderSettings global and the map writes it as it loads, so the scene's own
        /// values are put back every frame. A difference is always somebody else's write: a value the
        /// user sets goes through the parameter and already agrees. That is why this is not the same as
        /// putting the look back, which would take their edits with it.
        /// </summary>
        public override void Update(RenderContext context)
        {
            // The baked-lighting watch runs whatever this module's switch says: the setting is its own
            // thing, and a map that is still arriving writes its lightmaps over several frames.
            if (_disableBakedLighting.Value && Time.unscaledTime < _watchBakedUntil && Time.unscaledTime >= _nextBakedScan)
            {
                _nextBakedScan = Time.unscaledTime + 0.5f;
                ApplyBakedLightingOverride();
            }
            if (Enabled.Value == false)
                return;
            AmbientMode mode = _source.Value == Source.Sky ? AmbientMode.Skybox
                : _source.Value == Source.Gradient ? AmbientMode.Trilight : AmbientMode.Flat;
            bool same = RenderSettings.ambientMode == mode
                && Mathf.Approximately(RenderSettings.ambientIntensity, _intensity.Value)
                && (mode != AmbientMode.Trilight
                    || (RenderSettings.ambientSkyColor == _sky.Value && RenderSettings.ambientEquatorColor == _horizon.Value
                        && RenderSettings.ambientGroundColor == _ground.Value))
                && (mode != AmbientMode.Flat || RenderSettings.ambientLight == _color.Value);
            if (same == false)
                Apply(context);
        }

        /// <summary>
        /// Rechecks loaded scenes after their renderers have been added or configured. While the
        /// setting is on it also arms the repeat for a moment, because a map's trees are switched on
        /// over the frames after it arrives rather than all at once.
        /// </summary>
        public void RefreshBakedLighting()
        {
            ApplyBakedLightingOverride();
            if (_disableBakedLighting.Value)
                _watchBakedUntil = Time.unscaledTime + 4f;
        }

        /// <summary>
        /// A new map brings its own baked lighting. "Disable Baked Lighting" is a temporary thing done
        /// to the map that was up when it was switched on, so a map change puts it back off by itself:
        /// the new map's assignments are left exactly as the game wrote them, and what was saved of the
        /// old map goes with it - its renderers were unloaded with its scene, so there is nothing of
        /// that map's to put back. Called before anything else is re-applied, so the new map's own
        /// assignments are never taken off in the first place.
        ///
        /// A map that arrives with a Studio scene is not this case: that scene saved an answer to this
        /// setting, and its look decides - see Plugin.HoldSceneBakedLighting.
        /// </summary>
        public void BakedLightingOffForNewMap()
        {
            if (_disableBakedLighting.Value == false)
                return;
            // Through the parameter, so the saved assignments are restored and the list emptied.
            _disableBakedLighting.Value = false;
            Plugin.Logger.LogDebug("Baked lighting: switched back off, the new map keeps its own.");
        }

        /// <summary>
        /// The game has put its lightmap assignments back on one object tree while the setting is on:
        /// a map's own LightmapPrefab writes them when its objects start. Taken off again here, at once,
        /// for the tree that was written rather than for every scene (see Core/LightmapHooks.cs). This
        /// is what keeps the setting holding on the map it was switched on for.
        /// </summary>
        public void ClearBakedLighting(GameObject root)
        {
            if (_disableBakedLighting.Value == false || root == null)
                return;
            ClearRoot(root, LightmapCount());
        }

        /// <summary>Until when, and at what time next, the baked-lighting scan repeats.</summary>
        private float _watchBakedUntil, _nextBakedScan;

        public override string Notice(RenderContext context)
        {
            if (_disableBakedLighting.Value == false)
                return null;
            return _lightmappedRendererCount == 0
                ? "No baked or realtime lightmaps are assigned to renderers in the loaded scenes."
                : "Lightmaps disabled on " + _lightmappedRendererCount + " renderers.";
        }

        private void ApplyBakedLightingOverride()
        {
            int lightmapCount = LightmapCount();
            _lightmappedRendererCount = 0;

            for (int s = 0; s < SceneManager.sceneCount; ++s)
            {
                Scene scene = SceneManager.GetSceneAt(s);
                if (scene.isLoaded == false)
                    continue;
                foreach (GameObject root in scene.GetRootGameObjects())
                    ClearRoot(root, lightmapCount);
            }

            if (_disableBakedLighting.Value == false)
                RestoreBakedLighting();
            else
                RemoveDestroyedRenderers();
        }

        /// <summary>How many lightmaps are loaded - the active scene's, which is the map's.</summary>
        private static int LightmapCount()
        {
            LightmapData[] lightmaps = LightmapSettings.lightmaps;
            return lightmaps != null ? lightmaps.Length : 0;
        }

        /// <summary>
        /// One object tree. That is the size a map's LightmapPrefab writes at, so the same walk serves
        /// a single tree after the game has written it and a whole scene after a load.
        /// </summary>
        private void ClearRoot(GameObject root, int lightmapCount)
        {
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null)
                    continue;

                int baked = renderer.lightmapIndex;
                int realtime = renderer.realtimeLightmapIndex;
                bool hasBaked = baked >= 0;
                bool hasRealtime = realtime >= 0;
                LightmapIndices saved;
                bool tracked = _savedLightmaps.TryGetValue(renderer, out saved);
                if ((hasBaked && baked < lightmapCount) || (hasRealtime && realtime < lightmapCount)
                    || (tracked && ((saved.Baked >= 0 && saved.Baked < lightmapCount)
                        || (saved.Realtime >= 0 && saved.Realtime < lightmapCount))))
                    ++_lightmappedRendererCount;

                if (_disableBakedLighting.Value == false)
                    continue;

                if (tracked)
                {
                    // If the game assigned a new map while the override was active, keep that
                    // assignment as the value to restore rather than leaving it enabled.
                    if (hasBaked)
                        saved.Baked = baked;
                    if (hasRealtime)
                        saved.Realtime = realtime;
                    _savedLightmaps[renderer] = saved;
                }
                else if (hasBaked || hasRealtime)
                    _savedLightmaps.Add(renderer, new LightmapIndices(baked, realtime));

                if (hasBaked || hasRealtime)
                {
                    renderer.lightmapIndex = -1;
                    renderer.realtimeLightmapIndex = -1;
                }
            }
        }

        private void RestoreBakedLighting()
        {
            foreach (KeyValuePair<Renderer, LightmapIndices> pair in _savedLightmaps)
            {
                if (pair.Key == null)
                    continue;
                pair.Key.lightmapIndex = pair.Value.Baked;
                pair.Key.realtimeLightmapIndex = pair.Value.Realtime;
            }
            _savedLightmaps.Clear();
        }

        private void RemoveDestroyedRenderers()
        {
            if (_savedLightmaps.Count == 0)
                return;
            var destroyed = new List<Renderer>();
            foreach (KeyValuePair<Renderer, LightmapIndices> pair in _savedLightmaps)
                if (pair.Key == null)
                    destroyed.Add(pair.Key);
            foreach (Renderer renderer in destroyed)
                _savedLightmaps.Remove(renderer);
        }

        /// <summary>
        /// Another scene's look is about to be read into this module. What was saved is the ambient of
        /// the scene that look came from, and putting it back would light the new scene by the old
        /// one's values - which is why a scene looked right only from its second load on: the first
        /// load restored a dead scene's ambient once, and after that there was nothing left to
        /// restore. So it is forgotten here instead, without writing anything, and the next Apply
        /// saves this scene's own before it touches it.
        /// </summary>
        protected override void OnLookReset()
        {
            _saved = false;
        }

        private void Restore()
        {
            if (_saved == false)
                return;
            _saved = false;
            RenderSettings.ambientMode = _gameMode;
            RenderSettings.ambientIntensity = _gameIntensity;
            RenderSettings.ambientSkyColor = _gameSky;
            RenderSettings.ambientEquatorColor = _gameHorizon;
            RenderSettings.ambientGroundColor = _gameGround;
            RenderSettings.ambientLight = _gameColor;
        }
    }

    /// <summary>
    /// How the scene's default reflection (the sky's, or the map's custom cubemap) is used:
    /// RenderSettings' reflection intensity, bounces, resolution and source. Graphics carried these
    /// with every look and set them on load. Off leaves the map's own, and puts them back when
    /// switched off.
    /// </summary>
    internal sealed class EnvironmentReflections : Module
    {
        public enum Resolution { R128 = 128, R256 = 256, R512 = 512, R1024 = 1024, R2048 = 2048 }

        public override string Id => "EnvironmentReflections";
        public override string Name => "Environment Reflections";
        public override Tab Tab => Tab.Environment;
        public override string Sub => "Ambient";

        private readonly ChoiceParam<DefaultReflectionMode> _mode;
        private readonly FloatParam _intensity, _bounces;
        private readonly ChoiceParam<Resolution> _resolution;

        private bool _saved;
        private DefaultReflectionMode _gameMode;
        private float _gameIntensity;
        private int _gameBounces, _gameResolution;

        public EnvironmentReflections()
        {
            Switch(false);
            _mode = Add(new ChoiceParam<DefaultReflectionMode>("Source", DefaultReflectionMode.Skybox,
                new[] { DefaultReflectionMode.Skybox, DefaultReflectionMode.Custom }, new[] { "Sky", "Map Cubemap" },
                tooltip: "Sky reflects the skybox. Map Cubemap keeps the map's own reflection cubemap."));
            _intensity = Add(new FloatParam("Intensity", 1f, 0f, 1f, tooltip: "How strongly the default reflection shows on surfaces with no reflection probe."));
            _bounces = Add(new FloatParam("Bounces", 1f, 1f, 5f, "0", tooltip: "How many times reflections reflect each other."));
            _resolution = Add(new ChoiceParam<Resolution>("Resolution", Resolution.R128,
                new[] { Resolution.R128, Resolution.R256, Resolution.R512, Resolution.R1024, Resolution.R2048 },
                new[] { "128", "256", "512", "1024", "2048" }, tooltip: "The size of the sky's reflection cubemap.")).Adv();
        }

        public override void Apply(RenderContext context)
        {
            if (Enabled.Value == false)
            {
                if (_saved)
                {
                    _saved = false;
                    RenderSettings.defaultReflectionMode = _gameMode;
                    RenderSettings.reflectionIntensity = _gameIntensity;
                    RenderSettings.reflectionBounces = _gameBounces;
                    RenderSettings.defaultReflectionResolution = _gameResolution;
                }
                return;
            }
            if (_saved == false)
            {
                _saved = true;
                _gameMode = RenderSettings.defaultReflectionMode;
                _gameIntensity = RenderSettings.reflectionIntensity;
                _gameBounces = RenderSettings.reflectionBounces;
                _gameResolution = RenderSettings.defaultReflectionResolution;
            }
            RenderSettings.defaultReflectionMode = _mode.Value;
            RenderSettings.reflectionIntensity = _intensity.Value;
            RenderSettings.reflectionBounces = Mathf.RoundToInt(_bounces.Value);
            RenderSettings.defaultReflectionResolution = (int)_resolution.Value;
        }

        /// <summary>
        /// Reflection intensity is a global brightness lever and the map writes these as it loads, so
        /// the scene's own values are put back every frame - see RenderQuality.Update for why a
        /// difference is always somebody else's write and not the user's own edit.
        /// </summary>
        public override void Update(RenderContext context)
        {
            if (Enabled.Value == false)
                return;
            if (RenderSettings.defaultReflectionMode == _mode.Value
                && Mathf.Approximately(RenderSettings.reflectionIntensity, _intensity.Value)
                && RenderSettings.reflectionBounces == Mathf.RoundToInt(_bounces.Value)
                && RenderSettings.defaultReflectionResolution == (int)_resolution.Value)
                return;
            Apply(context);
        }

        /// <summary>
        /// The same rule as the ambient above: what was saved belongs to the scene the look came from,
        /// so it is dropped rather than written over this scene's own reflections. The intensity here is
        /// a global brightness lever, which is why this is worth being strict about.
        /// </summary>
        protected override void OnLookReset()
        {
            _saved = false;
        }
    }

    /// <summary>Unity's shadow quality settings. Off leaves the game's own, and puts them back when switched off.</summary>
    internal sealed class ShadowQuality : Module
    {
        public enum Cascades { One = 1, Two = 2, Four = 4 }

        /// <summary>
        /// A capture's own cascade count. With this module on it has to go through the module: written
        /// straight to QualitySettings, the next frame's Update took it for somebody else's write and
        /// put the look's back, a frame into a capture that lasts many. False when the module is off.
        /// </summary>
        public bool CaptureCascades(CaptureScope capture, int cascades)
        {
            if (Enabled.Value == false)
                return false;
            capture.Set(_cascades, cascades <= 1 ? Cascades.One : cascades == 2 ? Cascades.Two : Cascades.Four);
            return true;
        }

        public override string Id => "ShadowQuality";
        public override string Name => "Shadow Quality";
        public override Tab Tab => Tab.Lights;
        public override string Sub => "Shadows";

        private readonly ChoiceParam<UnityEngine.ShadowQuality> _shadows;
        private readonly ChoiceParam<ShadowResolution> _resolution;
        private readonly FloatParam _distance, _nearOffset;
        private readonly ChoiceParam<Cascades> _cascades;
        private readonly ChoiceParam<ShadowProjection> _projection;
        private readonly ChoiceParam<ShadowmaskMode> _shadowmask;

        private bool _saved;
        private UnityEngine.ShadowQuality _gameShadows;
        private ShadowResolution _gameResolution;
        private float _gameDistance, _gameNearOffset;
        private int _gameCascades;
        private ShadowProjection _gameProjection;
        private ShadowmaskMode _gameShadowmask;

        public ShadowQuality()
        {
            Switch(false);
            _shadows = Add(new ChoiceParam<UnityEngine.ShadowQuality>("Shadows", UnityEngine.ShadowQuality.All,
                new[] { UnityEngine.ShadowQuality.Disable, UnityEngine.ShadowQuality.HardOnly, UnityEngine.ShadowQuality.All },
                new[] { "Off", "Hard Only", "All" }));
            _resolution = Add(new ChoiceParam<ShadowResolution>("Resolution", ShadowResolution.VeryHigh,
                new[] { ShadowResolution.Low, ShadowResolution.Medium, ShadowResolution.High, ShadowResolution.VeryHigh },
                new[] { "Low", "Medium", "High", "Very High" }));
            _distance = Add(new FloatParam("Distance", 100f, 1f, 1000f, "0", tooltip: "How far from the camera shadows are drawn. Shorter is sharper."));
            _cascades = Add(new ChoiceParam<Cascades>("Cascades", Cascades.Four, new[] { Cascades.One, Cascades.Two, Cascades.Four }, new[] { "1", "2", "4" },
                tooltip: "More cascades keep near shadows sharp over a long distance."));
            _projection = Add(new ChoiceParam<ShadowProjection>("Projection", ShadowProjection.StableFit,
                new[] { ShadowProjection.CloseFit, ShadowProjection.StableFit }, new[] { "Close Fit", "Stable Fit" },
                tooltip: "Stable Fit stops shadow edges crawling when the camera moves.")).Adv();
            _nearOffset = Add(new FloatParam("NearPlaneOffset", 3f, 0f, 10f, label: "Near Offset")).Adv();
            _shadowmask = Add(new ChoiceParam<ShadowmaskMode>("ShadowmaskMode", ShadowmaskMode.DistanceShadowmask,
                new[] { ShadowmaskMode.Shadowmask, ShadowmaskMode.DistanceShadowmask }, new[] { "Shadowmask", "Distance Shadowmask" }, "Shadowmask",
                "How baked shadows of mixed lights are used: Distance Shadowmask draws real-time shadows up to the shadow distance.")).Adv();
        }

        public override void Apply(RenderContext context)
        {
            if (Enabled.Value == false)
            {
                if (_saved)
                {
                    _saved = false;
                    QualitySettings.shadows = _gameShadows;
                    QualitySettings.shadowResolution = _gameResolution;
                    QualitySettings.shadowDistance = _gameDistance;
                    QualitySettings.shadowCascades = _gameCascades;
                    QualitySettings.shadowProjection = _gameProjection;
                    QualitySettings.shadowNearPlaneOffset = _gameNearOffset;
                    QualitySettings.shadowmaskMode = _gameShadowmask;
                }
                return;
            }
            if (_saved == false)
            {
                _saved = true;
                _gameShadows = QualitySettings.shadows;
                _gameResolution = QualitySettings.shadowResolution;
                _gameDistance = QualitySettings.shadowDistance;
                _gameCascades = QualitySettings.shadowCascades;
                _gameProjection = QualitySettings.shadowProjection;
                _gameNearOffset = QualitySettings.shadowNearPlaneOffset;
                _gameShadowmask = QualitySettings.shadowmaskMode;
            }
            QualitySettings.shadows = _shadows.Value;
            QualitySettings.shadowResolution = _resolution.Value;
            QualitySettings.shadowDistance = _distance.Value;
            QualitySettings.shadowCascades = (int)_cascades.Value;
            QualitySettings.shadowProjection = _projection.Value;
            QualitySettings.shadowNearPlaneOffset = _nearOffset.Value;
            QualitySettings.shadowmaskMode = _shadowmask.Value;
        }

        /// <summary>
        /// Shadows are QualitySettings globals and the map writes them as it loads, so the scene's own
        /// values are put back every frame - see RenderQuality.Update for why a difference is somebody
        /// else's write and not the user's own edit.
        /// </summary>
        public override void Update(RenderContext context)
        {
            if (Enabled.Value == false)
                return;
            if (QualitySettings.shadows == _shadows.Value
                && QualitySettings.shadowResolution == _resolution.Value
                && Mathf.Approximately(QualitySettings.shadowDistance, _distance.Value)
                && QualitySettings.shadowCascades == (int)_cascades.Value
                && QualitySettings.shadowProjection == _projection.Value
                && Mathf.Approximately(QualitySettings.shadowNearPlaneOffset, _nearOffset.Value)
                && QualitySettings.shadowmaskMode == _shadowmask.Value)
                return;
            Apply(context);
        }

        /// <summary>
        /// The same rule as the ambient at the top of this file: what was saved belongs to the scene the
        /// look came from, so it is dropped rather than written over this scene's own shadow settings.
        /// </summary>
        protected override void OnLookReset()
        {
            _saved = false;
        }
    }
}
