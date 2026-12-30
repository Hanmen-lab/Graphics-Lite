#ifndef A_FRAMEWORK_LIGHTING_CGINC
#define A_FRAMEWORK_LIGHTING_CGINC

// NOTE: Config comes first to override Unity settings!
#include "Assets/HSSSS/Config.cginc"
#include "Assets/HSSSS/Framework/Brdf.cginc"
#include "Assets/HSSSS/Framework/Indirect.cginc"
#include "Assets/HSSSS/Framework/Surface.cginc"
#include "Assets/HSSSS/Framework/Utility.cginc"
#include "Assets/HSSSS/Framework/Direct.cginc"

#include "HLSLSupport.cginc"
#include "UnityCG.cginc"
#include "UnityLightingCommon.cginc"
#include "UnityStandardBRDF.cginc"

#if !defined(A_REFLECTION_PROBES_OFF) && defined(UNITY_PASS_DEFERRED) && UNITY_ENABLE_REFLECTION_BUFFERS
    #define A_REFLECTION_PROBES_OFF
#endif

#define A_SKIN_BUMP_BLUR_BIAS (3.0)

inline void aStandardDirect(ADirect d, ASurface s, out half3 diffuse, out half3 specular)
{
    half3 diffuseLight = d.color * d.shadow.r;
    // Direct specular is computed at FULL intensity here (no AO multiply) so bright highlights
    // match the stock "None" deferred path. Ambient occlusion is instead applied at the end of
    // this function in a highlight-preserving way (see the tail below): only the dim/contact
    // part of the specular gets darkened, so glossy surfaces (leaves) keep their AO without the
    // bright highlights (bread) being dulled.
    half3 specularLight = diffuseLight * d.specularIntensity * d.NdotL;

    // Rainy screen-space wetness: the G-buffer normal is perturbed by ripples, which is what
    // specular wants, but that same normal gives diffuse lighting an unwanted bumpy look.
    // Diffuse therefore uses the dry normal; everything specular keeps d.NdotL / s.NdotV.
    half dryNdotL = saturate(dot(d.direction, s.dryNormalWorld));
    half dryNdotV = saturate(dot(s.viewDirWorld, s.dryNormalWorld));

    half3 sheen = DCharlie(s.beckmannRoughness, d.NdotH) * VNeubelt(s.NdotV, d.NdotL) * s.f0;

    specular = FSchlick(s.f0, d.LdotH);
    diffuse = dryNdotL;

    sheen *= specularLight;
    specular *= specularLight;
    diffuse *= diffuseLight;

    half3 sssColor = saturate(s.albedo * s.albedo + 0.1h);
    sssColor = 0.1h * sssColor / aLuminance(sssColor);

    // skin
    if (s.scatteringMask == SHADING_MODEL_SKIN)
    {
        diffuse *= aDiffuseBrdf(s.roughness, d.LdotH, dryNdotL, dryNdotV);
        specular *= DGGX(s.beckmannRoughness, d.NdotH);
        specular *= VSmith(s.beckmannRoughness, s.NdotV, d.NdotL);
        specular += sheen;
    }

    // sheen
    else if (s.scatteringMask == SHADING_MODEL_SHEEN)
    {
        diffuse *= aSubSurfaceBrdf(s.roughness, d.LdotH, dryNdotL, dryNdotV);
        specular = sheen;
    }

    // anisotropic
    else if (s.scatteringMask == SHADING_MODEL_ANISOTROPIC)
    {
        half3 halfvector = normalize(d.direction + s.viewDirWorld);

        half frac = s.normalWorld.y * s.normalWorld.y;

        half3 bitangent = normalize(lerp(half3(0.0h, 1.0h, 0.0h), half3(1.0h, 0.0h, 0.0h), frac * frac));
        bitangent = normalize(bitangent - s.normalWorld * dot(s.normalWorld, bitangent));

        half3 tangent = normalize(cross(s.normalWorld, bitangent));

        half TdotH = dot(tangent, halfvector);
        half BdotH = dot(bitangent, halfvector);

        half TdotV = dot(tangent, s.viewDirWorld);
        half BdotV = dot(bitangent, s.viewDirWorld);

        half TdotL = dot(tangent, d.direction);
        half BdotL = dot(bitangent, d.direction);

        half anisotropy = clamp(mad(s.transmission, 2.0h, -1.0h), -1.0h, 1.0h);

        half at = s.beckmannRoughness * clamp(1.0h + anisotropy, 0.001f, 1.999f);
        half ab = s.beckmannRoughness * clamp(1.0h - anisotropy, 0.001f, 1.999f);

        diffuse *= aSubSurfaceBrdf(s.roughness, d.LdotH, dryNdotL, dryNdotV);
        specular *= DGGXAniso(at, ab, TdotH, BdotH, d.NdotH);
        specular *= VSmithAniso(at, ab, TdotV, BdotV, TdotL, BdotL, s.NdotV, d.NdotL);
    }

    // standard
    else
    {
        diffuse *= aDiffuseBrdf(s.roughness, d.LdotH, dryNdotL, dryNdotV);
        specular *= DGGX(s.beckmannRoughness, d.NdotH);
        specular *= VSmith(s.beckmannRoughness, s.NdotV, d.NdotL);
    }

    // Scoped specular occlusion: keeps the contact-AO darkening on glossy DIELECTRIC surfaces
    // (leaves) without shifting specular-workflow cloth or dulling bright highlights.
    //   soDielectric: ~1 for low f0 (dielectrics: leaves/skin/props), ~0 for high f0
    //                 (specular-workflow cloth) -> that cloth matches None.
    //   soDim:        ~1 for dim/contact specular, ~0 for bright highlights -> highlights match None.
    // itsnt in here - change to (aLuminance(specular) * 3.0h);
    half soDielectric = saturate((0.1h - aLuminance(s.f0)) * 16.0h);
    half soDim = 1.0h - saturate(aLuminance(specular) * 3.0h);
    half soWeight = soDielectric * soDim;
    specular = lerp(specular, specular * s.specularOcclusion, soWeight);
}

half3 aStandardIndirect(AIndirect i, ASurface s)
{
    half3 ambient = i.diffuse * s.ambientOcclusion;

    #ifdef A_REFLECTION_PROBES_OFF
    // Diffuse and fake interreflection only.
    return ambient * (s.albedo + s.f0 * (1.0h - s.specularOcclusion));
    #else
    // Full equation.
    return ambient * s.albedo
        + lerp(ambient * s.f0, i.specular * aEnvironmentBrdf(s.f0, s.roughness, s.NdotV), s.specularOcclusion);
    #endif
}

// pre-integrated brdf in nvidia faceworks
inline half3 aStandardSkin
(
    ADirect d, ASurface s, sampler2D skinLut,
    #if defined(_FACEWORKS_TYPE2)
        sampler2D shadowLut, half sssBias, half sssScale, half shadowBias, half shadowScale
    #else
        half sssBias, half sssScale
    #endif
)
{
    float deltaNormal = length(fwidth(s.ambientNormalWorld));
    // Guarded: at a depth discontinuity fwidth(positionWorld) collapses towards zero and the
    // division below blows up, which is the same edge a decal boundary sits on.
    float deltaPosition = max(length(fwidth(s.positionWorld)), 1e-5f);

    float curvature = deltaNormal / deltaPosition * 0.01f;
    // SATURATED - see the matching note in Framework/Lighting.cginc. curvature indexes a LUT row and
    // is only meaningful in 0..1; a decal's normal step sends it far above 1, and the FaceWorks
    // branches then look up at a negative v. The Eric Penner branch scales by light luminance so it
    // stays in range, which is why only the LUT profile behaved.
    curvature = saturate(curvature * sssScale + sssBias);

    float blurredNdotL = dot(d.direction, s.ambientNormalWorld);

    // nvidia faceworks
    #if defined(_FACEWORKS_TYPE1) || defined(_FACEWORKS_TYPE2)
        float2 sssLookupUv = float2(blurredNdotL * 0.5f + 0.5f, 1.0f - curvature);
        half3 sss = tex2D(skinLut, sssLookupUv).rgb * 0.50f - 0.25f;

        float3 blurredNormalFactor = saturate(1.0f - blurredNdotL);
        blurredNormalFactor = blurredNormalFactor * blurredNormalFactor;

        float3 normalShadeG = normalize(lerp(s.normalWorld, s.ambientNormalWorld, 0.3 + 0.7 * blurredNormalFactor));
        float3 normalShadeB = normalize(lerp(s.normalWorld, s.ambientNormalWorld, blurredNormalFactor));
        float ndlShadeG = saturate(dot(d.direction, normalShadeG));
        float ndlShadeB = saturate(dot(d.direction, normalShadeB));

        float3 rgbNdotL = float3(saturate(blurredNdotL), ndlShadeG, ndlShadeB);

        #if defined(_FACEWORKS_TYPE1)
            sss = saturate(sss + rgbNdotL) * s.scatteringMask * d.shadow.r;
        #elif defined(_FACEWORKS_TYPE2)
            float2 shadowLookupUv = float2(d.shadow.r, saturate(1.0f - (d.NdotL * shadowScale + shadowBias)));
            half3 shadow = tex2D(shadowLut, shadowLookupUv).rgb;
            sss = saturate(sss + rgbNdotL) * s.scatteringMask * shadow;
        #endif
    //eric penner
    #elif defined(_NO_SKIN_LUT)
        // See the matching note in Framework/Lighting.cginc: LUT Profile "none" binds a NULL skin
        // LUT, and sampling it produced garbage. Plain diffuse instead, matching SSS = None.
        half3 sss = saturate(d.NdotL) * d.shadow.r;
    #else
        float2 sssLookupUv = float2(blurredNdotL * 0.5f + 0.5f, curvature * aLuminance(d.color));
        half3 sss = tex2D(skinLut, sssLookupUv).rgb * s.scatteringMask * d.shadow.r;
    #endif

    return d.color * sss;
}

// skin transmittance
inline half3 aStandardTransmission
(
    ADirect d, ASurface s,
    #if defined (_BAKED_THICKNESS)
        half3 transmissionColor, half weight, half distortion, half falloff, half shadowWeight
    #else
        sampler2D lut, half weight, half falloff, half bias
    #endif
)
{
    #if defined(_BAKED_THICKNESS)
        half3 transLightDir = d.direction + s.normalWorld * distortion;
        half transLight = pow(aDotClamp(s.viewDirWorld, -transLightDir), falloff);

        transLight *= weight * aLerpOneTo(d.shadow.r, shadowWeight);
        return d.color * transmissionColor * transLight;
    #elif !defined(SHADOWS_OFF)
        half thickness = 2.0f * falloff * max(bias, d.shadow.g);
        half3 attenuation = tex2D(lut, float2(thickness * thickness, 0.5f));
        attenuation = 0.25h * attenuation * weight * saturate(0.3h - dot(s.ambientNormalWorld, d.direction));
        return d.color * attenuation;
    #else
        return 0.0h;
    #endif
}

// thin layer transmittance for clothes
inline half3 aThinTransmission(ADirect d, ASurface s, half weight)
{
    half attenuation = 0.1f * weight * saturate(0.3f - dot(s.ambientNormalWorld, d.direction));
    return d.color * attenuation * d.shadow.r;
}

#endif
