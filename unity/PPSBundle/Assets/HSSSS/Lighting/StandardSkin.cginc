#ifndef A_LIGHTING_STANDARD_SKIN_CGINC
#define A_LIGHTING_STANDARD_SKIN_CGINC

#define A_SURFACE_CUSTOM_LIGHTING_DATA half3 blurredNormalTangent; half3 dryNormalWorld;

#include "Assets/HSSSS/Framework/Lighting.cginc"

half4 _DeferredSkinParams;

#if !defined(_SCREENSPACE_SSS)
    uniform sampler2D _DeferredBlurredNormalBuffer;
#endif
#if defined(_FACEWORKS_TYPE1) || defined(_FACEWORKS_TYPE2)
    uniform sampler2D _DeferredSkinLut;
#endif

// Guarded because Framework/Deferred.cginc declares this too, and the deferred shading shaders
// include StandardSkin.cginc FIRST - so whichever gets there first wins and the other must not
// redeclare it.
#ifndef HSSSS_SKINMASK_BUFFER_DECLARED
#define HSSSS_SKINMASK_BUFFER_DECLARED
    uniform sampler2D _HSSSSSkinMaskBuffer;
#endif

#if defined(_FACEWORKS_TYPE2)
    uniform sampler2D _DeferredShadowLut;
    uniform half2 _DeferredShadowParams;
#endif

#if defined(_BAKED_THICKNESS)
    uniform half3 _DeferredSkinTransmissionAbsorption;
#else
    uniform sampler2D _DeferredTransmissionLut;
    uniform half _DeferredThicknessBias;
#endif

uniform sampler2D _DeferredTransmissionBuffer;
uniform half3 _DeferredSkinColorBleedAoWeights;
uniform half4 _DeferredTransmissionParams;

void aPreSurface(inout ASurface s)
{
    s.transmission = 0.0h;
    s.scatteringMask = 0.0h;
    s.blurredNormalTangent = A_FLAT_NORMAL;
}

void aPostSurface(inout ASurface s)
{
    s.ambientNormalWorld = s.normalWorld;
    s.blurredNormalTangent = s.normalTangent;
    s.dryNormalWorld = s.normalWorld;
}

void aPackGbuffer(ASurface s, out half4 gbuffer0, out half4 gbuffer1, out half4 gbuffer2, out half4 gbuffer3)
{
    gbuffer0 = half4(s.albedo, s.ambientOcclusion);
    gbuffer1 = half4(s.f0, 1.0h - s.roughness);
    gbuffer2 = half4(s.normalWorld * 0.5h + 0.5h, 1.0h - s.scatteringMask);
    gbuffer3 = half4(s.emission, 1.0h - s.transmission);
}

void aUnpackGbuffer(inout ASurface s)
{
    s.specularOcclusion = aSpecularOcclusion(s.ambientOcclusion, aFresnel(s.NdotV));
    s.transmission = saturate(1.0h - tex2D(_DeferredTransmissionBuffer, s.screenUv));
    #if defined(_SCREENSPACE_SSS)
        s.ambientNormalWorld = s.normalWorld;
    #else
        s.ambientNormalWorld = mad(tex2D(_DeferredBlurredNormalBuffer, s.screenUv).xyz, 2.0h, -1.0h);
        s.ambientNormalWorld = s.scatteringMask == SHADING_MODEL_SKIN ? s.ambientNormalWorld : s.normalWorld;

        // Decal pixels keep their SHARP normal.
        //
        // Only the body uses a deferred skin shader, so it is the only surface that reaches this
        // blur - which is exactly why the artefact appeared on body skin alone. A decal writes its
        // normal into GBuffer2 at BeforeReflections, the blur then smears it across neighbouring
        // skin texels, and what should be a crisp glossy decal comes out soft and washed out. That
        // is not what SSS = None shows, and None is the reference here.
        //
        // _HSSSSSkinMaskBuffer is the pre-decal copy of GBuffer2, so comparing its normal against
        // the live one identifies precisely the texels a decal rewrote - no extra buffer needed.
        //
        // smoothstep, NOT step. This is the whole reason the pale ring existed.
        //
        // A decal writes its normal with Blend SrcAlpha OneMinusSrcAlpha, so with Normal Edge
        // Blending the weight is (1 - dist^3) - a smooth radial gradient over the entire quad, not a
        // silhouette. step() slices that gradient at one value and produces a HARD CIRCLE: sharp
        // normal inside, blurred normal outside. That discontinuity is visible in the ambient term,
        // and it lands nowhere near the decal's actual outline.
        //
        // Only skin ever reaches here with a blurred normal, so only skin showed it; the nvidia
        // profiles hid it because their branch multiplies by s.scatteringMask (3 on skin) and
        // saturates, blowing the skin out enough to swallow the edge.
        //
        // Ramping instead follows the decal's own weight, so the handover fades out exactly where
        // the decal's influence does. The low end clears format noise: the snapshot is ARGB32 while
        // GBuffer2 is ARGB2101010, worth about 0.014 of distance even with no decal present.
        half3 preDecalNormal = mad(tex2D(_HSSSSSkinMaskBuffer, s.screenUv).xyz, 2.0h, -1.0h);
        half decalHere = smoothstep(0.02h, 0.25h, distance(s.normalWorld, preDecalNormal));
        s.ambientNormalWorld = lerp(s.ambientNormalWorld, s.normalWorld, decalHere);

        s.ambientNormalWorld = normalize(lerp(s.normalWorld, s.ambientNormalWorld, _DeferredSkinParams.w));
    #endif
}

void aDirect(ADirect d, ASurface s, out half3 diffuse, out half3 specular, out half3 irradiance)
{
    irradiance = 0.0h;
    aStandardDirect(d, s, diffuse, specular);
    half3 standardDiffuse = diffuse;

    // skin
    if (s.scatteringMask == SHADING_MODEL_SKIN)
    {
        /////////////////////////
        // pre-integrated brdf //
        /////////////////////////

        // LUT selection and screen-space blur are independent: the LUT shapes the
        // irradiance first, then the screen-space pass filters the captured lighting.
        #if defined(_FACEWORKS_TYPE2)
            half3 lutDiffuse = aStandardSkin(d, s,
                _DeferredSkinLut, _DeferredShadowLut,
                _DeferredSkinParams.y, _DeferredSkinParams.z,
                _DeferredShadowParams.x, _DeferredShadowParams.y);
            diffuse = lerp(standardDiffuse, lutDiffuse, saturate(_DeferredSkinParams.x));
        #elif defined(_FACEWORKS_TYPE1)
            half3 lutDiffuse = aStandardSkin(d, s,
                _DeferredSkinLut, _DeferredSkinParams.y, _DeferredSkinParams.z);
            diffuse = lerp(standardDiffuse, lutDiffuse, saturate(_DeferredSkinParams.x));
        #endif

        //////////////////////////////
        // subsurface transmittance //
        //////////////////////////////

        // pre-baked thickness map
        #if defined (_BAKED_THICKNESS)
            half3 absorption = exp((1.0h - sqrt(s.transmission)) * _DeferredSkinTransmissionAbsorption);

            half3 transmission = aStandardTransmission(d, s, absorption,
                _DeferredTransmissionParams.x, _DeferredTransmissionParams.z,
                _DeferredTransmissionParams.y, _DeferredTransmissionParams.w);
        // on-the-fly sampling from the shadowmap
        #else
            half3 transmission = aStandardTransmission(d, s, _DeferredTransmissionLut,
                _DeferredTransmissionParams.x, _DeferredTransmissionParams.y, _DeferredThicknessBias);
        #endif

        irradiance = aSanitize(aHdrClamp(diffuse + transmission));
        diffuse = irradiance * s.albedo;
        return;
    }

    // default
    else if (s.scatteringMask == SHADING_MODEL_STANDARD)
    {
        diffuse = diffuse * s.albedo;
        return;
    }

    // non-skin sss + thin layer transmittance
    else
    {
        half3 transmission = aThinTransmission(d, s, _DeferredTransmissionParams.x);
        diffuse = (diffuse + transmission) * s.albedo;
        return;
    }
}

void aDirect(ADirect d, ASurface s, out half3 diffuse, out half3 specular)
{
    half3 unusedIrradiance;
    aDirect(d, s, diffuse, specular, unusedIrradiance);
}

half3 aIndirect(AIndirect i, ASurface s)
{
    // Color Bleed AO.
    // scatteringMask = 1.0f because it is g-buffer pass
    if (s.scatteringMask == 1.0h)
    {
        i.diffuse *= pow(s.ambientOcclusion, half3(1.0h, 1.0h, 1.0h) - _DeferredSkinColorBleedAoWeights);
    }
    return aStandardIndirect(i, s);
}

#endif
