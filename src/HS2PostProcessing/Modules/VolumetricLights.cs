using HS2PostProcessing.Core;
using HS2PostProcessing.Effects;
using UnityEngine;

namespace HS2PostProcessing.Modules
{
    // AI-Shoujo's own assembly has types of these names outside any namespace, and those would win
    // over a using directive; an alias inside the namespace keeps them this plugin's in both games.
    using VolumetricLight = HS2PostProcessing.Effects.VolumetricLight;
    using VolumetricLightRenderer = HS2PostProcessing.Effects.VolumetricLightRenderer;

    /// <summary>
    /// The renderer of Graphics' volumetric lights (light shafts in the air) on the main camera.
    /// Which lights scatter, and how, is set per light in the light lists; this is the pass that
    /// draws them all.
    /// </summary>
    internal sealed class VolumetricLights : Module
    {
        public override string Id => "VolumetricLights";
        public override string Name => "Volumetric Lights";
        public override Tab Tab => Tab.Lights;
        public override string Sub => "Volumetrics";

        private readonly ChoiceParam<VolumetricLightRenderer.VolumetricResolution> _resolution;
        private readonly BoolParam _blur, _visualize;
        private VolumetricLightRenderer _renderer;

        public VolumetricLights()
        {
            Switch(false);
            _resolution = Add(new ChoiceParam<VolumetricLightRenderer.VolumetricResolution>("Resolution", VolumetricLightRenderer.VolumetricResolution.Half,
                new[] { VolumetricLightRenderer.VolumetricResolution.Full, VolumetricLightRenderer.VolumetricResolution.Half, VolumetricLightRenderer.VolumetricResolution.Quarter },
                new[] { "Full", "Half", "Quarter" }, tooltip: "The size the light in the air is rendered at; Half and Quarter are blurred back up."));
            _blur = Add(new BoolParam("BilateralBlur", true, "Bilateral Blur", "Smooths the scattered light without bleeding over edges."));
            _visualize = Add(new BoolParam("Visualize", false, "Show Light Only", "Shows only the scattered light, to tune it.")).Adv();
        }

        /// <summary>A still renders the light in the air at full size, 32 samples a light (Hi-Res Volumetrics).</summary>
        public override void Capture(CaptureScope c)
        {
            if (Enabled.Value == false || c.Quality.HiResVolumetrics == false || c.Video)
                return;
            c.Set(_resolution, VolumetricLightRenderer.VolumetricResolution.Full);
            foreach (VolumetricLight v in Object.FindObjectsOfType<VolumetricLight>())
            {
                if (v.enabled == false)
                    continue;
                VolumetricLight light = v;
                int was = light.SampleCount;
                light.SampleCount = 32;
                c.Undo(() =>
                {
                    if (light != null)
                        light.SampleCount = was;
                });
            }
        }

        public override void Apply(RenderContext context)
        {
            Camera camera = context.Camera;
            if (Enabled.Value == false || camera == null)
            {
                if (_renderer != null)
                    _renderer.enabled = false;
                return;
            }
            if (_renderer == null || _renderer.gameObject != camera.gameObject)
            {
                if (_renderer != null)
                    _renderer.enabled = false;
                _renderer = camera.GetComponent<VolumetricLightRenderer>() ?? camera.gameObject.AddComponent<VolumetricLightRenderer>();
            }
            _renderer.Resolution = _resolution.Value;
            _renderer.UseBilateralBlur = _blur.Value;
            _renderer.VisualizeLightTexture = _visualize.Value;
            _renderer.enabled = true;

            // This renderer is added when the look is applied, which on a fresh load is before the map's
            // own lights exist - so if it gathers the lights once and keeps that list, the pass renders
            // the wrong set of them. That is a glow behind a character that a reload puts right. Toggling
            // it is what makes it gather them again, and the log says how many it has to work with.
            Object[] all = Object.FindObjectsOfType(typeof(VolumetricLight));
            if (all.Length > _seen && _renderer.enabled)
            {
                _renderer.enabled = false;
                _renderer.enabled = true;
            }
            _seen = all.Length;
            Report(all);
        }

        /// <summary>The lights the volumetric pass has to work with, said when that changes.</summary>
        private void Report(Object[] all)
        {
            int scattering = 0;
            foreach (Object o in all)
            {
                var light = o as VolumetricLight;
                if (light != null && light.enabled && light.gameObject.activeInHierarchy)
                    ++scattering;
            }
            string line = scattering + "/" + all.Length;
            if (line == _reported)
                return;
            _reported = line;
            Plugin.Logger.LogDebug("Volumetric lights: renderer " + (_renderer != null && _renderer.enabled ? "on" : "off")
                + ", " + scattering + " scattering of " + all.Length + " in the scene.");
        }

        /// <summary>The light count last seen, so new lights re-arm the renderer once each.</summary>
        private int _seen;
        /// <summary>What the last report said, so only a change is logged.</summary>
        private string _reported;

        public override void Update(RenderContext context)
        {
            if (Enabled.Value && context.Camera != null && (_renderer == null || _renderer.gameObject != context.Camera.gameObject))
                Dirty = true;
        }

        public override string Notice(RenderContext context)
        {
            if (Enabled.Value && System.Array.Exists(Object.FindObjectsOfType<VolumetricLight>(), v => v.enabled) == false)
                return "No light scatters yet: switch Volumetric on for a light in its list.";
            return null;
        }
    }
}
