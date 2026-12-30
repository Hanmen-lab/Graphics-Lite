using HS2PostProcessing.Core;
using UnityEngine;
using StandardFog = UnityStandardAssets.ImageEffects.GlobalFog;

namespace HS2PostProcessing.Modules
{
    /// <summary>
    /// Unity's Standard Assets height and distance fog (the game's GlobalFog image effect), as
    /// Graphics' Global Fog: on the main camera, after the post-processing stack, coloured and shaped
    /// by RenderSettings' fog colour and mode. Off disables it and puts back the map's fog colour and
    /// mode, which Graphics left changed.
    /// </summary>
    internal sealed class GlobalFog : Module
    {
        public enum Mode { Linear = 1, Exponential = 2, ExponentialSquared = 3 }

        public override string Id => "GlobalFog";
        public override string Name => "Global Fog";
        public override Tab Tab => Tab.Environment;
        public override string Sub => "Fog";

        private readonly BoolParam _distance, _excludeFar, _radial;
        private readonly FloatParam _height, _heightDensity, _start;
        private readonly ColorParam _color;
        private readonly ChoiceParam<Mode> _mode;

        private StandardFog _fog;
        private bool _added, _saved;
        private Color _mapColor;
        private FogMode _mapMode;

        public GlobalFog()
        {
            Switch(false);
            _color = Add(new ColorParam("Color", new Color(0.5f, 0.5f, 0.5f), tooltip: "The fog's colour (RenderSettings, so the map's own fog takes it too)."));
            _mode = Add(new ChoiceParam<Mode>("Mode", Mode.ExponentialSquared, new[] { Mode.Linear, Mode.Exponential, Mode.ExponentialSquared },
                new[] { "Linear", "Exp", "Exp²" }, tooltip: "How the fog thickens with distance."));
            _height = Add(new FloatParam("Height", 25f, 1f, 100f, "0", tooltip: "The height the fog reaches up to.")).Under("Height fog");
            _heightDensity = Add(new FloatParam("HeightDensity", 1f, 0.001f, 10f, label: "Height Density", tooltip: "How quickly the fog thins out above the ground."));
            _distance = Add(new BoolParam("DistanceFog", false, "Distance Fog", "Also fogs by distance from the camera.")).Under("Distance fog");
            _start = Add(new FloatParam("StartDistance", 0f, 0f, 100f, "0", label: "Start Distance", tooltip: "Where the distance fog begins."));
            _radial = Add(new BoolParam("RadialDistance", true, "Radial Distance", "Measures distance from the camera rather than from its plane, so the edges of the frame are not fogged less."));
            _excludeFar = Add(new BoolParam("ExcludeFarPixels", true, "Exclude Sky", "Leaves the sky (the far plane) unfogged.")).Adv();
        }

        public override void Apply(RenderContext context)
        {
            Camera camera = context.Camera;
            if (Enabled.Value == false || camera == null)
            {
                Off(camera);
                return;
            }
            if (_fog == null || _fog.gameObject != camera.gameObject)
            {
                Off(null);
                _fog = camera.GetComponent<StandardFog>();
                _added = _fog == null;
                if (_added)
                    _fog = camera.gameObject.AddComponent<StandardFog>();
                if (_fog.fogShader == null)
                    _fog.fogShader = Shader.Find("Hidden/GlobalFog");
            }
            if (_saved == false)
            {
                _saved = true;
                _mapColor = RenderSettings.fogColor;
                _mapMode = RenderSettings.fogMode;
            }
            _fog.enabled = true;
            _fog.heightFog = true;
            _fog.distanceFog = _distance.Value;
            _fog.excludeFarPixels = _excludeFar.Value;
            _fog.useRadialDistance = _radial.Value;
            _fog.height = _height.Value;
            _fog.heightDensity = _heightDensity.Value;
            _fog.startDistance = _start.Value;
            RenderSettings.fogColor = _color.Value;
            RenderSettings.fogMode = (FogMode)_mode.Value;
        }

        public override void Update(RenderContext context)
        {
            // A new camera: put the fog on it.
            if (Enabled.Value && _fog == null || _fog != null && context.Camera != null && _fog.gameObject != context.Camera.gameObject)
                Dirty = true;
            // The fog colour and mode are RenderSettings globals and the map writes them as it loads, so
            // the scene's own are put back every frame - see RenderQuality.Update for why a difference is
            // somebody else's write and not the user's own edit.
            if (Enabled.Value && _fog != null && _fog.enabled
                && (RenderSettings.fogColor != _color.Value || RenderSettings.fogMode != (FogMode)_mode.Value))
                Dirty = true;
        }

        public override string Notice(RenderContext context)
        {
            if (Enabled.Value && _fog != null && _fog.fogShader == null)
                return "The game's fog shader (Hidden/GlobalFog) was not found.";
            return null;
        }

        /// <summary>
        /// Same rule as the ambient in Environment.cs: the map's fog colour and mode were saved when
        /// this module took over, and a look from another scene must not put that scene's back over this
        /// one's. Dropped rather than written, so the map's own fog stands until the new look says
        /// otherwise.
        /// </summary>
        protected override void OnLookReset()
        {
            _saved = false;
        }

        private void Off(Camera camera)
        {
            StandardFog previous = _fog;
            if (previous != null)
            {
                if (_added)
                    Object.Destroy(previous);
                else
                    previous.enabled = false;
            }
            _fog = null;
            _added = false;
            // Studio's own SystemButtonCtrl.FogInfo enables the game's GlobalFog component on
            // MainCamera whenever a scene's SceneInfo has enableFog = true. Turn that component off
            // when the look disables GlobalFog (as Graphics' GlobalFogManager did), even if this
            // module never enabled it on this camera.
            if (camera != null)
            {
                StandardFog existing = camera.GetComponent<StandardFog>();
                if (existing != null && existing != previous && existing.enabled)
                    existing.enabled = false;
            }
            if (_saved)
            {
                RenderSettings.fogColor = _mapColor;
                RenderSettings.fogMode = _mapMode;
                _saved = false;
            }
        }
    }
}
