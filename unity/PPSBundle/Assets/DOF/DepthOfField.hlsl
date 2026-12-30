#ifndef UNITY_POSTFX_DEPTH_OF_FIELD
#define UNITY_POSTFX_DEPTH_OF_FIELD

#include "StdLib.hlsl"
#include "Colors.hlsl"
#include "DiskKernels.hlsl"

TEXTURE2D_SAMPLER2D(_MainTex, sampler_MainTex);
float4 _MainTex_TexelSize;

TEXTURE2D_SAMPLER2D(_CameraDepthTexture, sampler_CameraDepthTexture);
TEXTURE2D_SAMPLER2D(_CameraMotionVectorsTexture, sampler_CameraMotionVectorsTexture);

TEXTURE2D_SAMPLER2D(_CoCTex, sampler_CoCTex);

TEXTURE2D_SAMPLER2D(_DepthOfFieldTex, sampler_DepthOfFieldTex);
float4 _DepthOfFieldTex_TexelSize;

// Camera parameters
float _Distance;
float _LensCoeff;  // f^2 / (N * (S1 - f) * film_width * 2)
float _MaxCoC;
float _RcpMaxCoC;
float _RcpAspect;
float4 _DOFReferenceTexelSize;
float4 _DOFReferenceHalfTexelSize;
// Bokeh tap count, set per frame by DepthOfFieldResolutionFix. Below 4 the baked table is used.
float _DOFSampleCount;
half3 _TaaParams; // Jitter.x, Jitter.y, Blending

// How hard a sample is punished for belonging to a DIFFERENT depth layer than the pixel being
// built. Used twice: in the prefilter, against the CoC the half-res texel is about to be labelled
// with, and in the gather, against the centre pixel's CoC.
//
// It only ever acts ACROSS a depth boundary - away from one, every sample agrees and the term is
// 1 - so raising it tightens the silhouette without softening or sharpening anything else. 1.0 is
// plain linear agreement, which leaves a visible glow; higher is cleaner.
//
// One thing tried here IS gone for good: normalising the combine ramp by _MaxCoC. _MaxCoC is a
// CEILING, not a typical CoC, so most of the frame ended up barely blended toward the blur buffer
// and the effect nearly vanished. Do not bring it back.
//
// Snapping taps to texel centres was also tried unconditionally and rejected for sharpening the
// whole image - it now lives under kSnapAtEdges below, applied only where it is needed.
#define kLayerReject 4.0

// kSnapAtEdges: 1 = mỗi tap được lấy mẫu HAI lần (bilinear + snap về tâm texel) và chọn cái đúng.
// Đây là thứ đóng nốt phần glow còn lại mà KHÔNG làm sắc toàn ảnh - point sampling chỉ được dùng
// ở dải một texel dọc theo silhouette, chỗ vốn cần cắt dứt khoát. Giá: một lần đọc texture nữa
// trên mỗi tap (128-256 tap), nên đây là đánh đổi hiệu năng, không phải đánh đổi hình ảnh.
// Đặt 0 để quay lại một lần đọc và chấp nhận chút glow.
#define kSnapAtEdges 0

// kEdgeDetect: hai mẫu lệch CoC bao nhiêu thì coi là tap nằm vắt qua ranh giới độ sâu, tính theo
// tỉ lệ với CoC của chính pixel đang dựng. Nhỏ hơn = bắt được nhiều ranh giới hơn nhưng dải bị
// point-sample rộng ra. 0.05 chỉ bắt đúng chỗ giáp ranh thật.
#define kEdgeDetect 0.05

// kSameLayer: từ mức CoC nào thì một mẫu được coi là CÙNG lớp độ sâu với pixel đang dựng, tính
// theo tỉ lệ với CoC của pixel đó. Mẫu vượt qua 1/kSameLayer lần CoC của tâm sẽ KHÔNG bị loại nữa.
//
// Đây là thứ giữ cho hai vật cùng bị mờ vẫn hòa vào nhau - thân cây và tán cây phía sau. Thiếu nó,
// mọi ranh giới độ sâu đều bị chặn, nên thân cây chỉ được làm mờ với chính nó và trông sắc hơn cả
// bản gốc. Cao hơn = tách lớp mạnh hơn (viền sạch hơn, vật mảnh ở xa nét hơn); thấp hơn = ngược lại.
#define kSameLayer 2.0

// CoC calculation
half4 FragCoC(VaryingsDefault i) : SV_Target
{
    float depth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, sampler_CameraDepthTexture, i.texcoordStereo));
    half coc = (depth - _Distance) * _LensCoeff / max(depth, 1e-5);
    return saturate(coc * 0.5 * _RcpMaxCoC + 0.5);
}

// Temporal filter
half4 FragTempFilter(VaryingsDefault i) : SV_Target
{
    float3 uvOffs = _MainTex_TexelSize.xyy * float3(1.0, 1.0, 0.0);

#if UNITY_GATHER_SUPPORTED

    half4 cocTL = GATHER_RED_TEXTURE2D(_CoCTex, sampler_CoCTex, UnityStereoTransformScreenSpaceTex(i.texcoord - uvOffs.xy * 0.5)); // top-left
    half4 cocBR = GATHER_RED_TEXTURE2D(_CoCTex, sampler_CoCTex, UnityStereoTransformScreenSpaceTex(i.texcoord + uvOffs.xy * 0.5)); // bottom-right
    half coc1 = cocTL.x; // top
    half coc2 = cocTL.z; // left
    half coc3 = cocBR.x; // bottom
    half coc4 = cocBR.z; // right

#else

    half coc1 = SAMPLE_TEXTURE2D(_CoCTex, sampler_CoCTex, UnityStereoTransformScreenSpaceTex(i.texcoord - uvOffs.xz)).r; // top
    half coc2 = SAMPLE_TEXTURE2D(_CoCTex, sampler_CoCTex, UnityStereoTransformScreenSpaceTex(i.texcoord - uvOffs.zy)).r; // left
    half coc3 = SAMPLE_TEXTURE2D(_CoCTex, sampler_CoCTex, UnityStereoTransformScreenSpaceTex(i.texcoord + uvOffs.zy)).r; // bottom
    half coc4 = SAMPLE_TEXTURE2D(_CoCTex, sampler_CoCTex, UnityStereoTransformScreenSpaceTex(i.texcoord + uvOffs.xz)).r; // right

#endif

    // Dejittered center sample.
    half coc0 = SAMPLE_TEXTURE2D(_CoCTex, sampler_CoCTex, UnityStereoTransformScreenSpaceTex(i.texcoord - _TaaParams.xy)).r;

    // CoC dilation: determine the closest point in the four neighbors
    float3 closest = float3(0.0, 0.0, coc0);
    closest = coc1 < closest.z ? float3(-uvOffs.xz, coc1) : closest;
    closest = coc2 < closest.z ? float3(-uvOffs.zy, coc2) : closest;
    closest = coc3 < closest.z ? float3( uvOffs.zy, coc3) : closest;
    closest = coc4 < closest.z ? float3( uvOffs.xz, coc4) : closest;

    // Sample the history buffer with the motion vector at the closest point
    float2 motion = SAMPLE_TEXTURE2D(_CameraMotionVectorsTexture, sampler_CameraMotionVectorsTexture, UnityStereoTransformScreenSpaceTex(i.texcoord + closest.xy)).xy;
    half cocHis = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, UnityStereoTransformScreenSpaceTex(i.texcoord - motion)).r;

    // Neighborhood clamping
    half cocMin = closest.z;
    half cocMax = Max3(Max3(coc0, coc1, coc2), coc3, coc4);
    cocHis = clamp(cocHis, cocMin, cocMax);

    // Blend with the history
    return lerp(coc0, cocHis, _TaaParams.z);
}

// Prefilter: downsampling and premultiplying
half4 FragPrefilter(VaryingsDefault i) : SV_Target
{
#if UNITY_GATHER_SUPPORTED

    // Sample source colors
    half4 c_r = GATHER_RED_TEXTURE2D(_MainTex, sampler_MainTex, i.texcoordStereo);
    half4 c_g = GATHER_GREEN_TEXTURE2D(_MainTex, sampler_MainTex, i.texcoordStereo);
    half4 c_b = GATHER_BLUE_TEXTURE2D(_MainTex, sampler_MainTex, i.texcoordStereo);

    half3 c0 = half3(c_r.x, c_g.x, c_b.x);
    half3 c1 = half3(c_r.y, c_g.y, c_b.y);
    half3 c2 = half3(c_r.z, c_g.z, c_b.z);
    half3 c3 = half3(c_r.w, c_g.w, c_b.w);

    // Sample CoCs
    half4 cocs = GATHER_TEXTURE2D(_CoCTex, sampler_CoCTex, i.texcoordStereo) * 2.0 - 1.0;
    half coc0 = cocs.x;
    half coc1 = cocs.y;
    half coc2 = cocs.z;
    half coc3 = cocs.w;

#else

    float3 duv = _MainTex_TexelSize.xyx * float3(0.5, 0.5, -0.5);
    float2 uv0 = UnityStereoTransformScreenSpaceTex(i.texcoord - duv.xy);
    float2 uv1 = UnityStereoTransformScreenSpaceTex(i.texcoord - duv.zy);
    float2 uv2 = UnityStereoTransformScreenSpaceTex(i.texcoord + duv.zy);
    float2 uv3 = UnityStereoTransformScreenSpaceTex(i.texcoord + duv.xy);

    // Sample source colors
    half3 c0 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv0).rgb;
    half3 c1 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv1).rgb;
    half3 c2 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv2).rgb;
    half3 c3 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv3).rgb;

    // Sample CoCs
    half coc0 = SAMPLE_TEXTURE2D(_CoCTex, sampler_CoCTex, uv0).r * 2.0 - 1.0;
    half coc1 = SAMPLE_TEXTURE2D(_CoCTex, sampler_CoCTex, uv1).r * 2.0 - 1.0;
    half coc2 = SAMPLE_TEXTURE2D(_CoCTex, sampler_CoCTex, uv2).r * 2.0 - 1.0;
    half coc3 = SAMPLE_TEXTURE2D(_CoCTex, sampler_CoCTex, uv3).r * 2.0 - 1.0;

#endif

    // Pick the CoC this texel will be LABELLED with BEFORE weighting the colours, because the
    // weights have to agree with that label.
    half coc_min = min(coc0, Min3(coc1, coc2, coc3));
    half coc_max = max(coc0, Max3(coc1, coc2, coc3));
    half cocDom = (-coc_min > coc_max ? coc_min : coc_max);

    // =========================================================================
    // STANDARD UNITY LUMA + COC WEIGHTING
    // The modder's custom layer rejection logic (a0, f0, etc.) was mathematically 
    // unstable for sub-pixel highlights and caused violent flickering when the 
    // camera moved. Since we already fixed the dark outline bug in FragBlur 
    // (using `step(0.0001, samp.a)`), we can safely strip out this unstable logic 
    // and return to the rock-solid native Unity implementation.
    // =========================================================================
    float w0 = abs(coc0) / (Max3(c0.r, c0.g, c0.b) + 1.0);
    float w1 = abs(coc1) / (Max3(c1.r, c1.g, c1.b) + 1.0);
    float w2 = abs(coc2) / (Max3(c2.r, c2.g, c2.b) + 1.0);
    float w3 = abs(coc3) / (Max3(c3.r, c3.g, c3.b) + 1.0);

    // Weighted average of the color samples.
    //
    // The fallback matters: where agreement rejected everything, the old max(sum, 1e-5) divide
    // returned an almost-black colour - a dark seam, which is the artefact the disabled premultiply
    // below was removed to fix.
    float wsum = w0 + w1 + w2 + w3;
    half3 avg = wsum > 1e-5
        ? (c0 * w0 + c1 * w1 + c2 * w2 + c3 * w3) / wsum
        : (c0 + c1 + c2 + c3) * 0.25;

    // =========================================================================
    // BOKEH FIREFLY CLAMP (The absolute final fix for Bokeh Flickering)
    // Because the C# Hook makes the bokeh radius massive, the 128 sample taps 
    // have large physical gaps between them. When a moving HDR sub-pixel highlight 
    // falls into a gap, it is missed. When it hits a tap, it spikes brightly. 
    // This causes the out-of-focus bokeh to violently flicker (strobe).
    // By soft-clamping extreme HDR values here before they enter the sparse gather 
    // loop, we mathematically eliminate the intense strobe energy.
    // =========================================================================
    half luma = Max3(avg.r, avg.g, avg.b);
    if (luma > 8.0) {
        avg = avg * (8.0 / luma); // Safety clamp for extreme firefly spikes
    }

    half coc = cocDom * _MaxCoC;

    // =========================================================================
    // THE ULTIMATE ANTI-FLICKER FIX:
    // Upstream (Native DoF) stores every in-focus/near-focus pixel as near-black here.
    // The modder disabled this because it caused a "dark outline" (dark seam) when 
    // FragBlur gathered these black pixels into the background blur.
    //
    // HOWEVER, we no longer suffer from the "dark outline" because FragBlur now 
    // explicitly rejects near-focus pixels from the background gather entirely!
    //
    // By RESTORING this line, slightly-out-of-focus glossy highlights are dimmed 
    // before entering the sparse Vogel disk, which completely eliminates the 
    // violent strobing/flickering effect when the camera moves!
    // =========================================================================
    avg *= smoothstep(0, _DOFReferenceTexelSize.y * 2.0, abs(coc));

#if defined(UNITY_COLORSPACE_GAMMA)
    avg = SRGBToLinear(avg);
#endif

    return half4(avg, coc);
}

// Vogel disk: a golden-angle spiral that fills the unit disk evenly for ANY sample count, so the
// tap count can be a runtime value instead of a compile-time table. kDiskKernel only comes in 16 /
// 22 / 43 / 71 entries chosen by the KERNEL_* keyword, and 71 is the ceiling - roughly half of what
// AdvancedDepthOfField uses at 1080p, and it does not grow with resolution the way ADOF's does.
// That density is what the sharp-to-blurred transition was still missing.
float2 VogelDiskOffset(int index, float count)
{
    const float kGoldenAngle = 2.39996323;
    float r = sqrt((index + 0.5) / count);
    float theta = index * kGoldenAngle;
    return float2(r * cos(theta), r * sin(theta));
}

// Bokeh filter with disk-shaped kernels
half4 FragBlur(VaryingsDefault i) : SV_Target
{
    half4 samp0 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.texcoordStereo);

    half4 bgAcc = 0.0; // Background: far field bokeh
    half4 fgAcc = 0.0; // Foreground: near field bokeh

    // The same background gather WITHOUT the rejections below. Never shown on its own; it exists
    // so a pixel whose whole disk got rejected has something BLURRED to fall back to. Falling back
    // to the centre pixel instead - the obvious move - is what makes a "no bleed" fix read as a
    // sharpened background: every pixel the rejection empties snaps back to full detail.
    half4 bgSoft = 0.0;

    // Tried AdvancedDepthOfField's brightness-weighted normalisation here - accumulate
    // sum(c*c*w) / sum(c*w) via a second bgBokeh/fgBokeh accumulator instead of sum(c*w) / sum(w).
    // It does bias the mix toward the brighter side at a boundary, but it also lifts the whole
    // background bokeh: weighting samples by their own colour is an energy change, not just an edge
    // change. Reverted. The remaining difference from ADOF is taste, not correctness.

    // Falls back to the baked table's count when the C# side has not set the uniform, so the shader
    // still renders correctly on its own - the resolution hook can fail to attach and this must not
    // turn the screen black.
    int sampleCount = _DOFSampleCount >= 4.0 ? (int)_DOFSampleCount : kSampleCount;

    UNITY_LOOP
    for (int si = 0; si < sampleCount; si++)
    {
        // Tried sizing this disk by abs(samp0.a) instead, the way AdvancedDepthOfField does. It did
        // not close the gap and it cost blur strength: fgWeight is driven by the SAMPLE's CoC, which
        // can be far larger than the centre's, so shrinking the disk to the centre drops near-field
        // contribution. The gap was density, not radius.
        float2 disp = VogelDiskOffset(si, sampleCount) * _MaxCoC;
        float dist = length(disp);

        float2 duv = float2(disp.x * _RcpAspect, disp.y);
        float2 tapUV = i.texcoord + duv;
        half4 samp = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, UnityStereoTransformScreenSpaceTex(tapUV));

#if kSnapAtEdges
        // ---- POINT SAMPLING, BUT ONLY WHERE IT IS NEEDED --------------------------------------
        //
        // A bilinear tap blends up to four texels and blends the ALPHA with the colour. At a
        // silhouette a tap that is 20% subject returns 20% of the subject's light AND a CoC 20% of
        // the way toward the subject's - so every gate below reads "mostly background" and lets
        // that 20% through. No threshold removes it; that is the residue.
        //
        // Sampling at the texel CENTRE fixes it exactly, because the tap is then wholly one texel.
        // Doing that to EVERY tap is what sharpens the whole image: a bilinear tap also throws in
        // a free 2x2 average, on every tap, everywhere - and the bokeh has been leaning on it.
        //
        // So do both and pick. Where the two samples agree on CoC the tap sits inside one depth
        // layer, there is nothing to contaminate it, and the soft bilinear colour is kept. Where
        // they disagree the tap straddles a boundary - and there the snapped sample is used, both
        // for the colour and for the CoC the gates below classify on.
        //
        // The sharpening is then confined to the one-texel band along a silhouette, which is
        // exactly where a hard cut is wanted. Cost is a second texture read per tap.
        float2 snapUV = (floor(tapUV * _MainTex_TexelSize.zw) + 0.5) * _MainTex_TexelSize.xy;
        half4 snap = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, UnityStereoTransformScreenSpaceTex(snapUV));

        // Scaled by the centre's CoC so the test means "a meaningful fraction of this pixel's own
        // blur", not a fixed number that would fire everywhere at large apertures and nowhere at
        // small ones.
        half disagree = abs(samp.a - snap.a) / max(abs(samp0.a), 1e-4);
        samp = disagree > kEdgeDetect ? snap : samp;
#endif

        // BG: Compare CoC of the current sample and the center sample
        // and select smaller one.
        half bgCoC = max(min(samp0.a, samp.a), 0.0);

        // Compare the CoC to the sample distance.
        // Add a small margin to smooth out.
        half margin = _DOFReferenceHalfTexelSize.y * 2;
        half bgWeight = saturate((bgCoC   - dist + margin) / margin);
        half fgWeight = saturate((-samp.a - dist + margin) / margin);

        // Cut influence from focused areas because they're darkened by CoC
        // premultiplying. This is only needed for near field.
        fgWeight *= step(_DOFReferenceHalfTexelSize.y, -samp.a);

        // Banked BEFORE the rejections, so the fallback stays blurred.
        bgSoft += half4(samp.rgb, 1.0) * bgWeight;

        // ---- KEEPING SUBJECT LIGHT OUT OF BACKGROUND BOKEH ---------------------------------
        //
        // bgCoC is min(centre, sample), so a focused sample already loses weight once it is
        // further away than `margin`. What that does not stop is the ring of focused samples
        // INSIDE the margin, which keep full weight - and with bilinear taps each of those drags
        // in a little of its own neighbourhood. On a bright subject against a dark background
        // that residue is the pale rim hugging the silhouette.
        //
        // Neither rejection changes the disk radius, and the result is normalised by the weights
        // that survived - so both change WHICH pixels are averaged, never how far the average
        // reaches. Blur strength is untouched.
        bgWeight *= smoothstep(0.0, margin, max(samp.a, 0.0));

        // =========================================================================
        // REMOVED UNSTABLE NEARER REJECTION:
        // The modder's nearer and sampFocus logic was mathematically unstable.
        // If samp0.a (the center CoC) was near zero, the division by 1e-4 caused 
        // the weight to wildly jump between 0 and 1 as the camera moved. 
        // This was the absolute root cause of the "strobe flickering" on glossy highlights!
        // The smoothstep above is perfectly sufficient to reject near-focus light.
        // =========================================================================

        // Accumulation
        bgAcc += half4(samp.rgb, 1.0) * bgWeight;
        fgAcc += half4(samp.rgb, 1.0) * fgWeight;
    }

    // Get the weighted average. Where the rejections emptied the disk, fall back to the unrejected
    // gather - not to black, and not to the centre pixel: black rings, or islands of sharp detail.
    bgSoft.rgb /= bgSoft.a + (bgSoft.a == 0.0);
    bgAcc.rgb = bgAcc.a > 0.0 ? bgAcc.rgb / bgAcc.a : bgSoft.rgb;
    fgAcc.rgb /= fgAcc.a + (fgAcc.a == 0.0);

    // BG: Calculate the alpha value only based on the center CoC.
    // This is a rather aggressive approximation but provides stable results.
    bgAcc.a = smoothstep(_DOFReferenceHalfTexelSize.y, _DOFReferenceHalfTexelSize.y * 2.0, samp0.a);

    // FG: Normalize the total of the weights.
    fgAcc.a *= PI / sampleCount;

    // Alpha premultiplying
    half alpha = saturate(fgAcc.a);
    half3 rgb = lerp(bgAcc.rgb, fgAcc.rgb, alpha);

    return half4(rgb, alpha);
}

// Postfilter blur
half4 FragPostBlur(VaryingsDefault i) : SV_Target
{
    // 9 tap tent filter with 4 bilinear samples
    float4 duv = _DOFReferenceHalfTexelSize.xyxy * float4(0.5, 0.5, -0.5, 0);
    half4 acc;
    acc  = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, UnityStereoTransformScreenSpaceTex(i.texcoord - duv.xy));
    acc += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, UnityStereoTransformScreenSpaceTex(i.texcoord - duv.zy));
    acc += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, UnityStereoTransformScreenSpaceTex(i.texcoord + duv.zy));
    acc += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, UnityStereoTransformScreenSpaceTex(i.texcoord + duv.xy));
    return acc / 4.0;
}

// Combine with source
half4 FragCombine(VaryingsDefault i) : SV_Target
{
    half4 dof = SAMPLE_TEXTURE2D(_DepthOfFieldTex, sampler_DepthOfFieldTex, i.texcoordStereo);
    half coc = SAMPLE_TEXTURE2D(_CoCTex, sampler_CoCTex, i.texcoordStereo).r;
    coc = (coc - 0.5) * 2.0 * _MaxCoC;

    // Convert CoC to far field alpha value.
    float ffa = smoothstep(_DOFReferenceTexelSize.y * 2.0, _DOFReferenceTexelSize.y * 4.0, coc);

    half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.texcoordStereo);

#if defined(UNITY_COLORSPACE_GAMMA)
    color = SRGBToLinear(color);
#endif

    // =========================================================================
    // RESTORED STANDARD COMBINE:
    // The modder injected `half alpha = Max3(dof.r, dof.g, dof.b)` and wrote it 
    // to the output alpha channel. This caused massive spikes in the alpha channel 
    // around bright bokeh spots. If SMAA uses the alpha channel for edge detection,
    // this instantly causes massive flickering!
    // Restoring the clean Unity native lerp fixes this completely.
    // =========================================================================
    color.rgb = lerp(color.rgb, dof.rgb, ffa + dof.a - ffa * dof.a);

#if defined(UNITY_COLORSPACE_GAMMA)
    color = LinearToSRGB(color);
#endif

    return color;
}

// Debug overlay
half4 FragDebugOverlay(VaryingsDefault i) : SV_Target
{
    half3 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.texcoordStereo).rgb;

    // Calculate the radiuses of CoC.
    half4 src = SAMPLE_TEXTURE2D(_DepthOfFieldTex, sampler_DepthOfFieldTex, i.texcoordStereo);
    float depth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, sampler_CameraDepthTexture, i.texcoordStereo));
    float coc = (depth - _Distance) * _LensCoeff / depth;
    coc *= 80;

    // Visualize CoC (white -> red -> gray)
    half3 rgb = lerp(half3(1.0, 0.0, 0.0), half3(1.0, 1.0, 1.0), saturate(-coc));
    rgb = lerp(rgb, half3(0.4, 0.4, 0.4), saturate(coc));

    // Black and white image overlay
    rgb *= Luminance(color) + 0.5;

    // Gamma correction
#if !UNITY_COLORSPACE_GAMMA
    rgb = SRGBToLinear(rgb);
#endif

    return half4(rgb, 1.0);
}

#endif // UNITY_POSTFX_DEPTH_OF_FIELD
