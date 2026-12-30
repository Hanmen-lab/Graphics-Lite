// Upgrade NOTE: replaced '_CameraToWorld' with 'unity_CameraToWorld'
// Upgrade NOTE: replaced '_LightMatrix0' with 'unity_WorldToLight'

#ifndef A_FRAMEWORK_DEFERRED_CGINC
#define A_FRAMEWORK_DEFERRED_CGINC

#include "Assets/HSSSS/Config.cginc"
#include "Assets/HSSSS/Framework/Surface.cginc"
#include "Assets/HSSSS/Framework/Utility.cginc"

#include "Assets/HSSSS/Framework/Direct.cginc"
#include "Assets/HSSSS/Framework/Lighting.cginc"

#include "HLSLSupport.cginc"
#include "UnityCG.cginc"
#include "UnityPBSLighting.cginc"
#include "UnityStandardBRDF.cginc"
#include "UnityStandardUtils.cginc"

#include "Assets/HSSSS/NGSS/UnityDeferredLibrary.cginc"
#include "Assets/HSSSS/Unity/DirectOcclusion.cginc"

sampler2D _CameraGBufferTexture0;
sampler2D _CameraGBufferTexture1;
sampler2D _CameraGBufferTexture2;
// Copy of GBuffer2 taken at AfterGBuffer, before the decal system writes into its alpha.
// Published by DeferredRenderer's "HSSSS.SkinMask" command buffer.
//
// Guarded: Lighting/StandardSkin.cginc declares the same sampler and the deferred shading shaders
// include it BEFORE this file, so only the first one through may declare it.
#ifndef HSSSS_SKINMASK_BUFFER_DECLARED
#define HSSSS_SKINMASK_BUFFER_DECLARED
sampler2D _HSSSSSkinMaskBuffer;
#endif

// Rainy screen-space wetness: copy of GBuffer2 taken BEFORE the wetness pass rewrites it.
// Published by ScreenSpaceWetnessRenderer's command buffer; sampled so direct diffuse can use
// the dry normal while specular keeps the wet one.
#if defined(_RAINY_WETNESS)
    sampler2D _RainyDryNormal;
#endif

uniform sampler2D _ScreenSpaceShadowMap;

inline half2 SampleShadow(float3 pos, float depth, float fadeDist, float2 uv, half ndotl)
{
    half2 shadow = 0.0h;

#ifdef SHADOWS_OFF
    shadow = 1.0h;
#else
    shadow = tex2D(_ScreenSpaceShadowMap, uv);

    #if defined(SPOT)|| defined(POINT)
        ComputeDirectOcclusion(pos, normalize(_LightPos.xyz - pos), uv, shadow);
    #elif defined(DIRECTIONAL)
        ComputeDirectOcclusion(pos, -_LightDir.xyz, uv, shadow);
    #endif

    shadow.x = lerp(shadow.x, 1.0h, _LightShadowData.x);

    float fade = fadeDist * _LightShadowData.z + _LightShadowData.w;
    fade = saturate(fade);
    shadow.x = saturate(shadow.x + fade);
#endif

    return shadow;
}

ASurface aDeferredSurface(inout unity_v2f_deferred i)
{
    i.ray = i.ray * (_ProjectionParams.z / i.ray.z);

    float2 uv = i.uv.xy / i.uv.w;
    ASurface s = aCreateSurface();

    float depth = Linear01Depth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv));
    float4 vpos = float4(i.ray * depth,1);
    float3 positionWorld = mul(unity_CameraToWorld, vpos).xyz;

    s.viewDepth = vpos.z;

    half4 gbuffer0 = tex2D(_CameraGBufferTexture0, uv);
    half4 gbuffer1 = tex2D(_CameraGBufferTexture1, uv);
    half4 gbuffer2 = tex2D(_CameraGBufferTexture2, uv);

    s.screenUv = uv;
    s.positionWorld = positionWorld;

    s.albedo = gbuffer0.rgb;
    s.ambientOcclusion = gbuffer0.a;

    s.f0 = gbuffer1.rgb;
    s.roughness = 1.0h - gbuffer1.a;

    s.normalWorld = normalize(gbuffer2.rgb * 2.0h - 1.0h);

    #if defined(_RAINY_WETNESS)
        s.dryNormalWorld = normalize(tex2D(_RainyDryNormal, uv).rgb * 2.0h - 1.0h);
    #else
        s.dryNormalWorld = s.normalWorld;
    #endif

    // Scattering profile ID comes from the PRE-DECAL snapshot, not the live G-buffer.
    //
    // GBuffer2's alpha is not a flag here - it selects one of four scattering profiles, and because
    // GBuffer2 is ARGB2101010 that alpha carries exactly two bits, giving the four levels
    // 0, 1/3, 2/3, 1 that round() below maps to profiles 3, 2, 1, 0.
    //
    // Stock Unity deferred leaves that channel unused, so the decal system feels free to write its
    // normal blend factor into it at BeforeReflections. With Normal Edge Blending on that factor is
    // (1 - dist^3) across the WHOLE decal quad - a smooth radial gradient - which quantises into
    // four bands and changes the skin's scattering profile in concentric rings. That is the circle
    // seen around POM decals, and it is the quad's footprint rather than the decal's own shape.
    // With edge blending off the factor is zero wherever the decal texture is transparent, the
    // profile is left alone, and HSSSS and non-HSSSS look identical - exactly as observed.
    //
    // OldSSS never reads this channel, which is why only HSSSS shows it.
    //
    // Sampled here rather than fixed in the blur: this is the LIGHTING pass, and the profile it
    // picks is what actually changes how the skin is shaded.
    half4 skinMask = tex2D(_HSSSSSkinMaskBuffer, uv);
    s.scatteringMask = round(mad(skinMask.a, -3.0f, 3.0f));

    s.viewDirWorld = normalize(UnityWorldSpaceViewDir(positionWorld));
    s.beckmannRoughness = aLinearToBeckmannRoughness(s.roughness);

    aUpdateViewData(s);
    aUnpackGbuffer(s);
    return s;
}

ADirect aDeferredDirect(ASurface s)
{
    ADirect d = aCreateDirect();
    float fadeDist = UnityComputeShadowFadeDistance(s.positionWorld, s.viewDepth);
    float3 lightVector = 0.0f;
    half3 lightAxis = 0.0h;
    half range = 1.0h;

    d.color = _LightColor.rgb;

    // directional light
    #if defined(DIRECTIONAL) || defined(DIRECTIONAL_COOKIE)
        // directional shadow
        #if defined(_PCF_ON) && !defined(NGSS_HSSSS_LOCAL_SHADOWS)
            d.shadow = SampleShadow(s.positionWorld, s.viewDepth, fadeDist, s.screenUv, d.NdotL);
        #else
            d.shadow = UnityDeferredComputeShadow(s.positionWorld, fadeDist, s.screenUv);
        #endif
        lightVector = -_LightDir.xyz;

        #if !defined(ALLOY_SUPPORT_REDLIGHTS) && defined(DIRECTIONAL_COOKIE)
            half4 cookie = tex2Dbias(_LightTexture0, float4(mul(unity_WorldToLight, half4(s.positionWorld, 1)).xy, 0, -8));

            d.color *= A_LIGHT_COOKIE(cookie);
        #endif

    // spot & point lights
    #elif defined(SPOT)|| defined(POINT) || defined(POINT_COOKIE)
        lightVector = _LightPos.xyz - s.positionWorld;
        lightAxis = normalize(unity_WorldToLight[1].xyz);
        range = rsqrt(_LightPos.w); // _LightPos.w = 1/r*r

        // spot light
        #if defined (SPOT)
            d.shadow = UnityDeferredComputeShadow(s.positionWorld, fadeDist, s.screenUv);

            // light cookie
            float4 uvCookie = mul(unity_WorldToLight, float4(s.positionWorld, 1.0f));
            half4 cookie = tex2Dbias(_LightTexture0, float4(uvCookie.xy / uvCookie.w, 0, -8));

            cookie.a *= (uvCookie.w < 0.0f);
            // Unity's deferred spotlight cookie stores attenuation in alpha.
            // Multiplying its RGB channels can incorrectly dim or erase the light.
            d.color *= cookie.a;

            // light attenuation
            #if A_USE_UNITY_ATTENUATION
                float att = dot(lightVector, lightVector) * _LightPos.w;
                d.color *= tex2D(_LightTextureB0, att.rr).UNITY_ATTEN_CHANNEL;
            #endif
        #endif

        // point light
        #if defined (POINT) || defined (POINT_COOKIE)
            d.shadow = UnityDeferredComputeShadow(s.positionWorld, fadeDist, s.screenUv);

            // light cookie
            #if defined (POINT_COOKIE)
                half4 cookie = texCUBEbias(_LightTexture0, float4(mul(unity_WorldToLight, half4(s.positionWorld, 1)).xyz, -8));
                d.color *= A_LIGHT_COOKIE(cookie);
            #endif

            // light attenuation
            #if A_USE_UNITY_ATTENUATION
                float att = dot(lightVector, lightVector) * _LightPos.w;
                d.color *= tex2D(_LightTextureB0, att.rr).UNITY_ATTEN_CHANNEL;
            #endif
        #endif
    #endif

    #if !(defined(ALLOY_SUPPORT_REDLIGHTS) && defined(DIRECTIONAL_COOKIE))
        aAreaLight(d, s, _LightColor, lightVector, lightAxis, range);
    #else
        d.direction = lightVector;
        d.color *= redLightFunctionLegacy(_LightTexture0, s.positionWorld, s.normalWorld, s.viewDirWorld, d.direction);
        aDirectionalLight(d, s, d.direction);
    #endif

    return d;
}

#endif
