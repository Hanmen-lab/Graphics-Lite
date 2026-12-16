using HS2PostProcessing.Core;
using LuxWater;
using UnityEngine;

namespace HS2PostProcessing.Modules
{
    /// <summary>
    /// What the camera does below LuxWater water (the game's own water, on water maps), as
    /// Graphics' Underwater settings set it: underwater fog and lighting, a blur, the trigger that
    /// tells LuxWater when the camera goes under, and the sun it lights the water with.
    /// </summary>
    internal sealed class Underwater : Module
    {
        public override string Id => "Underwater";
        public override string Name => "Underwater";
        public override Tab Tab => Tab.Environment;
        public override string Sub => "Water";

        private readonly FieldBinding<LuxWater_UnderWaterRendering> _rendering = new FieldBinding<LuxWater_UnderWaterRendering>();
        private readonly FieldBinding<LuxWater_UnderWaterBlur> _blurFields = new FieldBinding<LuxWater_UnderWaterBlur>();
        private readonly BoolParam _blur, _trigger, _connectSun;
        private readonly CameraComponent<LuxWater_UnderWaterRendering> _renderer = new CameraComponent<LuxWater_UnderWaterRendering>();
        private readonly CameraComponent<LuxWater_UnderWaterBlur> _blurrer = new CameraComponent<LuxWater_UnderWaterBlur>();
        private readonly CameraComponent<LuxWater_WaterVolumeTrigger> _triggerer = new CameraComponent<LuxWater_WaterVolumeTrigger>();
        private Light _sun;

        public Underwater()
        {
            Switch(false);
            Add(_rendering.Bind(new BoolParam("EnableDeepwaterLighting", false, "Deep Water Lighting", "Darkens light with depth below the surface."), "EnableDeepwaterLighting"));
            Add(_rendering.Bind(new FloatParam("DefaultWaterSurfacePosition", 0f, -100f, 100f, "0.00", "Surface Height"), "DefaultWaterSurfacePosition"));
            Add(_rendering.Bind(new FloatParam("DirectionalLightingFadeRange", 64f, 0f, 256f, "0", "Light Fade Range"), "DirectionalLightingFadeRange"));
            Add(_rendering.Bind(new FloatParam("FogLightingFadeRange", 64f, 0f, 256f, "0", "Fog Fade Range"), "FogLightingFadeRange"));
            BoolParam fog = Add(_rendering.Bind(new BoolParam("EnableAdvancedDeferredFog", false, "Advanced Deferred Fog"), "EnableAdvancedDeferredFog")).Adv();
            Add(_rendering.Bind(new FloatParam("FogDepthShift", 1f, 0f, 10f, label: "Fog Depth Shift"), "FogDepthShift")).Adv().When(() => fog.Value);
            Add(_rendering.Bind(new FloatParam("FogEdgeBlending", 0.125f, 0f, 1f, "0.000", "Fog Edge Blending"), "FogEdgeBlending")).Adv().When(() => fog.Value);

            _blur = Add(new BoolParam("Blur", false, tooltip: "Blurs the picture while the camera is under water.")).Under("Blur");
            Add(_blurFields.Bind(new FloatParam("BlurSpread", 0.6f, 0f, 3f, label: "Spread"), "blurSpread")).When(() => _blur.Value);
            Add(_blurFields.Bind(new FloatParam("BlurDownSample", 4f, 1f, 8f, "0", "Downsample"), "blurDownSample")).When(() => _blur.Value);
            Add(_blurFields.Bind(new FloatParam("BlurIterations", 4f, 1f, 8f, "0", "Iterations"), "blurIterations")).When(() => _blur.Value);

            _trigger = Add(new BoolParam("VolumeTrigger", false, "Volume Trigger", "Lets LuxWater's water volumes tell when the camera goes under.")).Under("Camera");
            _connectSun = Add(new BoolParam("ConnectSun", false, "Use the Sun", "Lights the water with the scene's sun light (the Sun Source of the lights)."));
        }

        public override void Apply(RenderContext context)
        {
            bool on = Enabled.Value;
            LuxWater_UnderWaterRendering r = _renderer.Sync(context, on);
            if (r != null)
            {
                _rendering.Push(r);
                ConnectSun(r);
                r.enabled = true;
            }
            LuxWater_UnderWaterBlur b = _blurrer.Sync(context, on && _blur.Value);
            if (b != null)
            {
                _blurFields.Push(b);
                b.enabled = true;
            }
            LuxWater_WaterVolumeTrigger t = _triggerer.Sync(context, on && _trigger.Value);
            if (t != null)
                t.enabled = true;
        }

        public override void Update(RenderContext context)
        {
            if (_renderer.Stale(context, Enabled.Value))
                Dirty = true;
            // Follows the sun when another light becomes it.
            if (Enabled.Value && _connectSun.Value && RenderSettings.sun != _sun && _renderer.Component != null)
                ConnectSun(_renderer.Component);
        }

        private void ConnectSun(LuxWater_UnderWaterRendering r)
        {
            _sun = RenderSettings.sun;
            if (_connectSun.Value && _sun != null)
            {
                r.Sun = _sun.transform;
                r.SunLight = _sun;
            }
        }
    }
}
