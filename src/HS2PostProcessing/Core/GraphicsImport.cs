using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using MessagePack;

namespace HS2PostProcessing.Core
{
    /// <summary>
    /// Reads the look a Graphics (ore.graphics) scene carries and writes it as this plugin's preset
    /// text, for the features both have. Graphics serialises its Preset struct with MessagePack, keyed
    /// by member name, so it reads back as plain maps without Graphics' assembly; PPv2 values come
    /// wrapped as { value, overrideState }.
    ///
    /// Anything Graphics has and this plugin does not (yet) is skipped. Keys and choice names written
    /// here are the modules' own, so this is the one place that knows both formats.
    /// </summary>
    internal static class GraphicsImport
    {
        public static string ToPreset(byte[] bytes, bool legacyDofTarget = false)
        {
            var root = MessagePackSerializer.Deserialize<object>(bytes) as Dictionary<object, object>;
            if (root == null)
                return null;

            _root = root;
            _volume.Clear();
            var b = new Writer();
            object camera = Get(root, "camera"), pp = Get(root, "pp"), global = Get(root, "global"), lights = Get(root, "lights");

            // ---- Camera
            b.Section("Camera");
            int path = Int(Get(camera, "RenderingPath"), -2);
            b.Choice("RenderingPath", path == 1 ? "Forward" : path == 3 ? "Deferred" : "Game");
            b.Bool("HDR", Get(camera, "HDR"));
            // Graphics saved the live clip planes and set them back on load.
            if (Get(camera, "NearClipPlane") != null)
            {
                b.Line("ClipPlanes", "true");
                b.Float("NearClip", Get(camera, "NearClipPlane"));
                b.Float("FarClip", Get(camera, "FarClipPlane"));
            }
            b.Bool("OcclusionCulling", Get(camera, "OcculsionCulling"));
            b.Bool("DepthTexture", Get(camera, "DepthTexture"));
            // Graphics' camera settings are properties that set the live camera as they are read back,
            // so the scene's clear flags, background colour, field of view, physical camera and dynamic
            // resolution all took effect on load. When the scene also carries a cubemap skybox, however,
            // Graphics' SkyboxManager.LoadTexture ran afterwards and ApplySkybox() unconditionally forced
            // CameraSettings.ClearFlag = Skybox over whatever ClearFlag was saved on the camera.
            string skyCube = Get(Get(root, "skybox"), "selectedCubeMap") as string;
            bool hasSkybox = string.IsNullOrWhiteSpace(skyCube) == false && skyCube != "No skybox";
            if (hasSkybox)
            {
                b.Choice("Background", "Sky");
            }
            else
            {
                switch (Int(Get(camera, "ClearFlag"), 0))
                {
                    case 1: b.Choice("Background", "Sky"); break;
                    case 2: b.Choice("Background", "Color"); break;
                    case 3: b.Choice("Background", "Depth"); break;
                    case 4: b.Choice("Background", "Nothing"); break;
                }
            }
            b.Color("BackgroundColor", Get(camera, "BackgroundColor"));
            if (IsNumber(Get(camera, "Fov")))
            {
                b.Line("SetFov", "true");
                b.Float("Fov", Get(camera, "Fov"));
            }
            b.Bool("PhysicalCamera", Get(camera, "PhysicalCamera"));
            b.Bool("DynamicResolution", Get(camera, "DynamicResolution"));

            // ---- The default reflection: RenderSettings properties, set the same way on load.
            if (lights != null && Get(lights, "ReflectionIntensity") != null)
            {
                b.Section("EnvironmentReflections");
                b.Line("Enabled", "true");
                b.Choice("Source", Int(Get(lights, "ReflectionMode"), 0) == 1 ? "Custom" : "Skybox");
                b.Float("Intensity", Get(lights, "ReflectionIntensity"));
                b.Float("Bounces", Get(lights, "ReflectionBounces"));
                int size = Int(Get(lights, "ReflectionResolution"), 128);
                b.Choice("Resolution", size >= 2048 ? "R2048" : size >= 1024 ? "R1024" : size >= 512 ? "R512" : size >= 256 ? "R256" : "R128");
            }
            if (global != null && Get(global, "PixelLightCount") != null)
            {
                b.Section("RenderQuality");
                b.Line("Enabled", "true");
                b.Float("PixelLightCount", Get(global, "PixelLightCount"));
                b.Choice("Anisotropic", Pick(Get(global, "AnisotropicFiltering"), "Disable", "Enable", "ForceEnable"));
                b.Bool("LinearLightIntensity", Get(global, "LightsUseLinearIntensity"));
                b.Bool("LightColorTemperature", Get(global, "LightsUseColorTemperature"));
            }

            // ---- Anti-aliasing
            b.Section("AntiAliasing");
            int aa = Int(Get(pp, "AntialiasingMode"), 2);
            string mode;
            switch (aa)
            {
                case 0: mode = "None"; break;
                case 1: mode = "FastApproximateAntialiasing"; break;
                case 3: mode = "TemporalAntialiasing"; break;
                case 998: mode = "AdvancedUpscaling"; break;
                case 999: mode = "CTAA"; break;
                default: mode = "SubpixelMorphologicalAntialiasing"; break;
            }
            b.Choice("Mode", mode);
            b.Choice("SmaaQuality", Pick(Get(pp, "SMAAQuality"), "Low", "Medium", "High"));
            b.Bool("FxaaFast", Get(pp, "FXAAMode"));
            b.Bool("FxaaKeepAlpha", Get(pp, "FXAAAlpha"));
            b.Float("TaaJitterSpread", Get(pp, "JitterSpread"));
            b.Float("TaaStationaryBlending", Get(pp, "StationaryBlending"));
            b.Float("TaaMotionBlending", Get(pp, "MotionBlending"));
            b.Float("TaaSharpness", Get(pp, "Sharpness"));
            object ctaa = Get(root, "ctaa");
            b.Float("CtaaTemporalStability", Set(ctaa, "TemporalStability"));
            b.Float("CtaaHdrResponse", Set(ctaa, "HdrResponse"));
            b.Float("CtaaEdgeResponse", Set(ctaa, "EdgeResponse"));
            b.Float("CtaaAdaptiveSharpness", Set(ctaa, "AdaptiveSharpness"));
            b.Float("CtaaTemporalJitterScale", Set(ctaa, "TemporalJitterScale"));
            // Graphics' mode, carrying the same meaning as far as a capture goes: it asks the engine to
            // render larger so the pass resolves there (see AntiAliasing.CtaaSupersamples). The names
            // are Graphics' (STANDARD / CINA_SOFT / CINA_ULTRA), which is how a .preset stores them.
            b.Choice("CtaaSupersample", Pick(Get(ctaa, "SupersampleMode"), "Standard", "Soft", "Ultra"));
            object fsr = Get(root, "fsr3");
            b.Choice("FsrQuality", Pick(Get(fsr, "QualityMode"), "NativeAA", "UltraQuality", "Quality", "Balanced", "Performance", "UltraPerformance"));
            b.Bool("FsrSharpen", Get(fsr, "PerformSharpenPass"));
            b.Float("FsrSharpness", Set(fsr, "Sharpness"));
            b.Bool("FsrReactive", Get(fsr, "AutoGenerateReactiveMask"));
            if (fsr != null)
            {
                // Graphics put its own defaults in for every number whose override was not ticked;
                // the pre-exposure's was 0.475, not FSR3's 1.
                b.Float("FsrVelocityFactor", Set(fsr, "VelocityFactor"));
                b.Bool("FsrAutoExposure", Get(fsr, "EnableAutoExposure"));
                b.Float("FsrPreExposure", Set(fsr, "PreExposure") ?? 0.475f);
                b.Float("FsrReactiveScale", Set(fsr, "Scale"));
                b.Float("FsrReactiveCutoff", Set(fsr, "CutoffThreshold"));
                b.Float("FsrReactiveBinary", Set(fsr, "BinaryValue"));
                if (IsNumber(Get(fsr, "Flags")))
                {
                    int flags = Int(Get(fsr, "Flags"), 13);
                    b.Line("FsrReactiveTonemap", (flags & 1) != 0 ? "true" : "false");
                    b.Line("FsrReactiveInverseTonemap", (flags & 2) != 0 ? "true" : "false");
                    b.Line("FsrReactiveThreshold", (flags & 4) != 0 ? "true" : "false");
                    b.Line("FsrReactiveComponentsMax", (flags & 8) != 0 ? "true" : "false");
                }
                b.Bool("FsrTransparency", Get(fsr, "AutoGenerateTransparencyAndComposition"));
                b.Float("FsrTcThreshold", Set(fsr, "AutoTcThreshold"));
                b.Float("FsrTcScale", Set(fsr, "AutoTcScale"));
                b.Float("FsrTcReactiveScale", Set(fsr, "AutoReactiveScale"));
                b.Float("FsrTcReactiveMax", Set(fsr, "AutoReactiveMax"));
            }
            // On by default in Graphics, and only acted on under a temporal anti-aliasing.
            b.Bool("FilterDithering", Get(pp, "FilterDithering") ?? Get(pp, "filterDithering"));
            if (Bool(Get(camera, "MSAA"), false))
            {
                int samples = Int(Get(global, "AntiAliasing"), 0);
                b.Choice("Msaa", samples >= 8 ? "X8" : samples >= 4 ? "X4" : "X2");
            }

            // ---- Post-processing effects that are PPv2's own on both sides
            object ao = Get(pp, "AmbientOcclusion");
            b.Section("AmbientOcclusion");
            b.Bool("Enabled", Get(ao, "enabled"));
            b.Choice("Mode", Pick(Get(ao, "mode"), "ScalableAmbientObscurance", "MultiScaleVolumetricObscurance"));
            b.Float("Intensity", Get(ao, "intensity") ?? 0f);
            b.Float("Thickness", Get(ao, "thicknessModifier"));
            b.Float("Radius", Get(ao, "radius"));
            b.Float("DirectLighting", Get(ao, "directLightingStrength"));
            b.Color("Color", Get(ao, "color"));
            b.Bool("AmbientOnly", Get(ao, "ambientOnly"));
            b.Choice("Quality", Pick(Get(ao, "quality"), "Lowest", "Low", "Medium", "High", "Ultra"));
            b.Float("NoiseFilterTolerance", Get(ao, "noiseFilterTolerance"));
            b.Float("BlurTolerance", Get(ao, "blurTolerance"));
            b.Float("UpsampleTolerance", Get(ao, "upsampleTolerance"));

            // Amplify Occlusion: Graphics took every value as stored.
            object amp = Get(root, "amplifyocc");
            if (amp != null)
            {
                b.Section("AmplifyOcclusion");
                b.Bool("Enabled", Get(amp, "Enabled"));
                b.Choice("ApplyMethod", Pick(Get(amp, "ApplyMethod"), "AfterLighting", "BeforeLighting", "Debug"));
                b.Choice("PerPixelNormals", Pick(Get(amp, "PerPixelNormals"), "None", "Camera", "GBuffer", "OctaEncoded"));
                b.Choice("SampleCount", Pick(Get(amp, "SampleCount"), "Low", "Medium", "High", "VeryHigh"));
                foreach (string key in new[] { "Intensity", "Radius", "PowerExponent", "Bias", "Thickness", "FadeStart", "FadeLength", "FadeToIntensity",
                    "FadeToRadius", "FadeToPowerExponent", "FadeToThickness", "BlurRadius", "BlurPasses", "BlurSharpness", "FilterBlending", "FilterResponse" })
                    b.Float(key, Get(amp, key));
                foreach (string key in new[] { "Downsample", "CacheAware", "MultiBounce", "FadeEnabled", "BlurEnabled", "FilterEnabled" })
                    b.Bool(key, Get(amp, key));
                b.Color("Tint", Get(amp, "Tint"));
                b.Color("FadeToTint", Get(amp, "FadeToTint"));
            }

            // Skin scattering: HSSSS ("deferredRenderer") or the older screen-space SSS ("sss"), one at a time.
            object hssss = Get(root, "deferredRenderer"), sss = Get(root, "sss"), skin = Get(root, "skin");
            if (hssss != null || sss != null)
            {
                b.Section("SkinScattering");
                bool hOn = Bool(Get(hssss, "Enabled"), false), sOn = Bool(Get(sss, "Enabled"), false);
                b.Line("Enabled", hOn || sOn ? "true" : "false");
                b.Line("Engine", sOn && hOn == false ? "SSS" : "HSSSS");
                if (hssss != null)
                {
                    b.Choice("LutProfile", Pick(Get(hssss, "lutProfile"), "none", "nvidia1", "nvidia2"));
                    b.Float("LutIntensity", Set(hssss, "skinLutIntensity"));
                    b.Float("LutBias", Set(hssss, "skinLutBias"));
                    b.Float("LutScale", Set(hssss, "skinLutScale"));
                    b.Float("ShadowLutBias", Set(hssss, "shadowLutBias"));
                    b.Float("ShadowLutScale", Set(hssss, "shadowLutScale"));
                    b.Bool("ScreenSpaceSSS", Get(hssss, "screenSpaceSSS"));
                    b.Float("BlurWeight", Set(hssss, "sssBlurWeight"));
                    b.Float("BlurRadius", Set(hssss, "sssBlurRadius"));
                    b.Float("BlurDepthRange", Set(hssss, "sssBlurDepthRange"));
                    b.Float("NormalTest", Set(hssss, "normalTest"));
                    b.Float("DepthTest", Set(hssss, "depthTest"));
                    b.Float("BlurIterations", Set(hssss, "sssBlurIter"));
                    b.Bool("BlurAlbedo", Get(hssss, "sssBlurAlbedo"));
                    b.Vector("ColorBleed", Get(hssss, "colorBleedWeights"));
                    b.Vector("TransAbsorption", Get(hssss, "transAbsorption"));
                    b.Bool("BakedThickness", Get(hssss, "bakedThickness"));
                    b.Float("TransWeight", Set(hssss, "transWeight"));
                    b.Float("TransShadowWeight", Set(hssss, "transShadowWeight"));
                    b.Float("TransDistortion", Set(hssss, "transDistortion"));
                    b.Float("TransFalloff", Set(hssss, "transFalloff"));
                    b.Float("ThicknessBias", Set(hssss, "thicknessBias"));
                }
                if (sss != null)
                {
                    b.Float("SBlurSize", Get(sss, "BlurSize"));
                    b.Color("SColor", Get(sss, "sssColor"));
                    b.Bool("SProfilePerObject", Get(sss, "ProfilePerObject"));
                    b.Float("SIterations", Get(sss, "ProcessIterations"));
                    b.Float("SShaderIterations", Get(sss, "ShaderIterations"));
                    b.Float("SDownscale", Get(sss, "DownscaleFactor"));
                    b.Float("SMaxDistance", Get(sss, "MaxDistance"));
                    b.Number("SLayers", Get(sss, "LayerBitMask"));
                    b.Bool("SDither", Get(sss, "Dither"));
                    b.Float("SDitherIntensity", Get(sss, "DitherIntensity"));
                    b.Float("SDitherScale", Get(sss, "DitherScale"));
                    b.Float("SDepthTest", Get(sss, "DepthTest"));
                    b.Float("SNormalTest", Get(sss, "NormalTest"));
                    b.Bool("SEdgeDither", Get(sss, "EdgeDitherNoise"));
                    b.Bool("SFixLeaks", Get(sss, "FixPixelLeaks"));
                    b.Float("SEdgeOffset", NonZero(Get(sss, "FixPixelLeaksNormal")));
                    b.Bool("SProfileTest", Get(sss, "ProfileTest"));
                    b.Float("SProfileColorTest", Get(sss, "ProfileColorTest"));
                    b.Float("SProfileRadiusTest", Get(sss, "ProfileRadiusTest"));
                    int view = Int(Get(sss, "ViewBuffer"), 0);
                    b.Choice("SViewBuffer", view == 1 ? "LightingTex" : view == 2 ? "LightingTexBlurred" : view == 3 ? "ProfileTex" : "None");
                }
            }
            if (skin != null)
            {
                b.Section("Skin");
                b.Bool("Enabled", Get(skin, "Enabled"));
                foreach (string key in new[] { "SubsurfaceAlbedoOpacity", "SubsurfaceAlbedoSaturation", "SSSIntensity", "TransAmbient", "TransDirect", "ScatteringScale" })
                    b.Float(key, Set(skin, key));
            }

            // SEGI: every value as stored.
            object segi = Get(root, "segi");
            if (segi != null)
            {
                b.Section("SEGI");
                b.Bool("Enabled", Get(segi, "enabled"));
                int voxels = Int(Get(segi, "voxelResolution"), 256);
                b.Choice("VoxelResolution", voxels <= 128 ? "low" : "high");
                foreach (string key in new[] { "voxelAA", "infiniteBounces", "updateGI", "useBilateralFiltering", "halfResolution", "stochasticSampling",
                    "doReflections", "reflectionDownsampling", "gaussianMipFilter", "sphericalSkylight" })
                    b.Bool(char.ToUpperInvariant(key[0]) + key.Substring(1), Get(segi, key));
                foreach (string key in new[] { "innerOcclusionLayers", "updateGIRateInt", "updateGIRateFloat", "temporalBlendWeight", "cones", "coneTraceSteps",
                    "coneLength", "coneWidth", "coneTraceBias", "occlusionStrength", "nearOcclusionStrength", "occlusionPower", "nearLightGain",
                    "secondaryBounceGain", "reflectionSteps", "reflectionOcclusionPower", "skyReflectionIntensity", "farOcclusionStrength",
                    "farthestOcclusionStrength", "secondaryCones", "secondaryOcclusionStrength", "softSunlight", "skyIntensity", "shadowSpaceSize", "voxelSpaceSize" })
                    b.Float(char.ToUpperInvariant(key[0]) + key.Substring(1), Get(segi, key));
                // The same GI buffer reached a 2.9 picture about twice as strongly as it reaches this
                // plugin's: measured on a 2.9 scene, SEGI's share of the light was half here with every
                // setting, the shader bundle and the SEGI code identical, and matched 2.9 (96-103% over
                // the frame) once the gain was doubled. Where 2.9's second share came from was not found,
                // so a Graphics scene's gain is doubled to look as it did there.
                object gain = Get(segi, "giGain");
                if (IsNumber(gain))
                    b.Float("GiGain", Convert.ToSingle(gain, CultureInfo.InvariantCulture) * 2f);
                b.Color("SkyColor", Get(segi, "skyColor"));
                object mask = Get(segi, "giCullingMask");
                // A LayerMask is stored as a one-element array.
                b.Number("GiCullingMask", mask is object[] one && one.Length > 0 ? one[0] : mask);
                int debug = Int(Get(segi, "debugTools"), 1);
                b.Choice("DebugTools", debug == 2 ? "GI" : debug == 4 ? "Voxels" : debug == 8 ? "SunDepthTexture" : debug == 16 ? "Reflections" : "Off");
            }

            // Radiant GI: numbers and switches fell back to their defaults unless overridden.
            object radiant = Get(root, "radiantgi");
            if (radiant != null)
            {
                b.Section("RadiantGI");
                b.Bool("Enabled", Get(radiant, "Enabled"));
                foreach (string key in new[] { "IndirectIntensity", "Downsampling", "RayCount", "RayMaxLength", "RayMaxSamples", "RaytracerAccuracy", "Thickness",
                    "RayJitter", "RayReuse", "TemporalResponseSpeed", "TemporalDepthRejection", "TemporalChromaThreshold", "Smoothing", "NormalMapInfluence",
                    "BrightnessThreshold", "BrightnessMax", "IndirectMaxSourceBrightness", "IndirectDistanceAttenuation", "Saturation", "SpecularContribution",
                    "SourceBrightness", "GIWeight", "NearCameraAttenuation", "NearFieldObscurance", "NearFieldObscuranceSpread", "NearFieldObscuranceOccluderDistance",
                    "NearFieldObscuranceMaxCameraDistance", "ProbesIntensity", "ReflectiveShadowMapIntensity", "OrganicLight", "OrganicLightThreshold",
                    "OrganicLightSpread", "OrganicLightNormalsInfluence", "DebugDepthMultiplier" })
                    b.Float(key, Set(radiant, key));
                foreach (string key in new[] { "RayBinarySearch", "RayBounce", "FallbackReuseRays", "TemporalReprojection", "FallbackReflectionProbes",
                    "FallbackReflectiveShadowMap", "VirtualEmitters", "OrganicLightDistanceScaling" })
                    b.Bool(key, Set(radiant, key));
                b.Color("NearFieldObscuranceTintColor", Get(radiant, "NearFieldObscuranceTintColor"));
                b.Color("OrganicLightTintColor", Get(radiant, "OrganicLightTintColor"));
                b.Vector("OrganicLightAnimationSpeed", Get(radiant, "OrganicLightAnimationSpeed"));
                b.Bool("LimitToVolumeBounds", Set(radiant, "LimitToVolumeBounds"));
                b.Bool("StencilCheck", Set(radiant, "StencilCheck"));
                b.Float("StencilValue", Set(radiant, "StencilValue"));
                b.Choice("StencilCompareFunction", Pick(Get(radiant, "StencilCompareFunction"),
                    "Disabled", "Never", "Less", "Equal", "LessEqual", "Greater", "NotEqual", "GreaterEqual", "Always"));
                int view = Int(Get(radiant, "DebugView"), 0);
                string[] views = { "None", "Albedo", "Normals", "Specular", "Depth" };
                b.Choice("DebugView", view >= 0 && view < views.Length ? views[view] : view == 20 ? "Raycast" : view == 30 ? "DownscaledHalf"
                    : view == 40 ? "DownscaledQuarter" : view == 41 ? "ReflectiveShadowMap" : view == 50 ? "UpscaleToHalf" : view == 60 ? "TemporalAccumulationBuffer"
                    : view == 70 ? "FinalGI" : "None");
            }

            // Screen raindrops: a PPv2 effect in Graphics' volume.
            object rain = Get(pp, "RaindropEffectSettings");
            if (rain != null)
            {
                b.Section("Raindrop");
                b.Bool("Enabled", Get(rain, "enabled"));
                b.Choice("Status", Pick(Get(rain, "raindropEffectStatus"), "Clear", "Start", "Stop"));
                string[,] map =
                {
                    { "SpawnCount", "spawnCountInEveryFrame" }, { "MaxCount", "raindropMaxCount" }, { "InitSizeSpread", "initSizeSpread" },
                    { "MoveDirAngle", "moveDirAngle" }, { "Gravity", "gravity" }, { "Friction", "frictionForceCoefficient" },
                    { "YVelocitySpread", "yVelocitySpreadCoefficient" }, { "Evaporate", "massEvaporateRate" }, { "SizeShrink", "sizeShrinkRate" },
                    { "TrailDensity", "trailRaindropDensity" }, { "TrailSizeSpread", "trailRaindropSizeSpread" }, { "DropletsRate", "dropletsSpawnRate" },
                    { "WipeRestore", "wipeRestoreSpeed" }, { "BlurIterations", "backgroundBlurIterations" }, { "BlurSize", "blurSize" },
                    { "BlurDownsample", "blurDownSampleCount" }, { "FogBlurIterations", "fogBlurIterations" }, { "FogChangeTime", "fogChangeTime" },
                };
                for (int i = 0; i < map.GetLength(0); ++i)
                    b.Float(map[i, 0], Get(rain, map[i, 1]));
                string[,] vectors =
                {
                    { "SpawnInterval", "spawnInterval" }, { "SizeRange", "raindropSizeRange" }, { "ForceUpdateInterval", "forceUpdateIntervalRange" },
                    { "XVelocity", "xVelocityCoefficientRange" }, { "TrailSizeScale", "trailSizeScaleRange" }, { "TrailDistance", "trailRaindropDistanceRange" },
                    { "DropletSize", "dropletSizeRange" }, { "Refraction", "refraction" }, { "AlphaSmooth", "alphaSmoothRange" },
                };
                for (int i = 0; i < vectors.GetLength(0); ++i)
                    b.Vector(vectors[i, 0], Get(rain, vectors[i, 1]));
                b.Vector3("LightPosition", Get(rain, "lightPosition"));
                b.Bool("EnableFog", Get(rain, "enableFog"));
                b.Color("FogColor", Get(rain, "fogColor"));
                b.Color("RaindropColor", Get(rain, "raindropColor"));
            }

            // Underwater (LuxWater): every value as stored.
            object underwater = Get(root, "underwater");
            if (underwater != null)
            {
                b.Section("Underwater");
                b.Bool("Enabled", Get(underwater, "Enabled"));
                b.Bool("EnableDeepwaterLighting", Get(underwater, "EnableDeepwaterLighting"));
                b.Bool("EnableAdvancedDeferredFog", Get(underwater, "EnableAdvancedDeferredFog"));
                foreach (string key in new[] { "DefaultWaterSurfacePosition", "DirectionalLightingFadeRange", "FogLightingFadeRange", "FogDepthShift", "FogEdgeBlending" })
                    b.Float(key, Get(underwater, key));
                b.Bool("VolumeTrigger", Get(Get(root, "trigger"), "Enabled"));
                b.Bool("ConnectSun", Get(Get(root, "connectSun"), "Enabled"));
            }

            // Rainy: numbers fell back to their defaults unless overridden; switches as stored.
            object rainy = Get(root, "rainy");
            if (rainy != null)
            {
                b.Section("Rainy");
                b.Bool("Enabled", Get(rainy, "enabled"));
                foreach (string key in new[] { "Size", "ShapeScale", "GlobalMultiplier", "SurfaceMultiplier", "ParticlesMultiplier", "MaxEmissionRate",
                    "MaxRainParticles", "SplashDropletAmount", "SplashDropletSize", "SplashDropletSpeed", "LitGlossiness", "LitRefractionStrength",
                    "SubEmitterProbability", "RainDropSize", "RainLengthScale", "RainPlaybackSpeed", "EmitterHeight", "SplashSize", "WaterSmoothness",
                    "RippleStrength", "RippleScale", "RippleDensity", "DropletStrength", "DropletScale", "DropletSpeed", "RaindropStrength",
                    "PuddleFlatness", "Resolution", "HeightBias", "SnapEveryNPixel" })
                    b.Float(key, Set(rainy, key));
                // Graphics has RainDropSize (the falling drops) and RaindropSize (drops on surfaces); keys here ignore case.
                b.Float("SurfaceRaindropSize", Set(rainy, "RaindropSize"));
                foreach (string key in new[] { "SplashDroplets", "LitRain", "ScreenSpaceWetness", "RaindropFlipY", "AutoTransparentWetness",
                    "FlipCollisionX", "FlipCollisionY", "SnapToCamera" })
                    b.Bool(key, Get(rainy, key));
                b.Float("WetnessDebugMode", Get(rainy, "WetnessDebugMode"));
                b.Number("WetnessExcludeLayers", Get(rainy, "WetnessExcludeLayers"));
                object vx = Set(rainy, "RainVelocityX"), vy = Set(rainy, "RainVelocityY"), vz = Set(rainy, "RainVelocityZ");
                if (vx != null || vy != null || vz != null)
                    b.Line("RainVelocity", string.Join(", ", new[] { vx ?? 0f, vy ?? -80f, vz ?? 0f }.Select(v => Convert.ToSingle(v, CultureInfo.InvariantCulture).ToString("R", CultureInfo.InvariantCulture)).ToArray()));
                b.Color("TintColor", Get(rainy, "TintColor"));
                b.Color("LitColor", Get(rainy, "LitColor"));
                b.Choice("RainShape", Pick(Get(rainy, "RainShape"), "Rectangle", "Circle"));
                b.Choice("updateMode", Pick(Get(rainy, "updateMode"), "EveryFrame", "OnMove", "OnDemand"));
                if (Get(rainy, "WetnessTargetPaths") is object[] wet && wet.Length > 0)
                    b.Line("WetnessTargetPaths", string.Join(";", wet.OfType<string>().ToArray()));
                if (Get(rainy, "GlassTargetPaths") is object[] glass && glass.Length > 0)
                    b.Line("GlassTargetPaths", string.Join(";", glass.OfType<string>().ToArray()));
            }

            // FrostFX: numbers fell back to their defaults unless overridden.
            object frost = Get(root, "frostfx");
            if (frost != null)
            {
                b.Section("FrostFX");
                b.Bool("Enabled", Get(frost, "enabled"));
                b.Float("Level", Set(frost, "Level"));
                b.Float("Opacity", Set(frost, "Opacity"));
                b.Float("Distortion", Set(frost, "Distortion"));
                b.File("Texture", Get(frost, "frostTexture"));
            }

            // Deferred decals.
            object decals = Get(root, "deferredDecals");
            if (decals != null)
            {
                b.Section("DeferredDecals");
                // Always on: Graphics neither saved nor loaded the system's switch (both lines are
                // commented out in its DeferredDecalsSettings), so a stale "enabled" in a scene - false
                // in some - never switched decals off there.
                b.Line("Enabled", "true");
                foreach (string key in new[] { "LockRebuild", "UseExclusionMask", "FrustumCulling", "DistanceCulling" })
                    b.Bool(key, Get(decals, key));
                b.Float("StartFadeDistance", Set(decals, "StartFadeDistance"));
                b.Float("FadeLength", Set(decals, "FadeLength"));
                object exclusion = Get(decals, "ExclusionMask");
                b.Number("ExclusionMask", exclusion is object[] one && one.Length > 0 ? one[0] : exclusion);
            }

            // GTAO/GTRO: numbers fell back to their defaults unless overridden.
            object gtao = Get(root, "gtao");
            if (gtao != null)
            {
                b.Section("GTAO");
                b.Bool("Enabled", Get(gtao, "Enabled"));
                foreach (string key in new[] { "DirSampler", "SliceSampler", "Radius", "Intensity", "Power", "Sharpeness", "TemporalScale", "TemporalResponse" })
                    b.Float(key, Set(gtao, key));
                b.Bool("MultiBounce", Get(gtao, "MultiBounce"));
                int debug = Int(Get(gtao, "Debug"), 4);
                b.Choice("Debug", debug == 5 ? "AO" : debug == 6 ? "RO" : debug == 7 ? "BentNormal" : "OFF");
            }

            object bloom = Get(pp, "Bloom"), beautify = Get(pp, "BeautifyBloom");
            bool beautifyOn = Bool(Get(beautify, "enabled"), false);
            b.Section("Bloom");
            b.Bool("Enabled", beautifyOn ? (object)true : Get(bloom, "enabled"));
            b.Choice("Engine", beautifyOn ? "Beautify" : "Standard");
            // Each engine had its own dirt texture: Beautify's is its lensDirtTexture, on when its
            // lensDirtState override was ticked (its intensity is read with Beautify's other values).
            if (beautifyOn)
            {
                if (Bool(Get(beautify, "lensDirtState"), false))
                    b.File("LensDirt", Get(beautify, "lensDirtTexture"));
            }
            else if (Bool(Get(bloom, "dirtState"), true))
            {
                b.File("LensDirt", Get(bloom, "dirtTexture"));
                b.Float("DirtIntensity", Get(bloom, "dirtIntensity"));
            }
            b.Float("Intensity", Get(bloom, "intensity") ?? 0f);
            b.Float("Threshold", Get(bloom, "threshold"));
            b.Float("SoftKnee", Get(bloom, "softKnee"));
            b.Float("Diffusion", Get(bloom, "diffusion"));
            b.Color("Color", Get(bloom, "color"));
            b.Float("AnamorphicRatio", Get(bloom, "anamorphicRatio"));
            b.Float("Clamp", Get(bloom, "clamp"));
            b.Bool("FastMode", Get(bloom, "fastMode"));

            object cg = Get(pp, "ColorGrading");
            b.Section("ColorGrading");
            b.Bool("Enabled", Get(cg, "enabled"));
            // PPv2's GradingMode: 0 LDR, 1 HDR, 2 External - which Graphics only ever used for AgX.
            // PBR Neutral was HDR with its own layer switched on.
            int grading = Int(Get(cg, "gradingMode"), 1);
            bool pbr = Bool(Get(Get(pp, "PBRNeutral"), "enabled"), false);
            string[] rgb = { "Red", "Green", "Blue" };
            // AgX is one of HDR's tone mappings here (see Modules/ColorGrading.cs).
            b.Choice("Mode", grading == 0 ? "LDR" : "HDR");
            if (grading == 2)
                b.Choice("Tonemapper", "AgX");
            // A value Graphics saved un-overridden really was off: its profile was a copy of the game's,
            // but the game's volumes were switched off. Only what Graphics never saved came from the
            // game's profile - the tone curves, which the ColorGrading module reads itself (GameProfile).
            Func<string, object> g = key => Get(cg, key);
            // A filter brighter than white is kept as exposure, since a colour holds 0-1.
            UnityEngine.Color filter;
            float filterStops = 0f;
            if (grading != 2 && ToColor(g("colorFilter"), out filter))
            {
                float max = UnityEngine.Mathf.Max(filter.r, UnityEngine.Mathf.Max(filter.g, filter.b));
                if (max > 1f)
                {
                    filterStops = UnityEngine.Mathf.Log(max, 2f);
                    filter /= max;
                }
                filter.a = 1f;
            }
            else
                filter = UnityEngine.Color.white;
            object exposure = g("postExposure");
            b.Float("PostExposure", IsNumber(exposure) || filterStops != 0f ? (object)((IsNumber(exposure) ? F(exposure) : 0f) + filterStops) : null);
            if (grading == 2)
            {
                // External mode ignores PPv2's own grading; AgX's pre and post passes did it. Here AgX
                // is a tone mapper that PPv2's grading comes before: the pre pass's values go into that
                // grade, the post pass's grade the finished picture - close to what the scene had, not
                // the same (the pre pass's perceptual amount has no place there and is left out).
                object agx = Get(pp, "AgxColor");
                b.Choice("AgxLook", Name(Get(cg, "externalLutIndex"), Modules.ColorGrading.AgxLooks));
                b.Float("Temperature", Get(agx, "temperature"));
                b.Float("Tint", Get(agx, "tint"));
                b.Float("HueShift", Get(agx, "hueShift"));
                b.Float("Vibrance", Vibrance(Get(agx, "colorBoost")));
                // Its CDL was before the transform and its wheels after it: the CDL is the balance of
                // the scene's light here, and the wheels grade the finished picture.
                b.Choice("ColorBalanceMode", "AscCdl");
                b.Cdl("AgxOffset", Get(agx, "offset"));
                b.Cdl("AgxPower", Get(agx, "power"));
                b.Cdl("AgxSlope", Get(agx, "slope"));
                // Saturation, brightness and contrast were the post pass's (AgXColorPost, AfterStack),
                // saved into this one block, so they belong to the grade after the tone mapper. Both
                // AgX layers default saturation to 1 (not 0), which an unticked override left in place.
                b.Float("PreSaturation", Get(agx, "saturation") ?? 1f);
                b.Float("PreBrightness", Get(agx, "brightness"));
                b.Float("PreContrast", Get(agx, "contrast"));
                b.Wheel("PostLift", Get(agx, "lift"));
                b.Wheel("PostGamma", Get(agx, "gamma"));
                b.Wheel("PostGain", Get(agx, "gain"));
                foreach (string o in rgb)
                    foreach (string i in rgb)
                        b.Float("Mixer" + o + i, Get(agx, "mixer" + o + "Out" + i + "In"));
            }
            else
            {
                // Graphics' AgX layers ran in HDR and LDR too when they were switched on, and its load
                // filled both from the one saved block: the pre layer took white balance, hue,
                // vibrance, the mixer, CDL and exposure, the post layer the wheels, and both took
                // saturation, brightness and contrast. Here the CDL and vibrance are part of the HDR
                // grade and the post layer's values grade the finished picture, once; the pre layer's
                // second white balance, hue and mixer, its exposure and the background LUT are left out.
                object pre = Get(pp, "AgxColor");
                if (Bool(Get(pre, "enabled"), false))
                {
                    b.Float("PreSaturation", Get(pre, "saturation") ?? 1f);
                    b.Float("PreBrightness", Get(pre, "brightness"));
                    b.Float("PreContrast", Get(pre, "contrast"));
                    b.Float("Vibrance", Vibrance(Get(pre, "colorBoost")));
                    b.Cdl("AgxOffset", Get(pre, "offset"));
                    b.Cdl("AgxPower", Get(pre, "power"));
                    b.Cdl("AgxSlope", Get(pre, "slope"));
                    b.Wheel("PostLift", Get(pre, "lift"));
                    b.Wheel("PostGamma", Get(pre, "gamma"));
                    b.Wheel("PostGain", Get(pre, "gain"));
                }
                if (grading == 0)
                {
                    b.Choice("Lut", Name(g("ldrLutIndex"), Modules.ColorGrading.GameLuts));
                    b.Float("LutBlend", g("ldrLutContribution"));
                    b.Float("Brightness", g("brightness"));
                }
                else
                {
                    b.Choice("Tonemapper", pbr ? "PBRNeutral" : Pick(g("tonemapper"), "None", "Neutral", "ACES", "Custom") ?? "None");
                    b.Float("ToeStrength", g("toneCurveToeStrength"));
                    b.Float("ToeLength", g("toneCurveToeLength"));
                    b.Float("ShoulderStrength", g("toneCurveShoulderStrength"));
                    b.Float("ShoulderLength", g("toneCurveShoulderLength"));
                    b.Float("ShoulderAngle", g("toneCurveShoulderAngle"));
                    b.Float("CurveGamma", g("toneCurveGamma"));
                }
                b.Float("Contrast", g("contrast"));
                b.Float("Saturation", g("saturation"));
                b.Float("HueShift", g("hueShift"));
                b.Float("Temperature", g("temperature"));
                b.Float("Tint", g("tint"));
                b.Line("ColorFilter", ColorParam.Hex(filter));
                b.Wheel("Lift", g("lift"));
                b.Wheel("Gamma", g("gamma"));
                b.Wheel("Gain", g("gain"));
                foreach (string o in rgb)
                    foreach (string i in rgb)
                        b.Float("Mixer" + o + i, g("mixer" + o + "Out" + i + "In"));
            }

            // Graphics could run both depth of fields at once; the Advanced one wins when it is on.
            object dof = Get(pp, "DepthOfField"), adv = Get(pp, "AdvancedDepthOfField"), focus = Get(root, "focus");
            bool advanced = Bool(Get(adv, "enabled"), false);
            object lens = advanced ? adv : dof;
            b.Section("DepthOfField");
            b.Bool("Enabled", advanced ? (object)true : Get(dof, "enabled"));
            b.Choice("Engine", advanced ? "Advanced" : "Standard");
            // Older Graphics scenes did not serialize FocusSettings. Their dof.focusPuller was
            // mouse-ray autofocus, not the later object-target mode. Only infer Target from the
            // scene's DOF Target folder when the explicit switch is absent; false means Manual.
            bool target = Bool(Get(focus, "Enabled"), legacyDofTarget);
            b.Choice("Focus", target ? "Target" : advanced && Bool(Get(adv, "autoFocus"), false) ? "Auto" : "Manual");
            b.Float("FocusSpeed", Get(focus, "Speed"));
            b.Float("FocusDistance", Get(lens, "focusDistance"));
            b.Float("Aperture", Get(lens, "aperture"));
            b.Float("FocalLength", Get(lens, "focalLength"));
            b.Choice("MaxBlur", Pick(Get(lens, "kernelSize"), "Small", "Medium", "Large", "VeryLarge"));
            if (advanced)
            {
                b.Float("Samples", Get(adv, "sampleCount") ?? 128f);
                b.Float("BokehBoost", Get(adv, "bokehBoost"));
                b.Float("Radius", Get(adv, "radius"));
                b.Float("BackgroundMultiplier", Get(adv, "backgroundMultiplier"));
                b.Bool("StabilityFilter", Get(adv, "stabilityFiltering"));
                b.Bool("HalfResolution", Get(adv, "halfResolution"));
                b.Bool("ShowFocus", Get(adv, "debugCoC"));
                b.Bool("EaseFocus", Get(adv, "focusAnimation"));
                b.Float("FocusTimeNear", Get(adv, "focusTimeNear"));
                b.Float("FocusTimeFar", Get(adv, "focusTimeFar"));
                b.Vector("FocusPoint", Get(adv, "focusPoint"));
            }

            WriteEffects(b, root, pp);

            object vig = Get(pp, "Vignette");
            b.Section("Vignette");
            b.Bool("Enabled", Get(vig, "enabled"));
            b.Float("Intensity", Get(vig, "intensity") ?? 0f);
            b.Float("Smoothness", Get(vig, "smoothness"));
            b.Float("Roundness", Get(vig, "roundness"));
            b.Color("Color", Get(vig, "color"));
            // A saved true behind an unticked override never reached PPv2's stack.
            // Its default is false; forcing true here darkens the sides on wide screens.
            b.Bool("Rounded", Set(vig, "rounded") ?? false);
            object center = Get(vig, "center");
            b.Float("CenterX", Item(center, 0));
            b.Float("CenterY", Item(center, 1));
            b.Choice("Mode", Pick(Get(vig, "mode"), "Classic", "Masked"));
            b.Float("Opacity", Get(vig, "opacity"));

            // Lens distortion: Graphics neither saved nor set PPv2's, so its profile - a copy of the
            // game's - kept whatever the game's had. Read from the game's profile the same way.
            WriteGameLensDistortion(b);

            object ae = Get(pp, "AutoExposure");
            b.Section("AutoExposure");
            b.Bool("Enabled", Get(ae, "enabled"));
            b.Float("Compensation", Get(ae, "keyValue"));
            b.Float("MinEV", Get(ae, "minLuminance") ?? 0f);
            b.Float("MaxEV", Get(ae, "maxLuminance") ?? 0f);
            b.Choice("Adaptation", Pick(Get(ae, "eyeAdaptation"), "Progressive", "Fixed"));
            b.Float("SpeedUp", Get(ae, "speedUp"));
            b.Float("SpeedDown", Get(ae, "speedDown"));
            object filtering = Get(ae, "filtering");
            b.Float("FilterLow", Item(filtering, 0));
            b.Float("FilterHigh", Item(filtering, 1));

            object ca = Get(pp, "ChromaticAberration");
            b.Section("ChromaticAberration");
            b.Bool("Enabled", Get(ca, "enabled"));
            b.Float("Intensity", Get(ca, "intensity") ?? 0f);
            b.Bool("FastMode", Get(ca, "fastMode"));
            int spectrum = Int(Get(ca, "spectralLutIndex"), -1);
            if (spectrum >= 0 && spectrum < Modules.ChromaticAberration.Spectra.Length)
                b.Line("Spectrum", Modules.ChromaticAberration.Spectra[spectrum]);

            object mb = Get(pp, "MotionBlur");
            b.Section("MotionBlur");
            b.Bool("Enabled", Get(mb, "enabled"));
            b.Float("ShutterAngle", Get(mb, "shutterAngle") ?? 270f);
            b.Float("SampleCount", Get(mb, "sampleCount"));

            object ssr = Get(pp, "ScreenSpaceReflection");
            b.Section("SSR");
            b.Bool("Enabled", Get(ssr, "enabled"));
            b.Choice("Preset", Pick(Get(ssr, "preset"), "Lower", "Low", "Medium", "High", "Higher", "Ultra", "Overkill", "Custom"));
            b.Float("MaxIterations", Get(ssr, "maximumIterationCount") ?? 16f);
            b.Float("Thickness", Get(ssr, "thickness"));
            b.Choice("Resolution", Pick(Get(ssr, "resolution"), "Downsampled", "FullSize", "Supersampled") ?? "Downsampled");
            b.Float("MaxDistance", Get(ssr, "maximumMarchDistance"));
            b.Float("DistanceFade", Get(ssr, "distanceFade"));
            b.Float("EdgeFade", Get(ssr, "vignette"));
            // Stochastic SSR, Graphics' other engine; it took every value whatever its override.
            object sssr = Get(root, "sssr");
            if (Bool(Get(sssr, "Enabled"), false))
            {
                b.Line("Enabled", "true");
                b.Line("Engine", "Stochastic");
            }
            if (sssr != null)
            {
                // Graphics upgraded older saves on load (StochasticSSRSettings.UpgradeDefaults): before
                // version 2 several values were reset to its new defaults, before version 3 the
                // half-resolution switches came from the old resolution modes (halfRes = 2). A save
                // without a version is the current one, as MessagePack kept the field's initial 3.
                int version = Int(Get(sssr, "Version"), 3);
                bool old = version < 2;
                b.Float("SIntensity", old ? 1f : Get(sssr, "intensity"));
                b.Float("SRayDistance", Get(sssr, "rayDistance"));
                // An unticked thickness still at the old default of 0.1 became 0.2.
                object thickness = Get(sssr, "thickness");
                if (Set(sssr, "thickness") == null && IsNumber(thickness) && Math.Abs(Convert.ToSingle(thickness, CultureInfo.InvariantCulture) - 0.1f) < 1e-5f)
                    thickness = 0.2f;
                b.Float("SThickness", thickness);
                b.Float("SBrdfBias", Get(sssr, "BRDFBias"));
                b.Bool("SRaycastHalf", version < 3 ? (object)(Int(Get(sssr, "rayMode"), 1) == 2) : Get(sssr, "raycastDownsample"));
                b.Bool("SResolveHalf", version < 3 ? (object)(Int(Get(sssr, "resolveMode"), 1) == 2) : Get(sssr, "resolveDownsample"));
                b.Bool("SNormalization", Get(sssr, "normalization"));
                b.Bool("SMipMap", Get(sssr, "useMipMap"));
                b.Bool("SBlur", old ? false : Get(sssr, "blurring"));
                b.Bool("SBlurHigh", old ? true : Get(sssr, "highQualityBlur"));
                b.Bool("STemporal", Get(sssr, "useTemporal"));
                b.Bool("SBounces", old ? true : Get(sssr, "multipleBounces"));
                b.Float("SResponseMin", old ? 0.85f : Get(sssr, "temporalResponseMin"));
                b.Float("SResponseMax", old ? 1f : Get(sssr, "temporalResponseMax"));
                b.Bool("SFresnel", Get(sssr, "useFresnel"));
                b.Float("SScreenFade", Get(sssr, "screenFadeSize"));
                b.Float("SSmoothnessRange", Get(sssr, "smoothnessRange"));
            }

            // Shiny SSRR: every number fell back to its default unless its override was ticked.
            object shiny = Get(root, "shinyssrr");
            if (shiny != null)
            {
                b.Section("ShinySSRR");
                b.Bool("Enabled", Get(shiny, "Enabled"));
                b.Float("Intensity", Set(shiny, "reflectionsMultiplier"));
                b.Float("SmoothnessThreshold", Set(shiny, "smoothnessThreshold"));
                b.Float("MinIntensity", Set(shiny, "reflectionsMinIntensity"));
                b.Float("MaxIntensity", Set(shiny, "reflectionsMaxIntensity"));
                b.Float("Fresnel", Set(shiny, "fresnel"));
                b.Float("Decay", Set(shiny, "decay"));
                b.Float("SampleCount", Set(shiny, "sampleCount"));
                b.Float("MaxRayLength", Set(shiny, "maxRayLength"));
                b.Float("BinarySearch", Set(shiny, "binarySearchIterations"));
                b.Float("Thickness", Set(shiny, "thickness"));
                b.Bool("ComputeBackFaces", Set(shiny, "computeBackFaces"));
                b.Float("ThicknessMinimum", Set(shiny, "thicknessMinimum"));
                b.Bool("RefineThickness", Set(shiny, "refineThickness"));
                b.Float("ThicknessFine", Set(shiny, "thicknessFine"));
                b.Float("Jitter", Set(shiny, "jitter"));
                b.Bool("AnimatedJitter", Set(shiny, "animatedJitter"));
                b.Float("Downsampling", Set(shiny, "downsampling"));
                b.Bool("TemporalFilter", Set(shiny, "temporalFilter"));
                b.Float("ResponseSpeed", Set(shiny, "temporalFilterResponseSpeed"));
                b.Float("Fuzzyness", Set(shiny, "fuzzyness"));
                b.Float("ContactHardening", Set(shiny, "contactHardening"));
                b.Float("MinimumBlur", Set(shiny, "minimumBlur"));
                b.Float("BlurDownsampling", Set(shiny, "blurDownsampling"));
                b.Bool("SpecularControl", Set(shiny, "specularControl"));
                b.Float("SpecularSoftenPower", Set(shiny, "specularSoftenPower"));
                b.Float("VignetteSize", Set(shiny, "vignetteSize"));
                b.Float("VignettePower", Set(shiny, "vignettePower"));
                b.Choice("Output", Pick(Get(shiny, "outputMode"), "Final", "OnlyReflections", "SideBySideComparison"));
                b.Bool("LowPrecision", Set(shiny, "lowPrecision"));
                b.Bool("StopNaN", Set(shiny, "stopNaN"));
                b.Bool("StencilCheck", Set(shiny, "stencilCheck"));
                b.Float("StencilValue", Set(shiny, "stencilValue"));
            }

            object grain = Get(root, "filmGrain");
            b.Section("Grain");
            b.Bool("Enabled", Get(grain, "enabled"));
            // Graphics fell back to intensity 0.5, size 1 and 0.8 unless overridden.
            object intensity = Set(grain, "intensity");
            b.Line("Intensity", intensity != null ? Convert.ToSingle(intensity, CultureInfo.InvariantCulture).ToString("R", CultureInfo.InvariantCulture) : "0.5");
            b.Float("Size", Set(grain, "size"));
            b.Float("Luminance", Set(grain, "lumContrib"));
            b.Bool("Colored", Get(grain, "colored"));

            // ---- Ambient light. Graphics stored it live from RenderSettings, so a scene that set a
            // Trilight gradient carries it - and it has to be applied here, because this plugin
            // recomputes the ambient from those colours where Graphics left the map's baked probe in
            // use. A map's own default is often a fully black gradient, which would black the ambient
            // out, so that is left alone (see WriteAmbient).
            //
            // ---- Shadow quality, which Graphics always applies (QualitySettings are not per scene)
            if (global != null)
            {
                b.Section("ShadowQuality");
                b.Line("Enabled", "true");
                b.Choice("Shadows", Pick(Get(global, "ShadowQualitySetting"), "Disable", "HardOnly", "All"));
                b.Choice("Resolution", Pick(Get(global, "ShadowResolutionSetting"), "Low", "Medium", "High", "VeryHigh"));
                b.Float("Distance", Get(global, "ShadowDistance"));
                int cascades = Int(Get(global, "ShadowCascadesNumber"), Int(Get(global, "ShadowCascades"), 4));
                b.Choice("Cascades", cascades >= 4 ? "Four" : cascades >= 2 ? "Two" : "One");
                b.Choice("Projection", Pick(Get(global, "ShadowProjectionSetting"), "CloseFit", "StableFit"));
                b.Float("NearPlaneOffset", Get(global, "ShadowNearPlaneOffset"));
                b.Choice("ShadowmaskMode", Pick(Get(global, "ShadowmaskModeSetting"), "Shadowmask", "DistanceShadowmask"));
            }
            WriteEnvironment(b, root);
            WriteAmbient(b, lights);

            // ---- Reflection probes: the update settings, the probes, and the default probe's settings
            b.Section("ReflectionProbes");
            b.Bool("Realtime", Get(global, "RealtimeReflectionProbes"));
            b.Bool("Pulse", Get(global, "PulseReflectionProbes"));
            b.Float("PulseEvery", Get(global, "PulseReflectionTimer"));
            WriteProbes(b, Get(root, "reflectionProbes"));
            object defaultProbe = Get(lights, "DefaultReflectionProbeSettings");
            if (defaultProbe != null)
                WriteProbe(b, "ReflectionProbes @ Default Reflection Probe", defaultProbe);

            // ---- Planar reflection. Graphics fell back to its defaults for numbers whose override was off.
            object planar = Get(root, "deferredPlanarReflection");
            if (planar != null)
            {
                b.Section("PlanarReflection");
                b.Bool("Enabled", Get(planar, "Enabled"));
                if (Get(planar, "ReflectionPlanePath") is string plane)
                    b.Line("Plane", plane);
                object second = Get(planar, "SecondPlane");
                b.Bool("SecondPlane", Get(second, "Enabled"));
                if (Get(second, "PlanePath") is string plane2)
                    b.Line("SecondPath", plane2);
                b.Float("SecondDownsample", Set(second, "DownsampleFactor"));
                b.Float("SecondSuperSampling", Set(second, "SuperSampling"));
                b.Float("SecondIntensity", Set(second, "Intensity"));
                b.Choice("RefreshMode", Pick(Get(planar, "refreshMode"), "EveryFrame", "OnAwake", "FixedInterval"));
                b.Choice("ReflectionCamera", Pick(Get(planar, "reflectionCameraPath"), "Deferred", "Forward"));
                b.Float("RenderInterval", Set(planar, "renderInterval"));
                b.Float("Downsample", Set(planar, "downsampleFactor"));
                b.Float("SuperSampling", Set(planar, "SuperSampling"));
                b.Float("Intensity", Set(planar, "Intensity"));
                b.Color("Background", Get(planar, "Background"));
                b.Float("FarClip", Set(planar, "FarClipPlane"));
                b.Float("NearClip", Set(planar, "NearClipPlane"));
                b.Bool("UseJFA", Get(planar, "useJFA"));
                b.Float("MinMipLevel", Set(planar, "minMipLevel"));
                b.Float("MipBias", Set(planar, "mipBias"));
                b.Float("MipScale", Set(planar, "mipScale"));
                b.Float("BlurSampleCount", Set(planar, "blurSampleCount"));
                b.Float("BlurRadius", Set(planar, "blurRadius"));
                b.Bool("UseMSAA", Get(planar, "UseMSAA"));
                b.Bool("ReplaceItemMirrors", Get(planar, "DisableItemMirrors"));
                b.Bool("ObliqueClip", Get(planar, "UseObliqueClip"));
                b.Bool("DoFInReflection", Get(planar, "DoFInReflection"));
                b.Float("ClipBias", Set(planar, "ClipBias"));
                b.Float("ObliqueClipOffset", Set(planar, "ObliqueClipOffset"));
                b.Float("SurfaceBlend", Set(planar, "SurfaceBlend"));
                b.Float("NormalBoost", Set(planar, "NormalBoost"));
            }
            return b.ToString();
        }

        /// <summary>
        /// The scene's probe records ("reflectionProbeBytes"). Graphics kept its default probe in a scene
        /// that saved one ("containsDefaultReflectionProbeData") even where the map has baked probes.
        /// </summary>
        public static string ProbesToPreset(byte[] bytes, bool keepDefault)
        {
            var b = new Writer();
            if (keepDefault)
            {
                b.Section("ReflectionProbes");
                b.Line("DefaultProbe", "On");
            }
            if (bytes != null && bytes.Length > 0)
                WriteProbes(b, MessagePackSerializer.Deserialize<object>(bytes));
            return b.ToString();
        }

        private static void WriteProbes(Writer b, object records)
        {
            var list = records as object[];
            if (list == null)
                return;
            var seen = new HashSet<string>();
            foreach (object r in list)
            {
                // Found by path; old records only have the name.
                string key = PathOf(Get(r, "HierarchyPath")) ?? Get(r, "Name") as string;
                if (key != null && seen.Add(key))
                    WriteProbe(b, "ReflectionProbes @ " + key, r);
            }
        }

        private static void WriteProbe(Writer b, string section, object r)
        {
            b.Section(section);
            b.Bool("On", Get(r, "Enabled"));
            // ApplySettings set the refresh mode whatever the record held: one saved before the field
            // existed deserialized as 0, OnAwake, and that is what the probe got.
            b.Choice("RefreshMode", Pick(Get(r, "RefreshMode") ?? 0, "OnAwake", "EveryFrame", "ViaScripting"));
            b.Float("Intensity", Get(r, "Intensity"));
            b.Float("Importance", Get(r, "Importance"));
            b.Bool("BoxProjection", Get(r, "BoxProjection"));
            b.Float("BlendDistance", Get(r, "BlendDistance"));
            b.Vector("BoxSize", Get(r, "BoxSize"));
            b.Vector("BoxOffset", Get(r, "BoxOffset"));
            int resolution = Int(Get(r, "ReflectionResolutions"), 0);
            if (resolution > 0)
                b.Line("Resolution", "R" + resolution);
            b.Bool("HDR", Get(r, "HDR"));
            b.Float("ShadowDistance", Get(r, "ShadowDistance"));
            // Unity's numbers: 1 sky, 2 colour.
            b.Choice("ClearFlags", Pick(Get(r, "ClearFlags"), null, "Skybox", "SolidColor"));
            b.Color("BackgroundColor", Get(r, "BackgroundColor"));
            b.Number("CullingMask", Get(r, "CullingMask"));
            b.Float("NearClip", NonZero(Get(r, "NearClipPlane")));
            b.Float("FarClip", NonZero(Get(r, "FarClipPlane")));
            b.Choice("TimeSlicing", Pick(Get(r, "TimeSlicingMode"), "AllFacesAtOnce", "IndividualFaces", "NoTimeSlicing"));
        }

        /// <summary>
        /// Graphics' per-light records (the scene's "lightDataBytes") as object sections of the light
        /// modules. A Studio light is found by its Studio key, as Graphics found it; any other light by
        /// its path. A record with no Studio key gets both sections, and the one that matches applies.
        ///
        /// One record can be a Studio light in disguise: Graphics stored the light's dicKey in LightId,
        /// and the first Studio object's dicKey is 0 - the same 0 a map light's record keeps. Such a
        /// record is keyed by the light's path (the Studio object's own), which finds nothing here: a
        /// Studio light's key is "studio N", never its path. The Studio key goes into the section as
        /// "StudioKey" so the reader can fall back to it; the path is tried first, so a map light's
        /// record never reaches the fallback.
        /// </summary>
        public static string LightsToPreset(byte[] bytes)
        {
            var records = MessagePackSerializer.Deserialize<object>(bytes) as object[];
            if (records == null)
                return "";
            _root = null;
            _volume.Clear();
            var b = new Writer();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (object r in records)
            {
                int type = Int(Get(r, "Type"), -1);
                // Unity's LightType: 0 spot, 1 directional, 2 point.
                string module = type == 0 ? "SpotLights" : type == 1 ? "DirectionalLights" : type == 2 ? "PointLights" : null;
                if (module == null)
                    continue;
                int id = Int(Get(r, "LightId"), 0);
                string path = PathOf(Get(r, "HierarchyPath"));
                var keys = new List<string>();
                if (id != 0 || path == null)
                    keys.Add("studio " + id);
                if (id == 0 && path != null)
                    keys.Add(path);
                foreach (string key in keys)
                {
                    // A scene can hold a light's record twice (saved again over an import, with the
                    // light changed in between), and Graphics' FirstOrDefault matched the FIRST of
                    // them. Without this the sections merge and the later record's values win - a
                    // light Graphics left on comes out off, with the other record's intensity.
                    if (seen.Add(module + " @ " + key) == false)
                        continue;
                    string fallback = key.StartsWith("studio ", StringComparison.Ordinal) ? null : "studio " + id;
                    WriteLight(b, module + " @ " + key, r, type, fallback == null, fallback);
                    // Volumetric Lights 2: the light's own volume, and its area volume (a child of it).
                    WriteVolume(b, "VolumetricVolumes @ " + key, Get(r, "VolumetricLight2"), fallback);
                    WriteVolume(b, "VolumetricVolumes @ " + key + " area", Get(r, "AreaVolume"), fallback == null ? null : fallback + " area");
                    WriteAuraLight(b, "AuraLights @ " + key, r, fallback);
                }
            }
            return b.ToString();
        }

        private static void WriteLight(Writer b, string section, object r, int type, bool studio, string fallback = null)
        {
            b.Section(section);
            if (fallback != null)
                b.Line("StudioKey", fallback);
            object disabled = Get(r, "Disabled");
            if (disabled is bool off)
                b.Line("On", off ? "false" : "true");
            b.Color("Color", Get(r, "Color"), alpha: true);
            b.Float("Intensity", Get(r, "LightIntensity"));
            b.Float("Indirect", Get(r, "IndirectMultiplier"));
            if (type == 1)
            {
                b.Bool("Sun", Get(r, "SunSource"));
                b.Bool("FollowCamera", Get(r, "AdditionalCamLight"));
            }
            // Graphics turned every light but the camera's own (Cam Light, the sky's dummy): a map
            // light's saved direction overrode the map's, so it is written for map lights too.
            // A point light has no direction; a roll is kept as the light has it (it does not turn
            // a directional light's light, only its up).
            // The pitch slider spans -90..90, so a rotation pointing back over itself (pitch 150, say) is
            // written in its equivalent form - pitch mirrored, yaw half a turn on - rather than clamped
            // into another direction.
            if (type != 2 && Turns(section) && Get(r, "Rotation") is object[] rot && rot.Length >= 2 && IsNumber(rot[0]) && IsNumber(rot[1]))
            {
                UnityEngine.Vector3 euler = Modules.SceneLight.Canonical(new UnityEngine.Vector3(
                    Convert.ToSingle(rot[0], CultureInfo.InvariantCulture), Convert.ToSingle(rot[1], CultureInfo.InvariantCulture), 0f));
                b.Float("Pitch", euler.x);
                b.Float("Yaw", euler.y);
            }
            if (type != 1)
                b.Float("Range", Get(r, "Range"));
            if (type == 0)
                b.Float("SpotAngle", Get(r, "SpotAngle"));
            b.Choice("Shadows", Pick(Get(r, "ShadowType"), "None", "Hard", "Soft"));
            b.Float("ShadowStrength", Get(r, "ShadowStrength"));
            b.Float("ShadowBias", Get(r, "ShadowBias"));
            b.Float("ShadowNormalBias", Get(r, "ShadowNormalBias"));
            b.Float("ShadowNearPlane", Get(r, "ShadowNearPlane"));
            int res = Int(Get(r, "ShadowResolutionCustomSelector"), -1);
            b.Choice("ShadowResolution", res > 0 ? (res == 16384 ? "R16K" : "R" + res) : "Default");
            b.Choice("RenderMode", Pick(Get(r, "RenderMode"), "Auto", "ForcePixel", "ForceVertex"));
            if (IsNumber(Get(r, "CullingMask")))
                b.Line("CullingMask", Int(Get(r, "CullingMask"), -1).ToString(CultureInfo.InvariantCulture));
            if (studio && Get(r, "LightName") is string name && name.Length > 0)
                b.Line("Name", name);
            if (type != 1 && Bool(Get(r, "IsCookieEnabled"), false) && Get(r, "CookieTextureName") is string cookie && cookie.Length > 0 && cookie != "None")
                b.Line("Cookie", cookie);

            // Graphics gave every light a VolumetricLight and ApplySettings wrote all of these to it,
            // putting a 0 back to its default for some. Each is therefore written with Graphics' value
            // when the record has none (or a 0 that meant "default"): left out, the parameter would keep
            // what the light already had - on a map that stays loaded, the previous scene's volumetrics.
            b.Bool("Volumetric", Get(r, "UseVolumetricLight") ?? false);
            b.Float("VolSamples", NonZero(Get(r, "SampleCount")) ?? 16);
            b.Float("VolScattering", NonZero(Get(r, "ScatteringCoef")) ?? 0.1f);
            b.Float("VolExtinction", Get(r, "ExtinctionCoef") ?? 0f);
            b.Float("VolSkyExtinction", Get(r, "SkyboxExtinctionCoef") ?? 0f);
            b.Float("VolMieG", NonZero(Get(r, "MieG")) ?? 0.1f);
            b.Bool("VolHeightFog", Get(r, "HeightFog") ?? false);
            // Graphics' 0 became 1.0 here, past its own slider's 0.5 (the parameter allows it).
            b.Float("VolHeightScale", NonZero(Get(r, "HeightScale")) ?? 1f);
            b.Float("VolGroundLevel", Get(r, "GroundLevel") ?? 0f);
            b.Bool("VolNoise", Get(r, "Noise") ?? false);
            b.Float("VolNoiseScale", NonZero(Get(r, "NoiseScale")) ?? 0.015f);
            b.Float("VolNoiseIntensity", NonZero(Get(r, "NoiseIntensity")) ?? 1f);
            b.Float("VolNoiseOffset", NonZero(Get(r, "NoiseIntensityOffset")) ?? 0.3f);
            b.Vector("VolNoiseVelocity", Get(r, "NoiseVelocity") ?? new object[] { 0f, 0f });
            b.Float("VolRayLength", NonZero(Get(r, "MaxRayLength")) ?? 400f);
        }

        /// <summary>
        /// Whether Graphics set this section's light's rotation: every light's but the camera's own
        /// (Cam Light, the sky's dummy light), which the camera turns itself.
        /// </summary>
        private static bool Turns(string section)
        {
            int at = section.IndexOf(" @ ", StringComparison.Ordinal);
            string key = at >= 0 ? section.Substring(at + 3) : section;
            return key.StartsWith("StudioScene/Camera", StringComparison.Ordinal) == false;
        }

        /// <summary>A light's Aura 2 settings, which Graphics kept in the light's record.</summary>
        private static void WriteAuraLight(Writer b, string section, object r, string fallback = null)
        {
            if (Bool(Get(r, "HasAuraLightData"), false) == false)
                return;
            b.Section(section);
            if (fallback != null)
                b.Line("StudioKey", fallback);
            b.Line("On", Bool(Get(r, "UseAuraLight"), false) ? "true" : "false");
            b.Float("Strength", Get(r, "AuraStrength"));
            b.Choice("UseScattering", Pick(Get(r, "AuraUseScattering"), "Default", "True", "False"));
            b.Bool("OverrideScattering", Get(r, "AuraOverrideScattering"));
            b.Float("OverridingScattering", Get(r, "AuraOverridingScattering"));
            b.Float("ScatteringBias", Get(r, "AuraScatteringBias"));
            b.Bool("OverrideColor", Get(r, "AuraOverrideColor"));
            b.Color("OverridingColor", Get(r, "AuraOverridingColor"));
            b.Bool("EnableOutOfPhaseColor", Get(r, "AuraEnableOutOfPhaseColor"));
            b.Float("OutOfPhaseColorStrength", Get(r, "AuraOutOfPhaseColorStrength"));
            b.Color("OutOfPhaseColor", Get(r, "AuraOutOfPhaseColor"));
            b.Bool("UseShadow", Get(r, "AuraUseShadow"));
            b.Bool("UseCookie", Get(r, "AuraUseCookie"));
            b.Float("CookieFalloffStart", Get(r, "AuraCustomCookieDistanceFalloffStartThreshold"));
            b.Float("CookieFalloffEnd", Get(r, "AuraCustomCookieDistanceFalloffEndThreshold"));
            b.Float("CookieFalloffPower", Get(r, "AuraCustomCookieDistanceFalloffPower"));
            b.Float("DistanceFalloffThreshold", Get(r, "AuraCustomDistanceFalloffThreshold"));
            b.Float("DistanceFalloffPower", Get(r, "AuraCustomDistanceFalloffPower"));
            b.Float("AngularFalloffThreshold", Get(r, "AuraCustomAngularFalloffThreshold"));
            b.Float("AngularFalloffPower", Get(r, "AuraCustomAngularFalloffPower"));
        }

        /// <summary>A VolumetricLight2Settings record: its members are this plugin's keys, so it is copied as it is.</summary>
        private static void WriteVolume(Writer b, string section, object v, string fallback = null)
        {
            if (v == null || Bool(Get(v, "HasData"), false) == false)
                return;
            b.Section(section);
            if (fallback != null)
                b.Line("StudioKey", fallback);
            b.Line("On", Bool(Get(v, "Use"), false) ? "true" : "false");
            var dict = (Dictionary<object, object>)v;
            foreach (KeyValuePair<object, object> pair in dict)
            {
                string key = pair.Key as string;
                if (key == null || key == "HasData" || key == "Use")
                    continue;
                if (pair.Value is bool)
                    b.Bool(key, pair.Value);
                else if (IsNumber(pair.Value))
                    b.Number(key, pair.Value);
                else if (pair.Value is object[] a && a.Length == 4 && (key.EndsWith("Color", StringComparison.Ordinal) || key.EndsWith("Albedo", StringComparison.Ordinal)))
                    b.Color(key, pair.Value);
                else if (pair.Value is object[])
                    b.Vector(key, pair.Value);
            }
        }

        /// <summary>The scene's Volumetric Lights 2 data ("volumetricLights2Bytes"): the camera pass and the glass.</summary>
        public static string VolumetricsToPreset(byte[] bytes)
        {
            var data = MessagePackSerializer.Deserialize<object>(bytes) as Dictionary<object, object>;
            if (data == null)
                return "";
            _root = null;
            _volume.Clear();
            var b = new Writer();
            b.Section("VolumetricLights2");
            object global = Get(data, "Global");
            if (global is Dictionary<object, object> g)
                foreach (KeyValuePair<object, object> pair in g)
                {
                    if (pair.Value is bool)
                        b.Bool(pair.Key as string, pair.Value);
                    else if (IsNumber(pair.Value))
                        b.Number(pair.Key as string, pair.Value);
                }
            var lines = new List<string>();
            if (Get(data, "Translucents") is object[] glass)
                foreach (object e in glass)
                {
                    string path = PathOf(Get(e, "Path"));
                    if (path == null)
                        continue;
                    lines.Add(path + "|" + Int(Get(e, "SubmeshIndex"), -1) + "|"
                        + (IsNumber(Get(e, "IntensityMultiplier")) ? Convert.ToSingle(Get(e, "IntensityMultiplier"), CultureInfo.InvariantCulture).ToString("R", CultureInfo.InvariantCulture) : "1")
                        + "|" + (Bool(Get(e, "PreserveOriginalShader"), false) ? "1" : "0"));
                }
            if (lines.Count > 0)
                b.Line("Glass", string.Join(";", lines.ToArray()));
            return b.ToString();
        }

        private static object NonZero(object v)
        {
            return IsNumber(v) && Convert.ToSingle(v, CultureInfo.InvariantCulture) == 0f ? null : v;
        }

        /// <summary>Graphics' PathElement chain (leaf first) as this plugin's "root/child/light" path.</summary>
        /// <summary>
        /// Graphics' hierarchy path as this plugin's key. Graphics told objects of the same name apart by
        /// their sibling index (PathIndex); names alone collapse them - a map with twenty "candle_light"s
        /// under one parent gave every record the same key, so only the first candle got any settings, and
        /// the last record's at that. The path is therefore resolved against the scene as Graphics matched
        /// it (name and sibling index at every level) and keyed by <see cref="ScenePath"/>, which numbers
        /// same-named siblings. Only when the object is not there is the name-only path kept.
        /// </summary>
        private static string PathOf(object element)
        {
            var names = new List<string>();
            var indices = new List<int>();
            for (object e = element; e != null && names.Count < 64; e = Get(e, "PathParent"))
            {
                if (Get(e, "PathName") is string n)
                {
                    names.Insert(0, n);
                    indices.Insert(0, Int(Get(e, "PathIndex"), -1));
                }
            }
            if (names.Count == 0)
                return null;
            UnityEngine.Transform found = Resolve(names, indices);
            return found != null ? ScenePath.Of(found) : string.Join("/", names.ToArray());
        }

        private static UnityEngine.Transform Resolve(List<string> names, List<int> indices)
        {
            try
            {
                for (int s = 0; s < UnityEngine.SceneManagement.SceneManager.sceneCount; ++s)
                {
                    UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(s);
                    if (scene.isLoaded == false)
                        continue;
                    foreach (UnityEngine.GameObject root in scene.GetRootGameObjects())
                    {
                        UnityEngine.Transform t = root.transform;
                        if (t.name != names[0] || (indices[0] >= 0 && t.GetSiblingIndex() != indices[0]))
                            continue;
                        for (int i = 1; i < names.Count && t != null; ++i)
                        {
                            int index = indices[i];
                            UnityEngine.Transform child = index >= 0 && index < t.childCount ? t.GetChild(index) : null;
                            t = child != null && child.name == names[i] ? child : null;
                        }
                        if (t != null)
                            return t;
                    }
                }
            }
            catch (Exception)
            {
            }
            return null;
        }

        /// <summary>
        /// The scene's ambient light (RenderSettings' mode and its colours) as the Ambient section.
        /// Graphics stored those live from RenderSettings, so what a scene carries is the map's own
        /// setting; this plugin is the one that recomputes the ambient from them, so applying them is
        /// what brings a scene's Trilight gradient back.
        ///
        /// A Skybox scene keeps the sky as its source, but its intensity is applied all the same:
        /// Graphics' LightingSettings wrote RenderSettings.ambientIntensity as it was read back,
        /// whatever the mode. Left to the map, a scene saved at 0.26 was lit at the map's 1.0 - four
        /// times the fill light, shadows lifted and the picture flat. Only a mode this plugin does
        /// not model (Custom) is left alone.
        /// </summary>
        private static void WriteAmbient(Writer b, object lights)
        {
            if (lights == null)
                return;

            int mode = Int(Get(lights, "AmbientModeSetting"), (int)UnityEngine.Rendering.AmbientMode.Skybox);
            bool trilight = mode == (int)UnityEngine.Rendering.AmbientMode.Trilight;
            bool skybox = mode == (int)UnityEngine.Rendering.AmbientMode.Skybox;
            if (skybox == false && trilight == false && mode != (int)UnityEngine.Rendering.AmbientMode.Flat)
                return;

            // Applied as Graphics saved it, a fully black gradient included. Skipping black was
            // deliberate once - a map's own default is often black - but it left the ambient to the map,
            // and the map writes it differently on a fresh load than on one where it is already
            // resident. The plugin's own Tone log shows exactly that: the grading was identical on both
            // loads (exposure, contrast, saturation, the game's curves, the global lighting - all the
            // same) and the ambient was the only thing that differed, bright gradient at intensity 1.5
            // against black at 0.93. That is the whole of "a scene needs loading twice for the right
            // colour", so the scene's own ambient is now applied like everything else in its look.
            b.Section("Ambient");
            b.Line("Enabled", "true");
            b.Choice("Source", skybox ? "Sky" : trilight ? "Gradient" : "Color");
            b.Color("SkyColor", Get(lights, "SkyColor"));
            b.Color("HorizonColor", Get(lights, "EquatorColor"));
            b.Color("GroundColor", Get(lights, "GroundColor"));
            b.Color("Color", Get(lights, "AmbientLight"));
            // The intensity too: the map writes it a moment after the look and writes it differently on
            // a reload, so leaving it to the map left the brightness of the ambient - and with it the
            // scene's tone - depending on how the scene was loaded.
            b.Float("Intensity", Get(lights, "AmbientIntensity"));
        }

        /// <summary>The skybox and its dynamic settings, and Unity's global fog.</summary>
        private static void WriteEnvironment(Writer b, object root)
        {
            object sky = Get(root, "skybox");
            if (sky != null)
            {
                b.Section("Sky");
                string cube = Get(sky, "selectedCubeMap") as string;
                // Graphics stored the full path, or "No skybox"; this plugin looks a sky up by its name.
                b.Line("Skybox", string.IsNullOrEmpty(cube) || cube == "No skybox" ? "" : System.IO.Path.GetFileNameWithoutExtension(cube));
                // Graphics swapped every plain Skybox/Cubemap sky for its ground-projection shader as it
                // loaded (SkyboxManager.LoadTexture -> ReplaceShader), then set the exposure, tint and
                // rotation on that. Here the swap is the Enhanced Sky Shader switch, which an older scene
                // with no groundProjectionSkybox block left off: the sky kept the bundle's own shader -
                // on many .cube files a cut-down copy without _Exposure - so the saved exposure (1.94 on
                // the scene this was found on) never reached the sky, and the ambient it gives came out
                // darker. The Sky module still swaps only the plain cubemap shaders, as Graphics did.
                if (string.IsNullOrEmpty(cube) == false && cube != "No skybox")
                    b.Line("EnhancedShader", "true");
                b.Float("Exposure", Get(sky, "exposure"));
                b.Float("Rotation", Get(sky, "rotation"));
                b.Color("Tint", Get(sky, "tint"));
                // Graphics' ground-projection sky shader turned the sky the wrong way; the fixed one
                // this plugin swaps in turns it the right way. The value above is in the old
                // convention; the flag has the Sky module mirror it once the swap is known to have
                // happened (not decidable here: the saved path is often stale - the plugin itself
                // finds the .cube by name, and a sky whose own shader survived keeps the value).
                if (string.IsNullOrEmpty(cube) == false && cube != "No skybox")
                    b.Line("LegacySkyRotation", "true");

                object g = Get(root, "groundProjectionSkybox");
                b.Bool("GroundProjection", Get(g, "projection"));
                b.Float("Horizon", Get(g, "horizon"));
                b.Float("Scale", Get(g, "scale"));
                b.Float("RotationZ", Get(g, "rotationZ"));
                b.Float("Temperature", Get(g, "temperature"));
                b.Float("TintBalance", Get(g, "tint"));
                b.Float("Vibrance", Get(g, "vibrance"));
                b.Float("Perceptual", Get(g, "perceptual"));
                b.Float("Hue", Get(g, "hue"));
                b.Float("Offset", Get(g, "offset"));
                b.Float("Power", Get(g, "power"));
                b.Float("Slope", Get(g, "slope"));

                object p = Get(root, "proceduralsky");
                b.Choice("SunDisk", Pick(Get(p, "sunDisk"), "None", "Simple", "HighQuality"));
                b.Float("SunSize", Get(p, "sunSize"));
                b.Float("SunSizeConvergence", Get(p, "sunsizeConvergence"));
                b.Float("AtmosphereThickness", Get(p, "atmosphereThickness"));
                b.Color("SkyTint", Get(p, "skyTint"));
                b.Color("GroundTint", Get(p, "groundTint"));

                object two = Get(root, "twopointsky");
                foreach (string s in new[] { "A", "B" })
                {
                    b.Color("Color" + s, Get(two, "color" + s));
                    b.Float("Intensity" + s, Get(two, "intensity" + s));
                    b.Vector3("Direction" + s, Get(two, "direction" + s));
                }

                object four = Get(root, "fourpointsky");
                string[] letters = { "A", "B", "C", "D" };
                for (int i = 0; i < 4; ++i)
                {
                    b.Color("Color" + (i + 1), Get(four, "color" + letters[i]));
                    b.Vector3("Direction" + (i + 1), Get(four, "direction" + letters[i]));
                    b.Float("Exponent" + (i + 1), Get(four, "exponent" + letters[i]));
                }

                object hemi = Get(root, "hemispheresky");
                b.Color("Top", Get(hemi, "Top"));
                b.Color("Middle", Get(hemi, "Middle"));
                b.Color("Bottom", Get(hemi, "Bottom"));

                // AIO Sky: Graphics' member name -> this module's key.
                object aio = Get(root, "aiosky");
                string[,] keys =
                {
                    { "sunColor", "SunColor" }, { "sunMin", "SunMin" }, { "sunMax", "SunMax" }, { "SunGlow", "SunGlow" },
                    { "AtmosphereStart", "AtmosphereStart" }, { "AtmosphereEnd", "AtmosphereEnd" }, { "DaySky", "DaySky" },
                    { "DayRange", "DayRange" }, { "DayAtmosphere", "DayAtmosphere" }, { "SunSetSky", "SunsetSky" },
                    { "setRange", "SunsetRange" }, { "NightSky", "NightSky" }, { "nightRange", "NightRange" },
                    { "NightAtmosphere", "NightAtmosphere" }, { "CloudsDensity", "CloudsDensity" },
                    { "CloudsDensitySkyEdge", "CloudsDensitySkyEdge" }, { "CloudsThickness", "CloudsThickness" },
                    { "DomeCurved", "DomeCurved" }, { "CloudsScale", "CloudsScale" }, { "DetailScale01", "DetailScale01" },
                    { "DetailScale02", "DetailScale02" }, { "DetailScale03", "DetailScale03" }, { "SunLightPower", "SunLightPower" },
                    { "DayTransmissionColor", "DayTransmissionColor" }, { "DayCloudsTransmission", "DayCloudsTransmission" },
                    { "AmbientLight", "AmbientLight" }, { "CloudsBrightness", "CloudsBrightness" }, { "CloudsContract", "CloudsContract" },
                    { "MoonLight", "MoonLight" }, { "MoonLightPower", "MoonLightPower" }, { "NightTransmissionColor", "NightTransmissionColor" },
                    { "NightCloudsTransmission", "NightCloudsTransmission" }, { "NightAmbientLight", "NightAmbientLight" },
                    { "NightCloudsBrightness", "NightCloudsBrightness" }, { "NightCloudsContract", "NightCloudsContract" },
                    { "CloudsShadowWeight", "CloudsShadowWeight" }, { "SunZoffset", "SunZOffset" }, { "CloudsRotation", "CloudsRotation" },
                    { "timeScale", "TimeScale" }, { "DistortionTime", "DistortionTime" }, { "BGscale", "StarScale" },
                    { "BGRotate", "StarRotate" }, { "moonScale", "MoonScale" }, { "FogColor", "FogColor" }, { "FogLevel", "FogLevel" },
                    { "GroundColor", "GroundColor" }, { "GroundLevel", "GroundLevel" },
                };
                for (int i = 0; i < keys.GetLength(0); ++i)
                {
                    object v = Get(aio, keys[i, 0]);
                    if (v is object[])
                        b.Color(keys[i, 1], v);
                    else
                        b.Float(keys[i, 1], v);
                }
                b.Vector("CloudsPan", Get(aio, "CloudsPan"));
                b.Vector3("MoonPosition", Get(aio, "MoonPosition"));
            }

            // NGSSSettings.Load used a number only when its override was ticked, a flag always.
            object ngss = Get(root, "ngss");
            if (ngss != null)
            {
                b.Section("NGSS");
                b.Bool("Enabled", Get(ngss, "Enabled"));
                b.Float("Samples", Set(ngss, "NGSS_SAMPLING_TEST"));
                b.Float("Filter", Set(ngss, "NGSS_SAMPLING_FILTER"));
                b.Float("SamplingDistance", Set(ngss, "NGSS_SAMPLING_DISTANCE"));
                b.Float("Softness", Set(ngss, "NGSS_SHADOWS_SOFTNESS"));
                b.Float("Opacity", Set(ngss, "NGSS_SHADOWS_OPACITY"));
                b.Bool("PCSS", Get(ngss, "NGSS_PCSS_ENABLED"));
                b.Float("PcssNear", Set(ngss, "NGSS_PCSS_SOFTNESS_NEAR"));
                b.Float("PcssFar", Set(ngss, "NGSS_PCSS_SOFTNESS_FAR"));
                b.Float("Dithering", Set(ngss, "NGSS_NOISE_TO_DITHERING_SCALE"));
                b.Bool("Denoiser", Get(ngss, "NGSS_DENOISER_ENABLED"));
                b.Float("DenoiserIterations", Set(ngss, "NGSS_DENOISER_ITERATIONS"));
                b.Float("DenoiserBlur", Set(ngss, "NGSS_DENOISER_BLUR"));
                b.Float("DenoiserEdge", Set(ngss, "NGSS_DENOISER_EDGE_TOLERANCE"));
                b.Bool("ReceiverPlaneBias", Get(ngss, "NGSS_RECEIVER_PLANE_BIAS"));
                b.Bool("CascadeBlending", Get(ngss, "NGSS_CASCADES_BLENDING"));
                b.Float("CascadeBlend", Set(ngss, "NGSS_CASCADES_BLENDING_VALUE"));
                b.Float("CascadeNormalization", Set(ngss, "NGSS_CASCADES_SOFTNESS_NORMALIZATION"));
                b.Bool("ForceHard", Get(ngss, "NGSS_FORCE_HARD_SHADOWS"));
                // NGSSSettings.LoadLocal: point and spot lights got the same value where the override
                // was ticked, and fallbacks of their own where it was not.
                b.Line("LocalSeparate", "true");
                b.Float("LocalSamples", Set(ngss, "NGSS_SAMPLING_TEST") ?? 16f);
                b.Float("LocalFilter", Set(ngss, "NGSS_SAMPLING_FILTER") ?? 64f);
                b.Float("LocalSamplingDistance", Set(ngss, "NGSS_SAMPLING_DISTANCE") ?? 200f);
                b.Float("LocalPcssNear", Set(ngss, "NGSS_PCSS_SOFTNESS_NEAR") ?? 0f);
                b.Float("LocalPcssFar", Set(ngss, "NGSS_PCSS_SOFTNESS_FAR") ?? 0.3f);
            }

            // AuraSettings: flags as they stood, numbers only with their override ticked (AuraManager's Load).
            object aura = Get(root, "aura");
            if (aura != null)
            {
                b.Section("Aura");
                b.Bool("Enabled", Get(aura, "Enabled"));
                foreach (string flag in new[] { "useDensity", "useScattering", "useAmbientLighting", "useColor", "useTint", "useExtinction" })
                    b.Bool(char.ToUpperInvariant(flag[0]) + flag.Substring(1), Get(aura, flag));
                foreach (string number in new[] { "density", "scattering", "ambientLightingStrength", "colorStrength", "tintStrength", "extinction",
                    "farClipPlaneDistance", "depthBiasCoefficient" })
                    b.Float(char.ToUpperInvariant(number[0]) + number.Substring(1), Set(aura, number));
                b.Color("Color", Get(aura, "color"));
                b.Color("Tint", Get(aura, "tint"));
                b.Bool("DisplayVolumetricLightingBuffer", Get(aura, "displayVolumetricLightingBuffer"));
                b.Bool("EnableDenoisingFilter", Get(aura, "EXPERIMENTAL_enableDenoisingFilter"));
                b.Choice("DenoisingFilterRange", Pick(Get(aura, "EXPERIMENTAL_denoisingFilterRange"), "OneNeighbour", "TwoNeighbours", "ThreeNeighbours"));
                b.Bool("EnableBlurFilter", Get(aura, "EXPERIMENTAL_enableBlurFilter"));
                b.Choice("BlurFilterRange", Pick(Get(aura, "EXPERIMENTAL_blurFilterRange"), "OneNeighbour", "ThreeNeighbours", "FiveNeighbours"));
                b.Choice("BlurFilterType", Pick(Get(aura, "EXPERIMENTAL_blurFilterType"), "Box", "Gaussian"));
                b.Float("BlurFilterGaussianDeviation", Set(aura, "EXPERIMENTAL_blurFilterGaussianDeviation"));
            }

            object volumetric2 = Get(root, "volumetric2");
            if (volumetric2 is Dictionary<object, object> v2)
            {
                b.Section("VolumetricLights2");
                foreach (KeyValuePair<object, object> pair in v2)
                {
                    if (pair.Value is bool)
                        b.Bool(pair.Key as string, pair.Value);
                    else if (IsNumber(pair.Value))
                        b.Number(pair.Key as string, pair.Value);
                }
            }

            // ContactShadowsSettings.Load: numbers only with their override ticked.
            object contact = Get(root, "contactshadows");
            if (contact != null)
            {
                b.Section("ContactShadows");
                b.Bool("Enabled", Get(contact, "enabled"));
                if (Get(contact, "LightName") is string light)
                    b.Line("LightName", light);
                b.Float("RejectionDepth", Set(contact, "RejectionDepth"));
                b.Float("SampleCount", Set(contact, "SampleCount"));
                b.Float("TemporalFilter", Set(contact, "TemporalFilter"));
                b.Bool("Downsample", Get(contact, "Downsample"));
            }

            object volumetric = Get(root, "volumetric");
            if (volumetric != null)
            {
                b.Section("VolumetricLights");
                b.Bool("Enabled", Get(volumetric, "Enabled"));
                b.Choice("Resolution", Pick(Get(volumetric, "Resolution"), "Full", "Half", "Quarter"));
                b.Bool("BilateralBlur", Get(volumetric, "UseBilateralBlur"));
                b.Bool("Visualize", Get(volumetric, "VisualizeLightTexture"));
            }

            object fog = Get(root, "fog");
            if (fog != null)
            {
                // GlobalFogSettings.Load used every value as stored, whatever its override.
                b.Section("GlobalFog");
                b.Bool("Enabled", Get(fog, "Enabled"));
                b.Bool("DistanceFog", Get(fog, "distanceFog"));
                b.Bool("ExcludeFarPixels", Get(fog, "excludeFarPixels"));
                b.Bool("RadialDistance", Get(fog, "useRadialDistance"));
                b.Float("Height", Get(fog, "height"));
                b.Float("HeightDensity", Get(fog, "heightDensity"));
                b.Float("StartDistance", Get(fog, "startDistance"));
                b.Color("Color", Get(fog, "fogColor"));
                b.Choice("Mode", Pick(Get(fog, "fogMode"), null, "Linear", "Exponential", "ExponentialSquared"));
            }
        }

        /// <summary>Graphics' own PPv2 effects (the ones this plugin draws from Graphics' shaders).</summary>
        private static void WriteEffects(Writer b, object root, object pp)
        {
            object o = Get(pp, "BeautifyBloom");
            if (o != null)
            {
                b.Section("Bloom");
                b.Float("BIntensity", Get(o, "bloomIntensity"));
                b.Float("BThreshold", Get(o, "bloomThreshold"));
                b.Float("MaxBrightness", Get(o, "bloomMaxBrightness"));
                b.Float("DepthAtten", Get(o, "bloomDepthAtten"));
                b.Bool("Antiflicker", Get(o, "bloomAntiflicker"));
                b.Bool("Ultra", Get(o, "bloomUltra"));
                b.Bool("Customize", Get(o, "bloomCustomize"));
                for (int i = 0; i < 6; ++i)
                {
                    b.Float("Weight" + i, Get(o, "bloomWeight" + i));
                    b.Float("Boost" + i, Get(o, "bloomBoost" + i));
                }
                b.Float("FlareIntensity", Get(o, "anamorphicFlaresIntensity"));
                b.Float("FlareThreshold", Get(o, "anamorphicFlaresThreshold"));
                b.Float("FlareSpread", Get(o, "anamorphicFlaresSpread"));
                b.Color("FlareTint", Get(o, "anamorphicFlaresTint"));
                b.Bool("FlareVertical", Get(o, "anamorphicFlaresVertical"));
                b.Float("FlareDepthAtten", Get(o, "anamorphicFlaresDepthAtten"));
                b.Bool("FlareAntiflicker", Get(o, "anamorphicFlaresAntiflicker"));
                b.Bool("FlareUltra", Get(o, "anamorphicFlaresUltra"));
                if (Bool(Get(o, "enabled"), false))
                {
                    b.Float("DirtIntensity", Get(o, "lensDirtIntensity"));
                    b.Float("DirtThreshold", Get(o, "lensDirtThreshold"));
                    b.Float("DirtSpread", Get(o, "lensDirtSpread"));
                }

                float sun = IsNumber(Get(o, "sunFlaresIntensity")) ? Convert.ToSingle(Get(o, "sunFlaresIntensity"), CultureInfo.InvariantCulture) : 0f;
                b.Section("SunFlares");
                b.Line("Enabled", sun > 0f && Bool(Get(o, "enabled"), false) ? "true" : "false");
                b.Float("Intensity", Get(o, "sunFlaresIntensity"));
                b.Color("Tint", Get(o, "sunFlaresTint"));
                b.Float("SunIntensity", Get(o, "sunFlaresSunIntensity"));
                b.Float("DiskSize", Get(o, "sunFlaresSunDiskSize"));
                b.Float("DiffractionIntensity", Get(o, "sunFlaresSunRayDiffractionIntensity"));
                b.Float("DiffractionThreshold", Get(o, "sunFlaresSunRayDiffractionThreshold"));
                b.Float("SolarWindSpeed", Get(o, "sunFlaresSolarWindSpeed"));
                b.Bool("RotationDeadZone", Get(o, "sunFlaresRotationDeadZone"));
                b.Float("Downsampling", Get(o, "sunFlaresDownsampling"));
                for (int g = 1; g <= 2; ++g)
                {
                    b.Float("Ray" + g + "Length", Get(o, "sunFlaresCoronaRays" + g + "Length"));
                    b.Float("Ray" + g + "Streaks", Get(o, "sunFlaresCoronaRays" + g + "Streaks"));
                    b.Float("Ray" + g + "Spread", Get(o, "sunFlaresCoronaRays" + g + "Spread"));
                    b.Float("Ray" + g + "Angle", Get(o, "sunFlaresCoronaRays" + g + "AngleOffset"));
                }
                for (int g = 1; g <= 4; ++g)
                {
                    b.Float("Ghost" + g + "Size", Get(o, "sunFlaresGhosts" + g + "Size"));
                    b.Float("Ghost" + g + "Offset", Get(o, "sunFlaresGhosts" + g + "Offset"));
                    b.Float("Ghost" + g + "Brightness", Get(o, "sunFlaresGhosts" + g + "Brightness"));
                }
                b.Float("HaloOffset", Get(o, "sunFlaresHaloOffset"));
                b.Float("HaloAmplitude", Get(o, "sunFlaresHaloAmplitude"));
                b.Float("HaloIntensity", Get(o, "sunFlaresHaloIntensity"));
            }

            o = Get(pp, "SunShaftsHDR");
            b.Section("SunShafts");
            b.Bool("Enabled", Get(o, "enabled"));
            b.Choice("Source", Bool(Get(o, "connectSun"), false) ? "Sun" : Get(o, "sunTransform") != null ? "Position" : null);
            b.Vector("Position", Get(o, "sunTransform"));
            b.Float("RangeIterations", Get(o, "radialBlurIterations"));
            b.Color("Color", Get(o, "sunColor"));
            b.Color("Threshold", Get(o, "sunThreshold"));
            b.Float("Range", Get(o, "sunShaftBlurRadius"));
            b.Float("Intensity", Get(o, "sunShaftIntensity"));
            b.Float("MaxRadius", Get(o, "maxRadius"));
            b.Float("Blend", Get(o, "blend"));
            b.Bool("UseDepthTexture", Get(o, "useDepthTexture"));

            o = Get(pp, "OklabGrading");
            b.Section("Oklab");
            b.Float("Lightness", Get(o, "lightness"));
            b.Float("Chroma", Get(o, "chroma"));
            b.Float("Contrast", Get(o, "contrast"));
            b.Float("HueShift", Get(o, "hueShift"));
            bool oklab = Differs(Get(o, "lightness"), 1f) || Differs(Get(o, "chroma"), 1f) || Differs(Get(o, "contrast"), 1f) || Differs(Get(o, "hueShift"), 0f);
            b.Line("Enabled", oklab ? "true" : "false");

            o = Get(pp, "ColorClipping");
            b.Section("Clipping");
            b.Bool("Enabled", Get(o, "enabled"));
            b.Float("ShadowThreshold", Get(o, "shadowThreshold"));
            b.Float("HighlightThreshold", Get(o, "highlightThreshold"));
            b.Bool("ShowShadows", Get(o, "showShadows"));
            b.Bool("ShowHighlights", Get(o, "showHighlights"));

            o = Get(pp, "HeightFog");
            b.Section("AtmosphericFog");
            b.Bool("Enabled", Get(o, "enabled"));
            b.Float("Density", Get(o, "density"));
            b.Float("MinDistance", Get(o, "minDistnace"));
            b.Float("SmoothLength", Get(o, "smoothLength"));
            b.Color("AmbientColor", Get(o, "fogAmbientColor"));
            b.Float("ProbeInfluence", Get(o, "ambientProbeInfluence"));
            b.Float("SunStrength", Get(o, "sunLightStength"));
            b.Choice("SunMode", Pick(Get(o, "sunMode"), "Multiply", "Override"));
            b.Color("SunColor", Get(o, "sunColor"));
            b.Float("Phase", Get(o, "phase"));
            b.Float("PhaseW0", Get(o, "phaseW0"));
            b.Float("PhaseW1", Get(o, "phaseW1"));
            b.Float("MinHeight", Get(o, "minHeight"));
            b.Float("TransitionLength", Get(o, "transitionLength"));
            b.Bool("SkyHandling", Get(o, "skyHandling"));
            b.Float("SkyPower", Get(o, "skyPower"));
            b.Vector("SkyFillRange", Get(o, "skyFillRange"));
            b.Bool("Noise", Get(o, "enableNoise"));
            b.Float("NoiseDistance", Get(o, "noiseMaxDistnace"));
            b.Float("NoiseSteps", Get(o, "noiseStepCount"));
            b.Float("NoisePower", Get(o, "noisePower"));
            b.Float("WindSpeed1", Get(o, "windSpeed1"));
            b.Vector("WindDirection1", Get(o, "windDirection1"));
            b.Vector("WindScale1", Get(o, "windScale1"));
            b.Float("WindSpeed2", Get(o, "windSpeed2"));
            b.Vector("WindDirection2", Get(o, "windDirection2"));
            b.Vector("WindScale2", Get(o, "windScale2"));

            o = Get(pp, "ChromaticDistortion");
            b.Section("ChromaticDistortion");
            b.Bool("Enabled", Get(o, "enabled"));
            b.Float("Distortion", Get(o, "distortion"));
            b.Float("Dispersion", Get(o, "dispersion"));
            b.Bool("Fit", Get(o, "Fit"));

            o = Get(pp, "Sharpen3in1");
            b.Section("Sharpen");
            b.Bool("Enabled", Get(o, "enabled"));
            b.Choice("Method", Pick(Get(o, "Version"), "Threshold", "Unsharp", "Strong"));
            b.Float("Sharpness", Get(o, "Sharpness"));
            b.Float("Strength", Get(o, "Strength"));
            b.Float("Threshold", Get(o, "Threshold"));

            o = Get(pp, "TiltShiftBokeh");
            b.Section("TiltShift");
            b.Bool("Enabled", Get(o, "enabled"));
            b.Bool("Preview", Get(o, "preview"));
            b.Float("Offset", Get(o, "offset"));
            b.Float("Area", Get(o, "area"));
            b.Float("Spread", Get(o, "spread"));
            b.Float("Samples", Get(o, "samples"));
            b.Float("Radius", Get(o, "radius"));
            b.Bool("Distortion", Get(o, "useDistortion"));
            b.Float("CubicDistortion", Get(o, "cubicDistortion"));
            b.Float("DistortionScale", Get(o, "distortionScale"));

            o = Get(pp, "Pixelize");
            b.Section("Pixelize");
            b.Bool("Enabled", Get(o, "enabled"));
            b.Choice("Shape", Pick(Get(o, "Type"), "Led", "Hexagon", "Square"));
            b.Float("PixelSize", Get(o, "pixelSize"));
            b.Float("LedRadius", Get(o, "ledRadius"));
            b.Color("Background", Get(o, "BackgroundColor"));
            b.Bool("AutoRatio", Get(o, "useAutoScreenRatio"));
            b.Float("PixelRatio", Get(o, "pixelRatio"));
            b.Float("ScaleX", Get(o, "pixelScaleX"));
            b.Float("ScaleY", Get(o, "pixelScaleY"));

            o = Get(pp, "CRTTube");
            b.Section("CRT");
            b.Bool("Enabled", Get(o, "enabled"));
            b.Float("Bleeding", Get(o, "bleeding"));
            b.Float("Fringing", Get(o, "fringing"));
            b.Float("Scanline", Get(o, "scanline"));

            o = Get(pp, "EdgeDetection");
            int algorithm = Int(Get(o, "algorithm"), 0);
            b.Section("EdgeDetection");
            b.Bool("Enabled", Get(o, "enabled"));
            b.Choice("Algorithm", Pick(algorithm % 3, "Roberts", "Sobel", "Scharr"));
            b.Line("Neon", algorithm >= 3 ? "true" : "false");
            b.Float("EdgeWidth", Get(o, "edgeWidth"));
            b.Color("EdgeColor", Get(o, "edgeColor"));
            b.Color("Background", Get(o, "backgroundColor"));
            b.Color("NeonBackground", Get(o, "backgroundNeon"));
            b.Float("BackgroundFade", Get(o, "backgroundFade"));
            b.Float("Brightness", Get(o, "brigtness"));

            object asciiA = Get(pp, "AsciiFxA"), asciiB = Get(pp, "AsciiFxB");
            bool before = Bool(Get(asciiB, "enabled"), false);
            o = before ? asciiB : asciiA;
            b.Section("Ascii");
            b.Line("Enabled", before || Bool(Get(asciiA, "enabled"), false) ? "true" : "false");
            b.Choice("Stage", before ? "BeforeGrading" : "AfterGrading");
            b.Color("Tint", Get(o, "colorTint"));
            b.Float("BlendRatio", Get(o, "blendRatio"));
            b.Float("Scale", Get(o, "scaleFactor"));

            o = Get(pp, "LightLeaksPPS");
            b.Section("LightLeaks");
            b.Bool("Enabled", Get(o, "enabled"));
            b.Bool("ScreenBlend", Get(o, "useScreenBlendmode"));
            b.Float("Intensity", Get(o, "intensity"));
            b.Float("Red", Get(o, "redContribution"));
            b.Float("Yellow", Get(o, "yellowContribution"));
            b.Float("Blue", Get(o, "blueContribution"));
            b.Float("MoveSpeed", Get(o, "moveSpeed"));

            o = Get(pp, "GlitchRGBSplit");
            int style = Int(Get(o, "Version"), 0);
            b.Section("RGBSplit");
            b.Bool("Enabled", Get(o, "enabled"));
            b.Choice("Style", Pick(style, "V1", "V2", "V3", "V4", "V5"));
            b.Choice("Direction", Pick(Get(o, "SplitDirection"), "Horizontal", "Vertical", "Diagonal"));
            b.Choice("Interval", Pick(Get(o, "Interval"), "Constant", "Periodic", "Random"));
            b.Float("Fading", Get(o, "Fading"));
            b.Float(style == 2 ? "Amount3" : "Amount", Get(o, "Amount"));
            b.Float(style >= 3 ? "SlowSpeed" : "Speed", Get(o, "Speed"));
            b.Float("CenterFading", Get(o, "CenterFading"));
            b.Float("AmountR", Get(o, "AmountR"));
            b.Float("AmountB", Get(o, "AmountB"));
            b.Float("Amplitude", Get(o, "Amplitude"));
            b.Float("Frequency", Get(o, "Frequency"));
            b.Float("Intensity", Get(o, "Intensity"));

            o = Get(pp, "GlitchImageBlock");
            b.Section("ImageBlock");
            b.Bool("Enabled", Get(o, "enabled"));
            b.Float("Fade", Get(o, "Fade"));
            b.Float("Speed", Get(o, "Speed"));
            b.Float("Amount", Get(o, "Amount"));
            b.Float("Layer1U", Get(o, "BlockLayer1_U"));
            b.Float("Layer1V", Get(o, "BlockLayer1_V"));
            b.Float("Layer2U", Get(o, "BlockLayer2_U"));
            b.Float("Layer2V", Get(o, "BlockLayer2_V"));
            b.Float("Layer1Intensity", Get(o, "BlockLayer1_Indensity"));
            b.Float("Layer2Intensity", Get(o, "BlockLayer2_Indensity"));
            b.Float("RGBSplitIntensity", Get(o, "RGBSplitIndensity"));
            b.Float("BlockSize", Get(o, "BlockSize"));
            b.Float("MaxSplitX", Get(o, "MaxRGBSplitX"));
            b.Float("MaxSplitY", Get(o, "MaxRGBSplitY"));
            b.Bool("Debug", Get(o, "BlockVisualizeDebug"));

            o = Get(pp, "AnalogNoise");
            b.Section("AnalogNoise");
            b.Bool("Enabled", Get(o, "enabled"));
            b.Float("Speed", Get(o, "NoiseSpeed"));
            b.Float("Fading", Get(o, "NoiseFading"));
            b.Float("JitterThreshold", Get(o, "LuminanceJitterThreshold"));

            o = Get(pp, "ScanLineJitter");
            b.Section("ScanLineJitter");
            b.Bool("Enabled", Get(o, "enabled"));
            b.Choice("Direction", Pick(Get(o, "JitterDirection"), "Horizontal", "Vertical"));
            b.Choice("Interval", Pick(Get(o, "intervalType"), "Constant", "Periodic", "Random"));
            b.Float("Frequency", Get(o, "frequency"));
            b.Float("Intensity", Get(o, "JitterIndensity"));
        }

        private static bool Differs(object v, float neutral)
        {
            return IsNumber(v) && UnityEngine.Mathf.Abs(Convert.ToSingle(v, CultureInfo.InvariantCulture) - neutral) > 1e-4f;
        }

        /// <summary>The game profile's lens distortion as the LensDistortion section; PPv2's defaults where its overrides are off.</summary>
        private static void WriteGameLensDistortion(Writer b)
        {
            UnityEngine.Rendering.PostProcessing.LensDistortion ld = GameProfile.Settings<UnityEngine.Rendering.PostProcessing.LensDistortion>();
            b.Section("LensDistortion");
            bool on = ld != null && ld.enabled.overrideState && ld.enabled.value;
            b.Line("Enabled", on ? "true" : "false");
            if (on == false)
                return;
            Func<UnityEngine.Rendering.PostProcessing.FloatParameter, float, float> v = (p, d) => p.overrideState ? p.value : d;
            b.Float("Intensity", v(ld.intensity, 0f));
            b.Float("IntensityX", v(ld.intensityX, 1f));
            b.Float("IntensityY", v(ld.intensityY, 1f));
            b.Float("CenterX", v(ld.centerX, 0f));
            b.Float("CenterY", v(ld.centerY, 0f));
            b.Float("Scale", v(ld.scale, 1f));
        }

        /// <summary>The AgX block's values both layers use whatever the mode: the pre layer's own exposure and the post layer's background LUT.</summary>
        /// <summary>
        /// Graphics' ColorBoost as this plugin's vibrance. Measured, its saturation factor was
        /// 1 + 3 * boost * (1 - S) where the vibrance here is 1 + amount * (1 - S): three times the
        /// value is the same strength, as far as the slider goes.
        /// </summary>
        private static object Vibrance(object boost)
        {
            return IsNumber(boost) ? (object)UnityEngine.Mathf.Clamp(F(boost) * 3f, -1f, 1f) : null;
        }

        #region Reading
        // The maps under "pp": PPv2 effect settings, where an override that is off means the default.
        private static readonly HashSet<object> _volume = new HashSet<object>();

        /// <summary>
        /// A member of a map, with the { value, overrideState } wrapper taken off.
        ///
        /// Under "pp" - PPv2's own volume settings - the override is honoured the way PPv2 honoured it:
        /// a value whose override is off was not in effect, PPv2's default was, so it reads as missing.
        /// Where a module's default differs from PPv2's (intensities PPv2 starts at 0, its None
        /// tonemapper), the reader puts PPv2's in with ??; elsewhere the module keeps its default (Graphics' dumps are full of stale values behind an
        /// unticked override, a mixer at +-200, say); and an effect whose "enabled" override is off
        /// was off. Anywhere else the value is returned as stored, because Graphics' own settings
        /// differ class by class - GlobalFog loads .value whatever the override, GTAO and FSR's
        /// sharpness fall back to their default - so those sites use <see cref="Set"/> where
        /// Graphics did.
        /// </summary>
        private static object Get(object map, string key)
        {
            var dict = map as Dictionary<object, object>;
            object v;
            if (dict == null || dict.TryGetValue(key, out v) == false)
                return null;
            bool volume = _volume.Contains(map) || (key == "pp" && map == _root);
            var wrapped = v as Dictionary<object, object>;
            object inner, state;
            if (wrapped == null || wrapped.Count > 2 || wrapped.TryGetValue("value", out inner) == false || wrapped.TryGetValue("overrideState", out state) == false)
            {
                if (volume && v is Dictionary<object, object>)
                    _volume.Add(v);
                return v;
            }
            if (volume && state is bool on && on == false)
            {
                if (key == "enabled")
                    return false;
                // PPv2 ignores all non-overridden parameters, including booleans.
                // Returning stale bool values here bypassed each effect's default.
                return null;
            }
            return inner;
        }

        /// <summary>A wrapped value only when its override is ticked: the Graphics settings that fell back to a default otherwise.</summary>
        private static object Set(object map, string key)
        {
            var wrapped = (map as Dictionary<object, object>) is Dictionary<object, object> d && d.TryGetValue(key, out object v) ? v as Dictionary<object, object> : null;
            if (wrapped != null && wrapped.TryGetValue("overrideState", out object state) && state is bool on && on == false)
                return null;
            return Get(map, key);
        }

        private static object _root;

        private static object Item(object array, int index)
        {
            var a = array as object[];
            return a != null && index < a.Length ? a[index] : null;
        }

        private static bool ToColor(object v, out UnityEngine.Color color)
        {
            var a = v as object[];
            color = UnityEngine.Color.white;
            if (a == null || a.Length < 3 || IsNumber(a[0]) == false)
                return false;
            color = new UnityEngine.Color(F(a[0]), F(a[1]), F(a[2]), 1f);
            return true;
        }

        private static float F(object v)
        {
            return Convert.ToSingle(v, CultureInfo.InvariantCulture);
        }

        private static bool IsNumber(object v)
        {
            return v is byte || v is sbyte || v is short || v is ushort || v is int || v is uint || v is long || v is ulong || v is float || v is double;
        }

        private static int Int(object v, int fallback)
        {
            return IsNumber(v) ? Convert.ToInt32(v, CultureInfo.InvariantCulture) : fallback;
        }

        private static bool Bool(object v, bool fallback)
        {
            return v is bool b ? b : fallback;
        }

        /// <summary>An index into one of the modules' name lists, as the name; null when out of range.</summary>
        private static string Name(object v, string[] names)
        {
            return Pick(v, names);
        }

        /// <summary>An enum stored as its number, by name; null when out of range.</summary>
        private static string Pick(object v, params string[] names)
        {
            int i = Int(v, -1);
            return i >= 0 && i < names.Length ? names[i] : null;
        }
        #endregion

        /// <summary>Preset text, skipping every value that was missing or of the wrong kind.</summary>
        private sealed class Writer
        {
            private readonly StringBuilder _b = new StringBuilder("# Imported from a Graphics scene\n");

            public void Section(string id)
            {
                _b.Append('\n').Append('[').Append(id).Append("]\n");
            }

            public void Line(string key, string value)
            {
                _b.Append(key).Append(" = ").Append(value).Append('\n');
            }

            public void Float(string key, object v)
            {
                if (IsNumber(v))
                    Line(key, Convert.ToSingle(v, CultureInfo.InvariantCulture).ToString("R", CultureInfo.InvariantCulture));
            }

            /// <summary>A number as it was stored: an integer exactly (a layer mask), anything else as a float.</summary>
            public void Number(string key, object v)
            {
                if (v is byte || v is sbyte || v is short || v is ushort || v is int || v is uint || v is long || v is ulong)
                    Line(key, Convert.ToInt64(v, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture));
                else
                    Float(key, v);
            }

            public void Bool(string key, object v)
            {
                if (v is bool b)
                    Line(key, b ? "true" : "false");
            }

            public void Choice(string key, string name)
            {
                if (name != null)
                    Line(key, name);
            }

            public void Color(string key, object v, bool alpha = false)
            {
                var a = v as object[];
                if (a == null || a.Length < 3 || IsNumber(a[0]) == false)
                    return;
                float w = alpha && a.Length >= 4 && IsNumber(a[3]) ? F(a[3]) : 1f;
                var c = new UnityEngine.Color(F(a[0]), F(a[1]), F(a[2]), w);
                Line(key, ColorParam.Hex(c, alpha));
            }

            public void Vector(string key, object v)
            {
                var a = v as object[];
                if (a == null || a.Length < 2 || IsNumber(a[0]) == false)
                    return;
                var parts = new string[a.Length];
                for (int i = 0; i < a.Length; ++i)
                    parts[i] = F(a[i]).ToString("R", CultureInfo.InvariantCulture);
                Line(key, string.Join(", ", parts));
            }

            /// <summary>The first three components of a vector (a Vector4 direction, say).</summary>
            public void Vector3(string key, object v)
            {
                var a = v as object[];
                if (a == null || a.Length < 3 || IsNumber(a[0]) == false)
                    return;
                Line(key, F(a[0]).ToString("R", CultureInfo.InvariantCulture) + ", " + F(a[1]).ToString("R", CultureInfo.InvariantCulture) + ", " + F(a[2]).ToString("R", CultureInfo.InvariantCulture));
            }

            /// <summary>A file Graphics stored by path, as the name this plugin looks up in its folder.</summary>
            public void File(string key, object v)
            {
                if (v is string path && path.Length > 0)
                    Line(key, System.IO.Path.GetFileNameWithoutExtension(path));
            }

            /// <summary>A PPv2 trackball (rgb hue, w offset) as the colour and level this plugin shows.</summary>
            public void Wheel(string key, object v)
            {
                var a = v as object[];
                if (a == null || a.Length < 4 || IsNumber(a[0]) == false)
                    return;
                float r = F(a[0]), g = F(a[1]), b = F(a[2]);
                // PPv2 takes the luminance out, so any grey (black included) means no tint: shown as
                // white. A tint keeps its values, which set its strength.
                bool grey = UnityEngine.Mathf.Abs(r - g) < 1e-4f && UnityEngine.Mathf.Abs(g - b) < 1e-4f;
                var c = grey ? UnityEngine.Color.white
                    : new UnityEngine.Color(UnityEngine.Mathf.Clamp01(r), UnityEngine.Mathf.Clamp01(g), UnityEngine.Mathf.Clamp01(b), 1f);
                Line(key, ColorParam.Hex(c));
                Line(key + "Offset", F(a[3]).ToString("R", CultureInfo.InvariantCulture));
            }

            /// <summary>An ASC CDL vector (rgb colour, w value) as the colour and value this plugin shows.</summary>
            public void Cdl(string key, object v)
            {
                var a = v as object[];
                if (a == null || a.Length < 4 || IsNumber(a[0]) == false)
                    return;
                Line(key, ColorParam.Hex(new UnityEngine.Color(UnityEngine.Mathf.Clamp01(F(a[0])), UnityEngine.Mathf.Clamp01(F(a[1])), UnityEngine.Mathf.Clamp01(F(a[2])), 1f)));
                Line(key + "Value", F(a[3]).ToString("R", CultureInfo.InvariantCulture));
            }

            private static float F(object v)
            {
                return Convert.ToSingle(v, CultureInfo.InvariantCulture);
            }

            public override string ToString()
            {
                return _b.ToString();
            }
        }
    }
}
