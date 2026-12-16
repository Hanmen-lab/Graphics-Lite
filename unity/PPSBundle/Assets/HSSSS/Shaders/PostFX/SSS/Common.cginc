#ifndef POSTFX_COMMON_CGINC
#define POSTFX_COMMON_CGINC

#include "UnityCG.cginc"

#define NUM_TAPS 11

const static float4 blurKernel[NUM_TAPS] = {
    {0.56047900f, 0.66908600f, 0.78472800f,  0.00f},
    {0.00471691f, 0.00018477f, 0.00005076f, -2.00f},
    {0.01928310f, 0.00282018f, 0.00084214f, -1.28f},
    {0.03639000f, 0.01309990f, 0.00643685f, -0.72f},
    {0.08219040f, 0.03586080f, 0.02092610f, -0.32f},
    {0.07718020f, 0.11349100f, 0.07938030f, -0.08f},
    {0.07718020f, 0.11349100f, 0.07938030f,  0.08f},
    {0.08219040f, 0.03586080f, 0.02092610f,  0.32f},
    {0.03639000f, 0.01309990f, 0.00643685f,  0.72f},
    {0.01928310f, 0.00282018f, 0.00084214f,  1.28f},
    {0.00471691f, 0.00018477f, 0.00005076f,  2.00f},
};

uniform sampler2D _MainTex;

// Snapshot of GBuffer2 taken at AfterGBuffer, before the decal system runs.
//
// The skin mask lives in GBuffer2's alpha, a channel stock Unity deferred leaves unused - but the
// decal shaders write their normal blend factor straight into it at BeforeReflections. Reading the
// live buffer at BeforeLighting therefore sees a mask the decals have already rewritten: with
// Normal Mask on, a decal's footprint reads as not-skin and a ring appears where the blur stops;
// with Normal Edge Blending it becomes a radial gradient and the intended edge blend is destroyed.
// Reading the snapshot instead keeps the mask exactly as the skin shader wrote it, so decals behave
// the way they do with SSS switched off.
#ifndef HSSSS_SKINMASK_BUFFER_DECLARED
#define HSSSS_SKINMASK_BUFFER_DECLARED
uniform sampler2D _HSSSSSkinMaskBuffer;
#endif

// Skin is alpha == 0. Falls back to the live value if the snapshot is unavailable, which keeps the
// old behaviour rather than blurring the whole screen.
inline half SampleSkinMask(float2 uv, half fallback)
{
    half4 snapshot = tex2D(_HSSSSSkinMaskBuffer, uv);
    return snapshot.a > 0.0h ? snapshot.a : (snapshot.r + snapshot.g + snapshot.b > 0.0h ? 0.0h : fallback);
}
//uniform sampler2D _SkinJitter;

uniform sampler2D _CameraDepthTexture;
uniform sampler2D _CameraGBufferTexture2;
uniform sampler2D _CameraGBufferTexture0;

// Set on the material, so it reaches every pass. Passes 0 and 3 of SSSMainPass declare it
// themselves and do not include this file, so there is nothing to collide with.
// DiffuseBlur needs it to know whether pass 0 divided the lighting by albedo.
uniform bool _BlurAlbedoTexture;

uniform float4 _MainTex_TexelSize;
//uniform float4 _SkinJitter_TexelSize;

uniform float4x4 _WorldToViewMatrix;
uniform float4x4 _ViewToWorldMatrix;

uniform float4x4 _ViewToClipMatrix;
uniform float4x4 _ClipToViewMatrix;

uniform int _FrameCount;

uniform half4 _DeferredBlurredNormalsParams; // x = radius, y = depth range
// z = normal test, w = depth test

inline half4 SampleTexel(float2 uv)
{
    return tex2D(_MainTex, uv);
}

inline half4 SampleGBuffer2(float2 uv)
{
    return tex2D(_CameraGBufferTexture2, uv);
}

inline float SampleZBuffer(float2 uv)
{
    return tex2D(_CameraDepthTexture, uv);
}

inline void SampleCoordinates(float2 uv, out float4 vpos, out float depth)
{
    float4 spos = float4(uv * 2.0h - 1.0h, 1.0h, 1.0h);
    spos = mul(_ClipToViewMatrix, spos);
    spos = spos / spos.w;

    depth = SampleZBuffer(uv);
    vpos = float4(spos.xyz * Linear01Depth(depth), 1.0f);

    depth = LinearEyeDepth(depth);
}

inline half3 SampleViewNormal(float2 uv)
{
    half3 vnrm = SampleGBuffer2(uv);
    vnrm = normalize(mad(vnrm, 2.0h, -1.0h));
    return mul(_WorldToViewMatrix, vnrm);
}

inline float EdgeTest(float2 uv, float depth, half3 vnrm, float3 vpos, float3 dir, float kernelOffset)
{
    float4 vp = float4(mad(dir, kernelOffset, vpos.xyz), 1.0f);
    float4 sp = mul(unity_CameraProjection, vp);
    float2 sampleUv = sp.xy / sp.w * 0.5f + 0.5f;

    half3 vnrmSample = SampleViewNormal(sampleUv);
    float depthSample = LinearEyeDepth(SampleZBuffer(sampleUv));

    // Получаем параметры из вектора
    float normalThreshold = _DeferredBlurredNormalsParams.z;
    float depthThreshold = _DeferredBlurredNormalsParams.w;

    // Проверка нормалей
    float2 normalDiff = abs(vnrm.xy - vnrmSample.xy);
    float normalCheck = (normalDiff.x + normalDiff.y) < normalThreshold ? 1.0f : 0.0f;

    // Проверка глубины
    float depthDiff = abs(depth - depthSample);
    float depthCheck = depthDiff < depthThreshold ? 1.0f : 0.0f;

    return normalCheck * depthCheck;
}

inline float3 SampleDirection(float3 vnrm, float2 direction)
{
    float3 dir = float3(direction, 0.0f) - vnrm * dot(float3(direction, 0.0f), vnrm);
    return normalize(dir) * _DeferredBlurredNormalsParams.x * 0.001f;
}

half4 DiffuseBlur(v2f_img IN, float2 direction)
{
    half4 colorM = tex2D(_MainTex, IN.uv);

    if (colorM.w < 1.0h)
    {
        return half4(colorM.xyz, 0.0h);
    }
    else
    {
        float4 vpos;
        float depth;

        SampleCoordinates(IN.uv, vpos, depth);

        half3 vnrm = SampleViewNormal(IN.uv);
        float3 dir = SampleDirection(vnrm, direction);

        // Проверка маски центрального пикселя
        half4 gbuffer0_center = tex2D(_CameraGBufferTexture0, IN.uv);
        half maskCenter = step(0.01h, length(gbuffer0_center.rgb));

        half3 sum = colorM.xyz * blurKernel[0].xyz;
        half3 norm = blurKernel[0].xyz;

        [unroll]
        for (uint i = 1; i < NUM_TAPS; i++)
        {
            float4 vp = float4(mad(dir, blurKernel[i].w, vpos.xyz), 1.0f);
            float4 sp = mul(unity_CameraProjection, vp);
            float2 uv = sp.xy / sp.w * 0.5f + 0.5f;

            // Reject taps whose reprojected UV is behind the camera or off-screen. Sampling
            // at such a (possibly NaN) UV is GPU-dependent — some hardware returns NaN, which
            // the blur then averages and spreads as black (gets larger with blur radius).
            half vCorr = (sp.w > 0.0f && uv.x >= 0.0f && uv.x <= 1.0f && uv.y >= 0.0f && uv.y <= 1.0f) ? 1.0h : 0.0h;

            half4 colorSample = SampleTexel(uv);
            // Drop any non-finite sampled color so it can't poison the weighted average.
            half finiteCorr = all(colorSample.xyz == colorSample.xyz) ? 1.0h : 0.0h;
            colorSample.xyz = finiteCorr > 0.0h ? colorSample.xyz : half3(0.0h, 0.0h, 0.0h);
            vCorr *= finiteCorr;

            float depthSample = LinearEyeDepth(SampleZBuffer(uv));

            // Проверка маски для каждого сэмпла
            half4 gbuffer0_sample = tex2D(_CameraGBufferTexture0, uv);
            half maskSample = step(0.01h, length(gbuffer0_sample.rgb));

            // depth-aware
            half zCorr = exp(-_DeferredBlurredNormalsParams.y * abs(vp.z + depthSample));
            // mask-aware (оригинальная проверка)
            half mCorr = step(1.0h, colorSample.w);
            // gbuffer mask-aware (новая проверка для предотвращения bleeding)
            half gCorr = maskSample * maskCenter;
            // edge-aware
            half edgeCorr = EdgeTest(IN.uv, depth, vnrm, vpos.xyz, dir, blurKernel[i].w);
            // No colour-edge test: the input contains irradiance without material colour.
            half3 wTap = blurKernel[i].xyz * zCorr * mCorr * gCorr * edgeCorr;
            half3 cTap = colorSample.xyz * wTap;
            // Select (not multiply) so a NaN weight/sample contributes true zero instead of
            // poisoning the sum via NaN*0 = NaN (e.g. zCorr from a NaN depth at a bad UV).
            bool validTap = vCorr > 0.0h && all(cTap == cTap) && all(wTap == wTap);
            sum  += validTap ? cTap : half3(0.0h, 0.0h, 0.0h);
            norm += validTap ? wTap : half3(0.0h, 0.0h, 0.0h);
        }

        // Guard against NaN/Inf (half-precision overflow in a sample, or a degenerate weight
        // sum) so the SSS diffuse blur cannot bleed black artifacts across the skin.
        half3 blurred = sum / norm;
        blurred = (blurred == blurred) ? blurred : half3(0.0h, 0.0h, 0.0h);
        blurred = clamp(blurred, 0.0h, 65504.0h);
        return half4(blurred, 1.0h);
    }
}

fixed4 NormalBlur(v2f_img IN, float2 direction)
{
    fixed4 normalM = tex2D(_MainTex, IN.uv);

    // Gated on the PRE-DECAL mask, not normalM.w. See _HSSSSSkinMaskBuffer above.
    if (SampleSkinMask(IN.uv, normalM.w) > 0.0h)
    {
        return normalM;
    }

    else
    {
        normalM.xyz = normalize(mad(normalM.xyz, 2.0h, -1.0h));

        float4 vpos;
        float depth;

        SampleCoordinates(IN.uv, vpos, depth);

        half3 vnrm = SampleViewNormal(IN.uv);
        float3 dir = SampleDirection(vnrm, direction);

        half3 sum = normalM.xyz * blurKernel[0].x;
        half norm = blurKernel[0].x;

        [unroll]
        for (uint i = 1; i < NUM_TAPS; i ++)
        {
            float4 vp = float4(mad(dir, blurKernel[i].w, vpos.xyz), 1.0f);
            float4 sp = mul(unity_CameraProjection, vp);
            float2 uv = sp.xy / sp.w * 0.5f + 0.5f;

            half4 normalSample = SampleTexel(uv);
            float depthSample = LinearEyeDepth(SampleZBuffer(uv));
            normalSample.xyz = normalize(mad(normalSample.xyz, 2.0h, -1.0h));

            // depth-aware
            half zCorr = exp(-_DeferredBlurredNormalsParams.y * abs(vp.z + depthSample));
            // mask-aware, also from the pre-decal snapshot so a decal cannot pull neighbouring
            // skin texels out of the blur and leave a hard seam around itself.
            half mCorr = step(SampleSkinMask(uv, normalSample.w), 0.1h);
            // edge-aware
            half edgeCorr = EdgeTest(IN.uv, depth, vnrm, vpos.xyz, dir, blurKernel[i].w);

            sum += normalSample.xyz * blurKernel[i].x * zCorr * mCorr * edgeCorr;
            norm += blurKernel[i].x * zCorr * mCorr * edgeCorr;
        }

        sum = normalize(sum / norm);
        sum = mad(sum, 0.5h, 0.5h);

        return fixed4(sum, normalM.w);
    }
}

float EvalIGN(float2 uv, int frame)
{
    if ((frame & 2u) != 0u)
        uv = float2(-uv.y, uv.x);
    if ((frame & 1u) != 0u)
        uv.x = -uv.x;
    return frac(uv.x * 0.7548776662 + uv.y * 0.56984029 + frame * 0.41421356);
}

inline half2 RandomAxis(v2f_img IN)
{
    //return tex2D(_SkinJitter, IN.uv * _ScreenParams.xy * _SkinJitter_TexelSize.xy).xy;
    float2 noiseCoord = (IN.uv.xy * _MainTex_TexelSize.zw);
				//float blueNoise = tex2Dlod(NoiseTexture, float4(noiseCoord, 0.0, 0.0)).x;
    float x = EvalIGN(noiseCoord, _FrameCount);
    float y = 1 - (EvalIGN(noiseCoord, _FrameCount));
    return half2(x, y);
}

#endif
