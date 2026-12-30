using System.Collections.Generic;
using System.Linq;
using HS2PostProcessing.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HS2PostProcessing.Modules
{
    /// <summary>
    /// The scene's reflection probes, as Graphics' Probes tab listed them: switch each on or off and
    /// edit the selected one - how strongly and how far it reflects, and for a realtime probe how it
    /// captures the scene. Also the default probe Graphics added, a realtime probe at the centre of
    /// the scene that reflects the sky where a map brings no baked probe of its own, and how often
    /// realtime probes update.
    /// </summary>
    internal sealed class ReflectionProbes : ObjectModule<ReflectionProbe>
    {
        public enum DefaultMode { Auto, On, Off }
        public enum Resolution { R16 = 16, R32 = 32, R64 = 64, R128 = 128, R256 = 256, R512 = 512, R1024 = 1024, R2048 = 2048 }

        private const string DefaultName = "Default Reflection Probe";

        private readonly ChoiceParam<DefaultMode> _default;
        private readonly BoolParam _realtime, _pulse, _outline;
        private readonly FloatParam _pulseEvery;

        private readonly ChoiceParam<ReflectionProbeRefreshMode> _refresh;
        private readonly FloatParam _importance, _intensity, _blend, _shadowDistance, _near, _far;
        private readonly BoolParam _boxProjection, _hdr;
        private readonly VectorParam _size, _offset;
        private readonly ChoiceParam<Resolution> _resolution;
        private readonly ChoiceParam<ReflectionProbeClearFlags> _clear;
        private readonly ColorParam _background;
        private readonly MaskParam _cullingMask;
        private readonly ChoiceParam<ReflectionProbeTimeSlicingMode> _slicing;

        private ReflectionProbe _defaultProbe;
        private static readonly HashSet<ReflectionProbe> _toRender = new HashSet<ReflectionProbe>();
        // Frames left of the window in which realtime probes are let through for a capture asked for
        // here while the setting is off (see Update). One face a frame is the slowest slicing, 14 frames.
        private const int RenderWindow = 20;
        private int _renderFrames;
        private float _checkDefaultAt = 1f;
        private float _pulseAt;
        private int _pulseFrames;
        private bool _hooked;

        public ReflectionProbes()
        {
            System.Func<bool> realtime = () => Selected != null && Selected.mode != ReflectionProbeMode.Baked;

            _refresh = Add(new ChoiceParam<ReflectionProbeRefreshMode>("RefreshMode", ReflectionProbeRefreshMode.OnAwake,
                new[] { ReflectionProbeRefreshMode.OnAwake, ReflectionProbeRefreshMode.EveryFrame, ReflectionProbeRefreshMode.ViaScripting },
                new[] { "Once", "Every Frame", "On Change" }, "Refresh",
                "When the probe captures the scene again: once when it starts, every frame, or only when something here changes.")).Each().When(realtime);
            _intensity = Add(new FloatParam("Intensity", 1f, 0f, 10f)).Each();
            _importance = Add(new FloatParam("Importance", 1f, 0f, 1000f, "0", tooltip: "Where probes overlap, the more important one wins.")).Each();
            _boxProjection = Add(new BoolParam("BoxProjection", false, "Box Projection",
                "Reflects as if the scene were the probe's box, so reflections in a room line up with its walls.")).Each().Under("Box");
            _blend = Add(new FloatParam("BlendDistance", 1f, 0f, 100f, "0.0", "Blend Distance", "How far outside its box the probe fades into its neighbours.")).Each();
            _size = Add(new VectorParam("BoxSize", new Vector3(10f, 10f, 10f), 3, "Size")).Each();
            _offset = Add(new VectorParam("BoxOffset", Vector3.zero, 3, "Offset", "The box's centre, from the probe.")).Each();

            _resolution = Add(new ChoiceParam<Resolution>("Resolution", Resolution.R128,
                new[] { Resolution.R16, Resolution.R32, Resolution.R64, Resolution.R128, Resolution.R256, Resolution.R512, Resolution.R1024, Resolution.R2048 },
                new[] { "16", "32", "64", "128", "256", "512", "1024", "2048" }, tooltip: "The size of each face of the captured cubemap.")).Each().Under("Capture").When(realtime);
            _hdr = Add(new BoolParam("HDR", true, tooltip: "Keeps lights brighter than white bright in reflections.")).Each().When(realtime);
            _clear = Add(new ChoiceParam<ReflectionProbeClearFlags>("ClearFlags", ReflectionProbeClearFlags.Skybox,
                new[] { ReflectionProbeClearFlags.Skybox, ReflectionProbeClearFlags.SolidColor }, new[] { "Sky", "Color" },
                "Background", "What the probe sees where there is nothing.")).Each().When(realtime);
            _background = Add(new ColorParam("BackgroundColor", new Color(0.19f, 0.3f, 0.47f), label: "Color")).Each()
                .When(() => realtime() && _clear.Value == ReflectionProbeClearFlags.SolidColor);
            _shadowDistance = Add(new FloatParam("ShadowDistance", 100f, 0f, 1000f, "0", "Shadow Distance", "How far shadows are drawn into the capture.")).Each().When(realtime).Adv();
            _cullingMask = Add(new MaskParam("CullingMask", -1, "Culling Mask", "The layers the probe captures.")).Each().When(realtime).Adv();
            _near = Add(new FloatParam("NearClip", 0.3f, 0.01f, 10f, "0.00", "Near Clip")).Each().When(realtime).Adv();
            _far = Add(new FloatParam("FarClip", 1000f, 1f, 10000f, "0", "Far Clip")).Each().When(realtime).Adv();
            _slicing = Add(new ChoiceParam<ReflectionProbeTimeSlicingMode>("TimeSlicing", ReflectionProbeTimeSlicingMode.AllFacesAtOnce,
                new[] { ReflectionProbeTimeSlicingMode.AllFacesAtOnce, ReflectionProbeTimeSlicingMode.IndividualFaces, ReflectionProbeTimeSlicingMode.NoTimeSlicing },
                new[] { "All Faces", "Face by Face", "Off" }, "Time Slicing",
                "Spreads a capture over several frames: all faces at once and then their blur, one face a frame, or everything in one frame.")).Each().When(realtime).Adv();

            _default = Add(new ChoiceParam<DefaultMode>("DefaultProbe", DefaultMode.Auto, new[] { DefaultMode.Auto, DefaultMode.On, DefaultMode.Off },
                new[] { "Auto", "On", "Off" }, "Default Probe",
                "A realtime probe at the centre of the scene that reflects the sky. Auto adds it when the map has no baked probe of its own.")).Under("Updates");
            _realtime = Add(new BoolParam("Realtime", true, "Realtime Probes", "Lets realtime probes capture the scene. Off, they keep what they have."));
            _pulse = Add(new BoolParam("Pulse", false, tooltip: "Lets realtime probes capture only every few seconds, for probes that refresh every frame."));
            _pulseEvery = Add(new FloatParam("PulseEvery", 2f, 0.25f, 10f, "0.00", "Every (s)")).When(() => _pulse.Value);
            _outline = Add(new BoolParam("Outline", false, "Show Box", "Outlines the selected probe's box in the scene."));

            AddListAction("All On", () => SetAll(true), "Switches every probe in the list on.");
            AddListAction("All Off", () => SetAll(false), "Switches every probe in the list off.");
            Action("Capture Again", "Captures every realtime probe again, now.", RenderAll);
        }

        public override string Id => "ReflectionProbes";
        public override string Name => "Reflection Probes";
        public override Tab Tab => Tab.Reflections;
        public override string Sub => "Probes";
        public override string EmptyText => "No reflection probes in the scene.";

        protected override IEnumerable<ReflectionProbe> FindObjects()
        {
            return Object.FindObjectsOfType<ReflectionProbe>().OrderBy(p => p == _defaultProbe ? 0 : 1).ThenBy(p => p.name);
        }

        protected override string KeyOf(ReflectionProbe p) { return ScenePath.Of(p.transform); }

        protected override string NameOf(ReflectionProbe p)
        {
            return p.mode == ReflectionProbeMode.Baked ? p.name + " (baked)" : p.name;
        }

        protected override bool IsAlive(ReflectionProbe p) { return p != null; }
        protected override bool GetOn(ReflectionProbe p) { return p.enabled && p.gameObject.activeInHierarchy; }

        protected override void SetOn(ReflectionProbe p, bool on)
        {
            p.enabled = on;
            if (on)
                _toRender.Add(p);
        }

        protected override ReflectionProbe Create(string key)
        {
            if (key != DefaultName || _default.Value == DefaultMode.Off)
                return null;
            return MakeDefault();
        }

        protected override void Pull(ReflectionProbe p)
        {
            _refresh.Value = p.refreshMode;
            _intensity.Value = p.intensity;
            _importance.Value = p.importance;
            _boxProjection.Value = p.boxProjection;
            _blend.Value = p.blendDistance;
            SetVector(_size, p.size);
            SetVector(_offset, p.center);
            _resolution.Value = System.Enum.IsDefined(typeof(Resolution), p.resolution) ? (Resolution)p.resolution : Resolution.R128;
            _hdr.Value = p.hdr;
            _clear.Value = p.clearFlags;
            _background.Value = p.backgroundColor;
            _shadowDistance.Value = p.shadowDistance;
            _cullingMask.Value = p.cullingMask;
            _near.Value = p.nearClipPlane;
            _far.Value = p.farClipPlane;
            _slicing.Value = p.timeSlicingMode;
        }

        protected override void Push(ReflectionProbe p)
        {
            p.refreshMode = _refresh.Value;
            p.intensity = _intensity.Value;
            p.importance = Mathf.RoundToInt(_importance.Value);
            p.boxProjection = _boxProjection.Value;
            p.blendDistance = _blend.Value;
            p.size = new Vector3(_size[0], _size[1], _size[2]);
            p.center = new Vector3(_offset[0], _offset[1], _offset[2]);
            p.resolution = (int)_resolution.Value;
            p.hdr = _hdr.Value;
            p.clearFlags = _clear.Value;
            p.backgroundColor = _background.Value;
            p.shadowDistance = _shadowDistance.Value;
            p.cullingMask = _cullingMask.Value;
            p.nearClipPlane = _near.Value;
            p.farClipPlane = Mathf.Max(_far.Value, _near.Value + 0.01f);
            p.timeSlicingMode = _slicing.Value;
            // Graphics meant to capture again after every change; it never did.
            _toRender.Add(p);
        }

        /// <summary>
        /// A still re-renders every realtime probe at 2048 (Hi-Res Reflection Probes), and once more at its
        /// own size afterwards. A probe takes a few frames to render, which the capture waits for.
        /// </summary>
        public override void Capture(CaptureScope c)
        {
            if (c.Quality.HiResProbes == false || c.Video)
                return;
            bool realtime = QualitySettings.realtimeReflectionProbes;
            c.Set(_realtime, true);
            QualitySettings.realtimeReflectionProbes = true;
            c.Undo(() => QualitySettings.realtimeReflectionProbes = realtime);
            foreach (ReflectionProbe p in Object.FindObjectsOfType<ReflectionProbe>())
            {
                if (p.mode != ReflectionProbeMode.Realtime || p.intensity <= 0f || p.isActiveAndEnabled == false || p.resolution >= 2048)
                    continue;
                ReflectionProbe probe = p;
                int was = probe.resolution;
                probe.resolution = 2048;
                probe.RenderProbe();
                c.SettleFrames = Mathf.Max(c.SettleFrames, 14);
                c.Undo(() =>
                {
                    if (probe == null)
                        return;
                    probe.resolution = was;
                    probe.RenderProbe();
                });
            }
        }

        /// <summary>
        /// Asks for a probe to be captured again, whatever the Realtime setting says. Every capture
        /// this plugin wants goes through here and not to the probe itself - see <see cref="Update"/>.
        /// </summary>
        public static void Render(ReflectionProbe probe)
        {
            if (probe != null)
                _toRender.Add(probe);
        }

        /// <summary>Every probe in the scene that can be captured.</summary>
        public static void RenderAll()
        {
            foreach (ReflectionProbe p in Object.FindObjectsOfType<ReflectionProbe>())
                if (p.enabled && p.gameObject.activeInHierarchy && p.mode != ReflectionProbeMode.Baked)
                    _toRender.Add(p);
        }

        protected override void ApplyModule(RenderContext context)
        {
            Hook();
            if (_pulse.Value == false || _realtime.Value == false)
            {
                _pulseFrames = 0;
                // Not in the middle of a capture's window: this runs again when a scene's look is read
                // a second time, and switching the setting off there would drop the capture.
                if (_renderFrames == 0)
                    QualitySettings.realtimeReflectionProbes = _realtime.Value;
            }
            UpdateDefault();
        }

        public override void Update(RenderContext context)
        {
            base.Update(context);
            Hook();

            if (_checkDefaultAt > 0f && Time.unscaledTime >= _checkDefaultAt)
            {
                _checkDefaultAt = 0f;
                UpdateDefault();
            }

            // Pulse: realtime probes run for a few frames, then rest.
            if (_pulse.Value && _realtime.Value)
            {
                if (_pulseFrames > 0)
                {
                    if (--_pulseFrames == 0)
                    {
                        if (_renderFrames == 0)
                            QualitySettings.realtimeReflectionProbes = false;
                        _pulseAt = Time.unscaledTime + _pulseEvery.Value;
                    }
                }
                else if (Time.unscaledTime >= _pulseAt)
                {
                    QualitySettings.realtimeReflectionProbes = true;
                    _pulseFrames = 5;
                }
                else if (QualitySettings.realtimeReflectionProbes && _renderFrames == 0)
                    QualitySettings.realtimeReflectionProbes = false;   // once, not every frame
            }

            // Unity captures no realtime probe while realtime probes are off in the quality settings -
            // not one asked for by script either. The request is kept and nothing happens until the
            // setting comes back on (measured: a probe asked to capture green with the setting off
            // stayed red for as long as it was off, and turned green the frame it came on). With
            // Realtime off in the look - the usual way to keep probes cheap - that left every capture
            // this plugin asks for undone: a probe kept what it captured as it woke, before the scene's
            // sky and lights were in force, and came right only on a second load, when the reset of the
            // look let the setting through for a moment. So a capture asked for here opens the setting
            // for the frames it takes and closes it again.
            if (_toRender.Count > 0)
            {
                bool asked = false;
                foreach (ReflectionProbe p in _toRender)
                {
                    if (p == null || p.enabled == false || p.mode == ReflectionProbeMode.Baked || p.refreshMode == ReflectionProbeRefreshMode.EveryFrame)
                        continue;
                    p.RenderProbe();
                    asked = true;
                }
                _toRender.Clear();
                if (asked && (QualitySettings.realtimeReflectionProbes == false || _renderFrames > 0))
                {
                    QualitySettings.realtimeReflectionProbes = true;
                    _renderFrames = RenderWindow;
                }
            }
            else if (_renderFrames > 0 && --_renderFrames == 0)
            {
                // Back to what the look asks for: on, off, or off until the next pulse.
                QualitySettings.realtimeReflectionProbes = _realtime.Value && (_pulse.Value == false || _pulseFrames > 0);
            }
        }

        #region Default probe
        /// <summary>Adds or removes the default probe as its mode and the map ask.</summary>
        private void UpdateDefault()
        {
            bool want;
            switch (_default.Value)
            {
                case DefaultMode.On:
                    want = true;
                    break;
                case DefaultMode.Off:
                    want = false;
                    break;
                default:
                    want = Object.FindObjectsOfType<ReflectionProbe>().Any(p => p != _defaultProbe && p.mode == ReflectionProbeMode.Baked && p.enabled) == false;
                    break;
            }
            if (want && _defaultProbe == null)
            {
                MakeDefault();
                Refresh();
            }
            else if (want == false && _defaultProbe != null)
            {
                Object.Destroy(_defaultProbe.gameObject);
                _defaultProbe = null;
            }
        }

        /// <summary>Graphics' default probe, with its settings.</summary>
        private ReflectionProbe MakeDefault()
        {
            if (_defaultProbe != null)
                return _defaultProbe;
            var go = new GameObject(DefaultName);
            Object.DontDestroyOnLoad(go);
            ReflectionProbe p = go.AddComponent<ReflectionProbe>();
            p.mode = ReflectionProbeMode.Realtime;
            p.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            p.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            p.boxProjection = false;
            p.intensity = 1f;
            p.importance = 0;
            p.resolution = 512;
            p.hdr = true;
            p.clearFlags = ReflectionProbeClearFlags.Skybox;
            p.backgroundColor = Color.white;
            Camera camera = Camera.main;
            p.cullingMask = camera != null ? camera.cullingMask : -1;
            p.size = new Vector3(100f, 100f, 100f);
            p.nearClipPlane = 0.01f;
            _defaultProbe = p;
            _toRender.Add(p);
            return p;
        }
        #endregion

        private void Hook()
        {
            if (_hooked)
                return;
            _hooked = true;
            // A new map may bring baked probes of its own, or take them away.
            SceneManager.sceneLoaded += (s, m) => _checkDefaultAt = Time.unscaledTime + 0.5f;
            SceneManager.sceneUnloaded += s => _checkDefaultAt = Time.unscaledTime + 0.5f;
            Camera.onPostRender += DrawOutline;
        }

        private void SetAll(bool on)
        {
            Refresh();
            foreach (ReflectionProbe p in Objects)
                SetOn(p, on);
            Refresh();
        }

        private static void SetVector(VectorParam param, Vector3 v)
        {
            for (int i = 0; i < param.Size; ++i)
                param[i] = v[i];
        }

        #region Outline
        private static Material _lineMaterial;

        /// <summary>The selected probe's box, as lines over the picture of the main camera.</summary>
        private void DrawOutline(Camera camera)
        {
            if (_outline.Value == false || camera != Camera.main)
                return;
            ReflectionProbe p = Selected;
            if (p == null)
                return;
            if (_lineMaterial == null)
            {
                _lineMaterial = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
                _lineMaterial.SetInt("_ZTest", (int)CompareFunction.Always);
                _lineMaterial.SetInt("_ZWrite", 0);
                _lineMaterial.SetInt("_Cull", (int)CullMode.Off);
            }
            Bounds b = p.bounds;
            Vector3 c = b.center, e = b.extents;
            _lineMaterial.SetPass(0);
            GL.PushMatrix();
            GL.Begin(GL.LINES);
            GL.Color(new Color32(193, 184, 154, 255));
            for (int i = 0; i < 4; ++i)
            {
                // The four edges along each axis.
                float a = (i & 1) == 0 ? -1f : 1f, d = (i & 2) == 0 ? -1f : 1f;
                Line(c, e, new Vector3(-1f, a, d), new Vector3(1f, a, d));
                Line(c, e, new Vector3(a, -1f, d), new Vector3(a, 1f, d));
                Line(c, e, new Vector3(a, d, -1f), new Vector3(a, d, 1f));
            }
            GL.End();
            GL.PopMatrix();
        }

        private static void Line(Vector3 c, Vector3 e, Vector3 from, Vector3 to)
        {
            GL.Vertex(c + Vector3.Scale(e, from));
            GL.Vertex(c + Vector3.Scale(e, to));
        }
        #endregion
    }
}
