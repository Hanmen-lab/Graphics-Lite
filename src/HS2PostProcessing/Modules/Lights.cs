using System.Collections.Generic;
using System.Linq;
using System.Text;
using HS2PostProcessing.Core;
using HS2PostProcessing.Effects;
using KKAPI.Studio;
using Studio;
using UnityEngine;
using UnityEngine.Rendering;

namespace HS2PostProcessing.Modules
{
    // AI-Shoujo's own assembly has types of these names outside any namespace, and those would win
    // over a using directive; an alias inside the namespace keeps them this plugin's in both games.
    using VolumetricLight = HS2PostProcessing.Effects.VolumetricLight;
    using VolumetricLightRenderer = HS2PostProcessing.Effects.VolumetricLightRenderer;

    /// <summary>
    /// A light of the scene: a Studio light object, or any other Light (the map's, the character's
    /// camera light). A Studio light is changed through Studio's own object, so Studio saves it with
    /// the scene and its light panel follows; anything else is changed on the Light itself.
    /// </summary>
    internal sealed class SceneLight
    {
        public readonly Light Light;
        public readonly OCILight Studio;

        public SceneLight(Light light, OCILight studio)
        {
            Light = light;
            Studio = studio;
        }

        public bool Alive => Light != null;

        /// <summary>Found again in the same scene: by Studio key, or by its path in the hierarchy.</summary>
        public string Key
        {
            get
            {
                if (Studio != null && Studio.objectInfo != null)
                    return "studio " + Studio.objectInfo.dicKey;
                return ScenePath.Of(Light.transform);
            }
        }

        /// <summary>
        /// Whether this light is the one at a scene path (an imported Graphics record's key). A key
        /// ending " area" names an area volume: its owner light's path is compared.
        /// </summary>
        public bool IsAt(string path)
        {
            if (path == null || Light == null)
                return false;
            Transform t = Light.transform;
            const string area = " area";
            if (path.EndsWith(area, System.StringComparison.Ordinal))
            {
                path = path.Substring(0, path.Length - area.Length);
                if (Light.type == LightType.Area && t.parent != null)
                    t = t.parent;
            }
            string own = ScenePath.Of(t);
            return own == path || ScenePath.Unnumbered(own) == ScenePath.Unnumbered(path);
        }

        public string Name
        {
            get
            {
                if (Studio != null && Studio.treeNodeObject != null && string.IsNullOrEmpty(Studio.treeNodeObject.textName) == false)
                    return Studio.treeNodeObject.textName;
                return Light.name;
            }
        }

        /// <summary>The Studio folder this light sits in, or null when it is not in one (Graphics' grouped list).</summary>
        public string Folder
        {
            get
            {
                if (Studio == null || Studio.treeNodeObject == null)
                    return null;
                TreeNodeObject parent = Studio.treeNodeObject.parent;
                if (parent == null)
                    return null;
                if (global::Studio.Studio.GetCtrlInfo(parent) is OCIFolder)
                    return string.IsNullOrEmpty(parent.textName) ? "Folder" : parent.textName;
                return null;
            }
        }

        public bool On
        {
            get { return Light.enabled && Light.gameObject.activeInHierarchy; }
            set
            {
                if (Studio != null)
                    Studio.SetEnable(value);
                else
                    Light.enabled = value;
            }
        }

        public Color Color
        {
            get { return Light.color; }
            set
            {
                if (Studio != null)
                    Studio.SetColor(value);
                else
                    Light.color = value;
            }
        }

        public float Intensity
        {
            get { return Light.intensity; }
            set
            {
                if (Studio != null)
                    Studio.SetIntensity(value);
                else
                    Light.intensity = value;
            }
        }

        public float Range
        {
            get { return Light.range; }
            set
            {
                if (Studio != null)
                    Studio.SetRange(value);
                else
                    Light.range = value;
            }
        }

        public float SpotAngle
        {
            get { return Light.spotAngle; }
            set
            {
                if (Studio != null)
                    Studio.SetSpotAngle(value);
                else
                    Light.spotAngle = value;
            }
        }

        public LightShadows Shadows
        {
            get { return Light.shadows; }
            set
            {
                // Studio only knows on and off (soft); a hard shadow is set on the light after it.
                if (Studio != null)
                    Studio.SetShadow(value != LightShadows.None);
                Light.shadows = value;
            }
        }

        /// <summary>
        /// Pitch (-90 to 90) and yaw (-180 to 180). A Studio light's are its guide object's rotation.
        /// An Euler rotation whose pitch is past 90 degrees is the same rotation as one with the pitch
        /// mirrored and yaw and roll turned half a turn; it is read in that form, so the pitch slider's
        /// -90..90 range never clamps a light pointing back over itself into another direction.
        /// </summary>
        public Vector2 Rotation
        {
            get
            {
                Vector3 r = Canonical(Studio != null ? Studio.guideObject.changeAmount.rot : Light.transform.eulerAngles);
                return new Vector2(r.x, r.y);
            }
            set
            {
                if (Studio != null)
                {
                    Vector3 r = Canonical(Studio.guideObject.changeAmount.rot);
                    Studio.guideObject.changeAmount.rot = new Vector3(value.x, value.y, r.z);
                }
                else
                {
                    Vector3 r = Canonical(Light.transform.eulerAngles);
                    Light.transform.eulerAngles = new Vector3(value.x, value.y, r.z);
                }
            }
        }

        /// <summary>The same rotation with its pitch within -90..90 and every angle within -180..180.</summary>
        internal static Vector3 Canonical(Vector3 euler)
        {
            float x = Mathf.DeltaAngle(0f, euler.x), y = euler.y, z = euler.z;
            if (x > 90f || x < -90f)
            {
                x = (x > 0f ? 180f : -180f) - x;
                y += 180f;
                z += 180f;
            }
            return new Vector3(x, Mathf.DeltaAngle(0f, y), Mathf.DeltaAngle(0f, z));
        }

        /// <summary>Studio's camera light, which follows the camera on its own.</summary>
        public bool IsCameraLight => Light.name == "Cam Light" && Studio == null;

        public static IEnumerable<SceneLight> All()
        {
            var seen = new HashSet<Light>();
            if (StudioAPI.InsideStudio && global::Studio.Studio.Instance != null)
            {
                // In the order of Studio's workspace, top to bottom, so the lights of one folder sit
                // together and the list reads like the tree it mirrors.
                Dictionary<TreeNodeObject, int> order = TreeOrder();
                foreach (OCILight oci in global::Studio.Studio.Instance.dicObjectCtrl.Values.OfType<OCILight>()
                    .OrderBy(o => { int at; return o.treeNodeObject != null && order.TryGetValue(o.treeNodeObject, out at) ? at : int.MaxValue; }))
                {
                    if (oci.light == null)
                        continue;
                    seen.Add(oci.light);
                    yield return new SceneLight(oci.light, oci);
                }
            }
            foreach (Light light in Object.FindObjectsOfType<Light>())
                if (seen.Contains(light) == false)
                    yield return new SceneLight(light, null);
        }

        private static readonly Dictionary<TreeNodeObject, int> _treeOrder = new Dictionary<TreeNodeObject, int>();
        private static int _treeOrderFrame = -1;

        /// <summary>
        /// Where each node of Studio's workspace tree comes, counting from the top. Worked out once a
        /// frame and shared: three light lists ask for it, every time the window refreshes.
        /// </summary>
        private static Dictionary<TreeNodeObject, int> TreeOrder()
        {
            if (_treeOrderFrame == Time.frameCount)
                return _treeOrder;
            _treeOrderFrame = Time.frameCount;
            _treeOrder.Clear();
            TreeNodeCtrl tree = global::Studio.Studio.Instance.treeNodeCtrl;
            List<TreeNodeObject> roots = tree != null ? HarmonyLib.Traverse.Create(tree).Field("m_TreeNodeObject").GetValue<List<TreeNodeObject>>() : null;
            if (roots != null)
                foreach (TreeNodeObject root in roots)
                    Number(root);
            return _treeOrder;
        }

        private static void Number(TreeNodeObject node)
        {
            if (node == null || _treeOrder.ContainsKey(node))
                return;
            _treeOrder[node] = _treeOrder.Count;
            if (node.child != null)
                foreach (TreeNodeObject child in node.child)
                    Number(child);
        }

        public override bool Equals(object obj)
        {
            return obj is SceneLight other && other.Light == Light;
        }

        public override int GetHashCode()
        {
            return Light != null ? Light.GetHashCode() : 0;
        }
    }

    /// <summary>
    /// The lights of one type in the scene, as Graphics' Lights tab listed them: switch each on or
    /// off, add one in Studio, and edit the selected one - colour, intensity, direction or range and
    /// cone, shadows. Selecting a light in Studio's workspace selects it here too.
    /// </summary>
    internal sealed class Lights : ObjectModule<SceneLight>
    {
        public enum Resolution { Default = -1, R512 = 512, R1024 = 1024, R2048 = 2048, R4096 = 4096, R8192 = 8192, R16K = 16384 }

        private readonly LightType _type;
        private readonly ColorParam _color;
        private readonly FloatParam _intensity, _indirect, _pitch, _yaw, _range, _angle;
        private readonly BoolParam _sun, _cameraLight;
        private readonly ChoiceParam<LightShadows> _shadows;
        private readonly FloatParam _strength, _bias, _normalBias, _nearPlane;
        private readonly ChoiceParam<Resolution> _resolution;
        private readonly ChoiceParam<LightRenderMode> _renderMode;
        private readonly FileParam _cookie;
        private readonly TextParam _name;
        private readonly MaskParam _cullingMask;
        private readonly BoolParam _volumetric, _heightFog, _noise;
        private readonly FloatParam _samples, _scattering, _extinction, _skyExtinction, _mieG, _heightScale, _groundLevel,
            _noiseScale, _noiseIntensity, _noiseOffset, _rayLength;
        private readonly VectorParam _noiseVelocity;
        private OCILight _studioSelection;

        /// <param name="cookieFolder">Where this type's cookies are (Graphics' Cookie/Spot Light or Point Light), or null for none.</param>
        public Lights(LightType type, System.Func<string> cookieFolder = null)
        {
            _type = type;
            bool directional = type == LightType.Directional, spot = type == LightType.Spot;

            _name = Add(new TextParam("Name", "Name", "The light's name in Studio's workspace.")).Each()
                .When(() => Selected != null && Selected.Studio != null);
            // With alpha: a light's colour alpha is read by the volumetric light shader (VL2: colour *= alpha)
            // and Studio keeps it (0.02 - 0.2 on many saved lights). Forcing it to 1 made those lights' beams
            // up to fifty times stronger than with Graphics 2.x, which kept the light's own alpha.
            // The popup edits RGB only and carries that alpha through unchanged.
            _color = Add(new ColorParam("Color", Color.white, alpha: true, editAlpha: false)).Each();
            // Wide on purpose. HS2's lights, and every volumetric spot light among them, sit well above
            // 8 - and this parameter is also filled from the light itself when the module meets one
            // (see the read-back below). Clamped at 8, that read loses the real value and the write that
            // follows hands the light a wrong one, which is light landing where it should not: the owner
            // reproduced a first-load leak simply by touching a light's angle and range. The slider
            // starts at 8 (Graphics' soft max) and grows, but the value itself can reach 1000.
            _intensity = Add(new FloatParam("Intensity", 1f, 0f, 1000f, softMax: 8f)).Each();
            _indirect = Add(new FloatParam("Indirect", 1f, 0f, 1000f, label: "Indirect Multiplier", tooltip: "How much this light bounces in global illumination.", softMax: 8f)).Each();
            if (directional)
            {
                _sun = Add(new BoolParam("Sun", false, "Sun Source", "The sun of procedural and AIO skies, of sun shafts and of fog.")).Each();
            }
            if (directional || spot)
            {
                // Graphics' additional camera light: on directional and spot alike, and on the map's
                // own lights too (not only Studio's), so any of them can turn with the camera.
                _cameraLight = Add(new BoolParam("FollowCamera", false, "Follow Camera", "Turns with the camera, keeping its angle to it (Graphics' additional camera light).")).Each();
                _pitch = Add(new FloatParam("Pitch", 0f, -90f, 90f, "0.0", "Vertical Rotation")).Each().Under("Direction");
                _yaw = Add(new FloatParam("Yaw", 0f, -179.9f, 180f, "0.0", "Horizontal Rotation")).Each();
            }
            if (directional == false)
            {
                _range = Add(new FloatParam("Range", 10f, 0.1f, 500f, "0.0")).Each().Under(spot ? "Cone" : "Reach");
                if (spot)
                    _angle = Add(new FloatParam("SpotAngle", 30f, 1f, 179f, "0.0", "Spot Angle")).Each();
            }

            _shadows = Add(new ChoiceParam<LightShadows>("Shadows", LightShadows.Soft, new[] { LightShadows.None, LightShadows.Hard, LightShadows.Soft },
                new[] { "None", "Hard", "Soft" }, "Shadow Type")).Each().Under("Shadows");
            System.Func<bool> shadowed = () => _shadows.Value != LightShadows.None;
            _strength = Add(new FloatParam("ShadowStrength", 1f, 0f, 1f, label: "Strength", tooltip: "How dark the shadows are.")).Each().When(shadowed);
            _bias = Add(new FloatParam("ShadowBias", 0.05f, 0f, 2f, label: "Bias")).Each().When(shadowed);
            _normalBias = Add(new FloatParam("ShadowNormalBias", 0.4f, 0f, 3f, label: "Normal Bias")).Each().When(shadowed);
            _nearPlane = Add(new FloatParam("ShadowNearPlane", 0.2f, 0f, 10f, label: "Near Plane")).Each().When(shadowed);
            _resolution = Add(new ChoiceParam<Resolution>("ShadowResolution", Resolution.Default,
                new[] { Resolution.Default, Resolution.R512, Resolution.R1024, Resolution.R2048, Resolution.R4096, Resolution.R8192, Resolution.R16K },
                new[] { "Default", "512", "1024", "2048", "4096", "8192", "16K" }, "Resolution", "The shadow map's size; Default follows Shadow Quality.")).Each().When(shadowed);
            if (cookieFolder != null)
                _cookie = Add(new FileParam("Cookie", cookieFolder, "*.png|*.jpg|*.jpeg", tooltip: type == LightType.Point
                    ? "A pattern the light projects all around: a picture, or a strip of six cube faces."
                    : "A pattern the light projects, like a gobo: brightness (or transparency) is how much light passes.", previews: true, previewAspect: 1f)).Each().Under("Cookie");
            _cullingMask = Add(new MaskParam("CullingMask", -1, "Culling Mask", "The layers this light lights.")).Each().Under("Culling Mask");
            // Graphics' volumetric light, per light (drawn by Lights > Volumetrics).
            _volumetric = Add(new BoolParam("Volumetric", false, tooltip: "Scatters this light in the air. Needs Volumetric Lights on.")).Each().Under("Volumetric");
            System.Func<bool> vol = () => _volumetric.Value;
            _samples = Add(new FloatParam("VolSamples", 16f, 1f, 32f, "0", "Samples", "Ray marching steps; more is smoother and slower.")).Each().When(vol);
            _scattering = Add(new FloatParam("VolScattering", 0.1f, 0f, 3f, label: "Scattering", tooltip: "How much light the air scatters towards the camera.")).Each().When(vol);
            _extinction = Add(new FloatParam("VolExtinction", 0f, 0f, 0.1f, "0.000", "Extinction", "How much the air absorbs over distance.")).Each().When(vol);
            _mieG = Add(new FloatParam("VolMieG", 0.1f, 0f, 0.999f, "0.000", "Anisotropy", "Mie G: how strongly the light scatters forward, towards the camera when you look into it.")).Each().When(vol);
            _heightFog = Add(new BoolParam("VolHeightFog", false, "Height Fog", "Thins the scattering out with height.")).Each().When(vol);
            _heightScale = Add(new FloatParam("VolHeightScale", 0.1f, 0f, 1f, label: "Height Scale", softMax: 0.5f)).Each().When(() => vol() && _heightFog.Value);
            _groundLevel = Add(new FloatParam("VolGroundLevel", 0f, -100f, 100f, "0.0", "Ground Level")).Each().When(() => vol() && _heightFog.Value);
            _noise = Add(new BoolParam("VolNoise", false, "Noise", "Breaks the scattering up with drifting noise.")).Each().When(vol);
            _noiseScale = Add(new FloatParam("VolNoiseScale", 0.015f, 0f, 0.2f, "0.000", "Noise Scale")).Each().When(() => vol() && _noise.Value);
            _noiseIntensity = Add(new FloatParam("VolNoiseIntensity", 1f, 0f, 1f, label: "Noise Intensity")).Each().When(() => vol() && _noise.Value);
            _noiseOffset = Add(new FloatParam("VolNoiseOffset", 0.3f, 0f, 1f, label: "Noise Offset")).Each().When(() => vol() && _noise.Value);
            _noiseVelocity = Add(new VectorParam("VolNoiseVelocity", new Vector3(3f, 3f, 0f), 2, "Noise Velocity")).Each().When(() => vol() && _noise.Value);
            _skyExtinction = Add(new FloatParam("VolSkyExtinction", 0f, 0f, 1f, label: "Sky Extinction", tooltip: "How much the sky behind is dimmed.")).Each().Adv().When(vol);
            _rayLength = Add(new FloatParam("VolRayLength", 400f, 0f, 1000f, "0", "Max Ray Length")).Each().Adv().When(vol);

            _renderMode = Add(new ChoiceParam<LightRenderMode>("RenderMode", LightRenderMode.Auto,
                new[] { LightRenderMode.Auto, LightRenderMode.ForcePixel, LightRenderMode.ForceVertex }, new[] { "Auto", "Important", "Not Important" },
                "Render Mode", "Important lights are always per pixel, in forward rendering.")).Each().Adv();
            

            AddListAction("All On", () => SetAll(true), "Switches every light in the list on.");
            AddListAction("All Off", () => SetAll(false), "Switches every light in the list off.");
            if (StudioAPI.InsideStudio)
                AddListAction("Add", AddStudioLight, "Adds a " + type.ToString().ToLowerInvariant() + " light to the scene.");
        }

        public override string Id => _type + "Lights";
        public override string Name => _type + " Lights";
        public override Tab Tab => Tab.Lights;
        public override string Sub => _type == LightType.Directional ? "Directional" : _type == LightType.Point ? "Point" : "Spot";
        public override string EmptyText => "No " + _type.ToString().ToLowerInvariant() + " lights in the scene.";

        protected override IEnumerable<SceneLight> FindObjects()
        {
            return SceneLight.All().Where(l => l.Light.type == _type);
        }

        protected override string KeyOf(SceneLight l) { return l.Key; }
        protected override string NameOf(SceneLight l) { return l.Name + Markers(l); }

        public override string FolderOf(int index)
        {
            return index >= 0 && index < ObjectCount ? Objects[index].Folder : null;
        }

        /// <summary>
        /// Raised when a light picked in Studio's workspace has become the selected one of a list, so
        /// the window can come to it (Graphics' RequestLightsTab).
        /// </summary>
        public static event System.Action<Lights> StudioPicked;
        protected override bool IsAlive(SceneLight l) { return l.Alive && l.Light.type == _type; }
        protected override bool FallbackFits(SceneLight l, string key) { return l.IsAt(key); }
        protected override bool GetOn(SceneLight l) { return l.On; }
        protected override void SetOn(SceneLight l, bool on) { l.On = on; }

        /// <summary>The list's marker suffixes, as Graphics' light list showed them: [aura] â˜¢ â˜€ [cam].</summary>
        private static string Markers(SceneLight l)
        {
            Light light = l.Light;
            if (light == null)
                return "";
            var b = new StringBuilder();
            Aura2API.AuraLight aura = light.GetComponent<Aura2API.AuraLight>();
            if (aura != null && aura.enabled)
                b.Append(" [aura]");
            VolumetricLight vol = light.GetComponent<VolumetricLight>();
            if (vol != null && vol.enabled)
                b.Append(" \u2622");   // â˜¢ volumetric
            if (RenderSettings.sun == light)
                b.Append(" \u2600");   // â˜€ sun source
            if (l.IsCameraLight || light.GetComponent<CameraFollower>() != null)
                b.Append(" [cam]");
            return b.ToString();
        }

        protected override void Pull(SceneLight l)
        {
            Light light = l.Light;
            _color.Value = l.Color;
            _intensity.Value = l.Intensity;
            _indirect.Value = light.bounceIntensity;
            if (_sun != null)
                _sun.Value = RenderSettings.sun == light;
            if (_cameraLight != null)
                _cameraLight.Value = light.GetComponent<CameraFollower>() != null;
            if (_pitch != null)
            {
                Vector2 r = l.Rotation;
                _pitch.Value = Mathf.Clamp(r.x, -90f, 90f);
                _yaw.Value = r.y;
            }
            if (_range != null)
                _range.Value = l.Range;
            if (_angle != null)
                _angle.Value = l.SpotAngle;
            _shadows.Value = l.Shadows;
            _strength.Value = light.shadowStrength;
            _bias.Value = light.shadowBias;
            _normalBias.Value = light.shadowNormalBias;
            _nearPlane.Value = light.shadowNearPlane;
            ShadowResolutionKeeper keeper = light.GetComponent<ShadowResolutionKeeper>();
            int res = keeper != null ? keeper.Resolution : light.shadowCustomResolution;
            _resolution.Value = System.Enum.IsDefined(typeof(Resolution), res) ? (Resolution)res : Resolution.Default;
            _renderMode.Value = light.renderMode;
            _cullingMask.Value = light.cullingMask;
            _name.Value = l.Studio != null && l.Studio.treeNodeObject != null ? l.Studio.treeNodeObject.textName : "";
            if (_cookie != null)
            {
                Cookie tag = light.GetComponent<Cookie>();
                _cookie.Value = tag != null ? tag.Name : "";
            }

            VolumetricLight v = light.GetComponent<VolumetricLight>();
            _volumetric.Value = v != null && v.enabled;
            if (v == null)
            {
                foreach (Param p in new Param[] { _samples, _scattering, _extinction, _skyExtinction, _mieG, _heightFog, _heightScale, _groundLevel,
                    _noise, _noiseScale, _noiseIntensity, _noiseOffset, _noiseVelocity, _rayLength })
                    p.Reset();
                return;
            }
            _samples.Value = v.SampleCount;
            _scattering.Value = v.ScatteringCoef;
            _extinction.Value = v.ExtinctionCoef;
            _skyExtinction.Value = v.SkyboxExtinctionCoef;
            _mieG.Value = v.MieG;
            _heightFog.Value = v.HeightFog;
            _heightScale.Value = v.HeightScale;
            _groundLevel.Value = v.GroundLevel;
            _noise.Value = v.Noise;
            _noiseScale.Value = v.NoiseScale;
            _noiseIntensity.Value = v.NoiseIntensity;
            _noiseOffset.Value = v.NoiseIntensityOffset;
            _noiseVelocity[0] = v.NoiseVelocity.x;
            _noiseVelocity[1] = v.NoiseVelocity.y;
            _rayLength.Value = v.MaxRayLength;
        }

        protected override void Push(SceneLight l)
        {
            Light light = l.Light;
            if (l.Color != _color.Value)
                l.Color = _color.Value;
            if (Mathf.Approximately(l.Intensity, _intensity.Value) == false)
                l.Intensity = _intensity.Value;
            light.bounceIntensity = _indirect.Value;
            if (_sun != null)
            {
                if (_sun.Value)
                    RenderSettings.sun = light;
                else if (RenderSettings.sun == light)
                    RenderSettings.sun = null;
            }
            if (_cameraLight != null)
                CameraFollower.Set(light, l.Studio, _cameraLight.Value);
            if (_pitch != null)
            {
                Vector2 r = l.Rotation;
                if (Mathf.Abs(Mathf.DeltaAngle(r.x, _pitch.Value)) > 0.01f || Mathf.Abs(Mathf.DeltaAngle(r.y, _yaw.Value)) > 0.01f)
                    l.Rotation = new Vector2(_pitch.Value, _yaw.Value);
            }
            if (_range != null && Mathf.Approximately(l.Range, _range.Value) == false)
                l.Range = _range.Value;
            if (_angle != null && Mathf.Approximately(l.SpotAngle, _angle.Value) == false)
                l.SpotAngle = _angle.Value;
            if (l.Shadows != _shadows.Value)
                l.Shadows = _shadows.Value;
            light.shadowStrength = _strength.Value;
            light.shadowBias = _bias.Value;
            light.shadowNormalBias = _normalBias.Value;
            light.shadowNearPlane = _nearPlane.Value;
            ShadowResolutionKeeper.Set(light, (int)_resolution.Value);
            light.renderMode = _renderMode.Value;
            light.cullingMask = _cullingMask.Value;
            if (l.Studio != null && l.Studio.treeNodeObject != null && _name.Value.Length > 0 && l.Studio.treeNodeObject.textName != _name.Value)
                l.Studio.treeNodeObject.textName = _name.Value;
            if (_cookie != null)
                Cookie.Set(light, _cookie.Value, _cookie.Path);

            VolumetricLight v = light.GetComponent<VolumetricLight>();
            if (_volumetric.Value == false)
            {
                if (v != null)
                    v.enabled = false;
                return;
            }
            if (v == null)
                v = light.gameObject.AddComponent<VolumetricLight>();
            v.SampleCount = (int)_samples.Value;
            v.ScatteringCoef = _scattering.Value;
            v.ExtinctionCoef = _extinction.Value;
            v.SkyboxExtinctionCoef = _skyExtinction.Value;
            v.MieG = _mieG.Value;
            v.HeightFog = _heightFog.Value;
            v.HeightScale = _heightScale.Value;
            v.GroundLevel = _groundLevel.Value;
            v.Noise = _noise.Value;
            v.NoiseScale = _noiseScale.Value;
            v.NoiseIntensity = _noiseIntensity.Value;
            v.NoiseIntensityOffset = _noiseOffset.Value;
            v.NoiseVelocity = new Vector2(_noiseVelocity[0], _noiseVelocity[1]);
            v.MaxRayLength = _rayLength.Value;
            v.enabled = true;
        }

        public override void Update(RenderContext context)
        {
            base.Update(context);
            FollowStudioSelection();
        }

        /// <summary>A light selected in Studio's workspace becomes the selected one here (Graphics' "Sync Select").</summary>
        private static OCILight _studioPick;
        private static int _studioPickFrame = -1;

        /// <summary>The light selected in Studio's workspace, looked up once a frame for the three light lists.</summary>
        private static OCILight StudioPick()
        {
            if (_studioPickFrame != Time.frameCount)
            {
                _studioPickFrame = Time.frameCount;
                _studioPick = null;
                foreach (ObjectCtrlInfo info in StudioAPI.GetSelectedObjects())
                {
                    _studioPick = info as OCILight;
                    if (_studioPick != null)
                        break;
                }
            }
            return _studioPick;
        }

        private void FollowStudioSelection()
        {
            if (StudioAPI.InsideStudio == false || Plugin.Instance.SyncLightSelection.Value == false)
                return;
            OCILight picked = StudioPick();
            if (ReferenceEquals(picked, _studioSelection))
                return;
            _studioSelection = picked;
            if (picked == null || picked.light == null || picked.light.type != _type)
                return;
            SceneLight match = Objects.FirstOrDefault(l => l.Studio == picked && l.Alive);
            if (match == null)
            {
                Refresh();
                match = Objects.FirstOrDefault(l => l.Studio == picked);
            }
            if (match != null)
            {
                Selected = match;
                StudioPicked?.Invoke(this);
            }
        }

        /// <summary>Clicking a light in the list selects it in the Studio workspace too (the other half of the sync).</summary>
        public override void SelectInStudio(int index)
        {
            if (StudioAPI.InsideStudio == false || Plugin.Instance.SyncLightSelection.Value == false)
                return;
            if (index < 0 || index >= ObjectCount)
                return;
            SceneLight light = Objects[index];
            OCILight oci = light.Studio;
            if (oci == null || oci.treeNodeObject == null)
                return;
            _studioSelection = oci;   // the selection change that follows is already this one
            global::Studio.Studio.Instance.treeNodeCtrl.SelectSingle(oci.treeNodeObject, true);
        }

        private void SetAll(bool on)
        {
            Refresh();
            foreach (SceneLight l in Objects)
                l.On = on;
            Refresh();
        }

        private void AddStudioLight()
        {
            // Studio's own numbering: 0 directional, 1 point, 2 spot.
            int no = _type == LightType.Directional ? 0 : _type == LightType.Point ? 1 : 2;
            global::Studio.Studio.Instance.AddLight(no);
            Refresh();
            if (ObjectCount > 0)
                SelectedIndex = ObjectCount - 1;
        }
    }

    /// <summary>
    /// The cookie this plugin put on a light, by name, and the cookie the light had before, put back
    /// when it is cleared (Graphics' CookieTextureManager). A spot cookie is a picture made white
    /// with its brightness - or its transparency, when it has some - as the alpha the light reads; a
    /// point cookie is a cubemap, from a strip of six faces or one picture on every face.
    /// </summary>
    internal sealed class Cookie : MonoBehaviour
    {
        public string Name = "";
        private Texture _original;
        private static readonly System.Collections.Generic.Dictionary<string, Texture> _cache = new System.Collections.Generic.Dictionary<string, Texture>();

        public static void Set(Light light, string name, string path)
        {
            Cookie tag = light.GetComponent<Cookie>();
            if (string.IsNullOrEmpty(name) || path == null)
            {
                if (tag != null)
                {
                    light.cookie = tag._original;
                    Destroy(tag);
                }
                return;
            }
            if (tag != null && tag.Name == name)
                return;
            Texture texture = Load(path, light.type == LightType.Point);
            if (texture == null)
                return;
            if (tag == null)
            {
                tag = light.gameObject.AddComponent<Cookie>();
                tag._original = light.cookie;
            }
            tag.Name = name;
            light.cookie = texture;
        }

        private static Texture Load(string path, bool cube)
        {
            string key = (cube ? "cube|" : "2d|") + path;
            Texture cached;
            if (_cache.TryGetValue(key, out cached) && cached != null)
                return cached;
            Texture result = null;
            Texture2D tex = null;
            try
            {
                byte[] bytes = System.IO.File.ReadAllBytes(path);
                tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (tex.LoadImage(bytes))
                    result = cube ? (Texture)ToCubemap(tex) : ToCookie(tex);
            }
            catch (System.Exception e) when (e is System.IO.IOException || e is System.UnauthorizedAccessException)
            {
                Plugin.Logger.LogWarning("Cookie " + path + ": " + e.Message);
            }
            finally
            {
                if (tex != null && result != tex)
                    Destroy(tex);
            }
            _cache[key] = result;
            return result;
        }

        private static Texture2D ToCookie(Texture2D tex)
        {
            Color[] pixels = tex.GetPixels();
            bool transparent = System.Array.Exists(pixels, p => p.a < 0.99f);
            for (int i = 0; i < pixels.Length; ++i)
                pixels[i] = new Color(1f, 1f, 1f, transparent ? pixels[i].a : pixels[i].grayscale);
            tex.SetPixels(pixels);
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            return tex;
        }

        private static Cubemap ToCubemap(Texture2D src)
        {
            int face = src.height;
            var cube = new Cubemap(face, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            CubemapFace[] faces = { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ };
            bool strip = src.width == face * 6;
            Color[] all = strip ? null : src.GetPixels();
            for (int i = 0; i < 6; ++i)
                cube.SetPixels(strip ? src.GetPixels(i * face, 0, face, face) : all, faces[i]);
            cube.Apply();
            return cube;
        }
    }

    /// <summary>
    /// Keeps a light's custom shadow resolution: Studio and the game reset it when they touch the
    /// light, so it is put back every frame (Graphics' CustomShadowResolutionHandler).
    /// </summary>
    internal sealed class ShadowResolutionKeeper : MonoBehaviour
    {
        public int Resolution = -1;
        private Light _light;

        public static void Set(Light light, int resolution)
        {
            ShadowResolutionKeeper keeper = light.GetComponent<ShadowResolutionKeeper>();
            if (keeper == null)
            {
                if (resolution < 0)
                {
                    light.shadowCustomResolution = -1;
                    return;
                }
                keeper = light.gameObject.AddComponent<ShadowResolutionKeeper>();
            }
            keeper.Resolution = resolution;
            light.shadowCustomResolution = resolution;
        }

        private void LateUpdate()
        {
            if (_light == null)
                _light = GetComponent<Light>();
            if (_light != null && _light.shadowCustomResolution != Resolution)
                _light.shadowCustomResolution = Resolution;
        }
    }

    /// <summary>
    /// Turns a Studio light with the camera, keeping the angle its guide object gives it relative to
    /// the camera (Graphics' additional camera light).
    /// </summary>
    internal sealed class CameraFollower : MonoBehaviour
    {
        private Light _light;
        private OCILight _studio;
        private Quaternion _originalRotation;
        private Vector3 _originalPosition;

        public static void Set(Light light, OCILight studio, bool on)
        {
            CameraFollower follower = light.GetComponent<CameraFollower>();
            if (on && follower == null)
            {
                follower = light.gameObject.AddComponent<CameraFollower>();
                follower._light = light;
                follower._studio = studio;
            }
            else if (on == false && follower != null)
                Destroy(follower);
        }

        private void OnEnable()
        {
            _originalPosition = transform.position;
            _originalRotation = transform.rotation;
        }

        private void LateUpdate()
        {
            Camera camera = Camera.main;
            if (_light == null || camera == null)
                return;
            Vector3 offset = _studio != null ? _studio.guideObject.changeAmount.rot : _originalRotation.eulerAngles;
            _light.transform.rotation = Quaternion.Euler(camera.transform.rotation.eulerAngles - offset);
            if (_light.type == LightType.Spot)
                _light.transform.position = camera.transform.position + (_studio != null ? _studio.guideObject.changeAmount.pos : _originalPosition);
        }

        private void OnDisable()
        {
            transform.position = _originalPosition;
            transform.rotation = _originalRotation;
        }
    }
}
