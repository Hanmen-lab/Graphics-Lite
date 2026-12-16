#ifndef VOLUMETRIC_LIGHTS_KEYWORD_FREE
#define VOLUMETRIC_LIGHTS_KEYWORD_FREE

// HS2PostProcessing: Volumetric Lights 2 without shader keywords.
//
// Unity 2018.4 has room for 256 shader keywords in all, and a heavy HS2 scene fills it. The light's
// multi_compile keywords (VL_SPOT ... VL_PHYSICAL_ATTEN, 13 of them) were then ignored and every
// light ran the first variant: a spot without shadows, cookie or noise. These per-material values
// replace them. The C# side (Effects/VolumetricLights2/VLKeywords.cs) sets them where it used to set
// the keywords; each is the same for a whole draw, so the branches below are uniform.

float _VLLightType;     // 0 spot, 1 spot with cookie, 2 point, 3 area rect, 4 area disc
float _VLShadowMode;    // 0 none, 1 shadow map, 2 shadow map with translucency, 3 cubemap
float _VLNoise;         // 1: 3D noise in the density
float _VLBlueNoise;     // 1: blue-noise jitter
float _VLPhysicalAtten; // 1: physical (quadratic) attenuation
float _VLDirectLight;   // 0 off, 1 additive, 2 blend
float _VLCustomBounds;  // 1: clipped to custom bounds

#define VL_IS_SPOT_ANY        (_VLLightType < 1.5)
#define VL_IS_SPOT_COOKIE     (_VLLightType > 0.5 && _VLLightType < 1.5)
#define VL_IS_POINT           (_VLLightType > 1.5 && _VLLightType < 2.5)
#define VL_IS_AREA_RECT       (_VLLightType > 2.5 && _VLLightType < 3.5)
#define VL_IS_AREA_DISC       (_VLLightType > 3.5)

#define VL_HAS_SHADOWS        (_VLShadowMode > 0.5 && _VLShadowMode < 1.5)
#define VL_HAS_TRANSLUCENCY   (_VLShadowMode > 1.5 && _VLShadowMode < 2.5)
#define VL_HAS_CUBEMAP        (_VLShadowMode > 2.5)

#define VL_HAS_NOISE          (_VLNoise > 0.5)
#define VL_HAS_BLUENOISE      (_VLBlueNoise > 0.5)
#define VL_HAS_PHYSICAL_ATTEN (_VLPhysicalAtten > 0.5)
#define VL_HAS_DIRECT_LIGHT   (_VLDirectLight > 0.5)
#define VL_DIRECT_LIGHT_BLEND (_VLDirectLight > 1.5)
#define VL_HAS_CUSTOM_BOUNDS  (_VLCustomBounds > 0.5)

#endif // VOLUMETRIC_LIGHTS_KEYWORD_FREE
