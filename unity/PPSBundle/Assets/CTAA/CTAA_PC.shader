//LIVENDA CTAA CINEMATIC TEMPORAL ANTI ALIASING

// CTAA NXT V3 Cinematic Temporal Anti-Aliasing Copyright 2017-2021 Livenda Labs Pty Ltd 


Shader "Hidden/CTAA_PC"
{
    Properties
    {
        _MainTex ("Base (RGB)", 2D) = "white" {}

    }

    SubShader
    {
        ZTest Always Cull Off ZWrite Off Fog
        {
            Mode Off
        }
        Pass
        {

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma fragmentoption ARB_precision_hint_fastest
            #pragma glsl
            #pragma exclude_renderers d3d11_9x
            #include "UnityCG.cginc"

            // The two CTAA passes came from Graphics, where PPv2 defined sampler2D_half (a lower
            // precision sampler for the motion vectors). This project's stack is PPv2 3.0.3, which
            // has no such macro, and these shaders include only UnityCG.cginc - so it is spelled out
            // here. A plain sampler2D reads the same texture; only the precision hint is lost.
            #ifndef sampler2D_half
            #define sampler2D_half sampler2D
            #endif

            float _MotionIsZero;

            float4 _MainTex_TexelSize;

            uniform sampler2D _MainTex;
            uniform sampler2D _Accum;
            uniform sampler2D _Motion0;
            float             _CamMotion;

            uniform sampler2D _CameraDepthTexture;
            uniform float     _motionDelta;
            uniform float     _motionDeltaDynamic;
            uniform float     _AdaptiveResolve;

            float4         _ControlParams;
            sampler2D_half _CameraMotionVectorsTexture;

            float  _AntiShimmer;
            float4 _delValues;


            float CalculateWeightedColorSum(float3 inputColor)
            {
                return (inputColor.g * 2.0) + (inputColor.r + inputColor.b);
            }

            // Everything this pass does to a colour is one number times all three channels, so it
            // cannot change a hue - as long as what it reads is finite and not negative. A NaN, an
            // infinity or a negative channel breaks that: the HDR weights below divide by sums of the
            // channels, the result is cut off at zero one channel at a time, and a pixel can come out
            // with one channel left standing. Red speckles on dark pixels were reported with the
            // same scene on an RTX 3090 and not on an RX 6800 XT, and what min, max and saturate make
            // of a NaN is the part of this that is left to the driver. So everything is cleaned on the
            // way in - the frame, the history and the motion vectors - and once more on the way out.
            #define CTAA_MAX 65472.0

            inline float Bounded(float x, float lowest, float highest)
            {
                // A NaN fails all three comparisons. Spelled out rather than left to clamp(): what
                // min and max make of a NaN is exactly where the drivers differ.
                return (x < 0.0 || x > 0.0 || x == 0.0) ? clamp(x, lowest, highest) : 0.0;
            }

            inline float4 Finite(float4 c)
            {
                return float4(Bounded(c.r, 0.0, CTAA_MAX), Bounded(c.g, 0.0, CTAA_MAX), Bounded(c.b, 0.0, CTAA_MAX), Bounded(c.a, 0.0, CTAA_MAX));
            }

            float DSJFDHSfdgfdgfgFDFD(float UEWRR46DRF5GGgfgFDFD, float UTTEWRR46DF5GGgfgFDFD)
            {
                return 4.0 * rcp(UEWRR46DRF5GGgfgFDFD * (-UTTEWRR46DF5GGgfgFDFD) + 1.0);
            }

            float DSJFDTETT35GGgfgFDFD(float UEWditFDYUEVTTEEDFBM, float UTTEWRR46DF5GGgfgFDFD)
            {
                return UEWditFDYUEVTTEEDFBM * DSJFDHSfdgfdgfgFDFD(UEWditFDYUEVTTEEDFBM, UTTEWRR46DF5GGgfgFDFD);
            }

            float Luminance(float3 color)
            {
                return dot(color, float3(0.2126, 0.7152, 0.0722));
            }

            inline float DSJFWWRR46DF5GGgfgFDFD(float3 UEWRR46DRF5GGgfgFDFD, float UTTEWRR46DF5GGgfgFDFD)
            {
                return rcp(CalculateWeightedColorSum(UEWRR46DRF5GGgfgFDFD) * UTTEWRR46DF5GGgfgFDFD + 4.0);
            }

            float UEWRfdgfgrRF5GGgfgFDFD(float3 UEWRR46DRF5GGgfgFDFD, float UTTEWRR46DF5GGgfgFDFD)
            {
                return rcp(UEWRR46DRF5GGgfgFDFD.g * UTTEWRR46DF5GGgfgFDFD + 1.0);
            }

            float UEWRfdgfgrRF5yyeGGgfgFDFD(float UEWRR46DRF5GGgfgFDFD, float UTTEWRR46DF5GGgfgFDFD)
            {
                return rcp(UEWRR46DRF5GGgfgFDFD * UTTEWRR46DF5GGgfgFDFD + 1.0);
            }

            float UEWRfdgfgrRF54GgfgFDFD(float UEWRR46DRF5GGgfgFDFD, float UTTEWRR46DF5GGgfgFDFD)
            {
                return rcp(UEWRR46DRF5GGgfgFDFD * UTTEWRR46DF5GGgfgFDFD + 4.0);
            }

            inline float UEWRfdgGgfgFDFDfdgdz(float3 UEWRR46DRF5GGgfgFDFD, float UTTEWRR46DF5GGgfgFDFD)
            {
                return 4.0 * rcp(CalculateWeightedColorSum(UEWRR46DRF5GGgfgFDFD) * (-UTTEWRR46DF5GGgfgFDFD) + 1.0);
            }

            float UEWRfdgGgfgFDFEERT(float3 UEWRR46DRF5GGgfgFDFD, float UTTEWRR46DF5GGgfgFDFD)
            {
                return rcp(UEWRR46DRF5GGgfgFDFD.g * (-UTTEWRR46DF5GGgfgFDFD) + 1.0);
            }

            float UEWRfdgGgfgFDVVGED(float UEWRR46DRF5GGgfgFDFD, float UTTEWRR46DF5GGgfgFDFD)
            {
                return rcp(UEWRR46DRF5GGgfgFDFD * (-UTTEWRR46DF5GGgfgFDFD) + 1.0);
            }

            float UEWRfdgGgfgFDVVGEDfdgDFB(float UEWditFDYUEVTTEEDFBM, float UTTEWRR46DF5GGgfgFDFD)
            {
                return UEWditFDYUEVTTEEDFBM * UEWRfdgGgfgFDVVGED(UEWditFDYUEVTTEEDFBM, UTTEWRR46DF5GGgfgFDFD);
            }


            float UEWRfdgGgfgFDYUEVVGEDFB(float3 UEWRR46DRF5GGgfgFDFD, float UTTEWRR46DF5GGgfgFDFD)
            {
                float L = CalculateWeightedColorSum(UEWRR46DRF5GGgfgFDFD);
                return L * UEWRfdgfgrRF54GgfgFDFD(L, UTTEWRR46DF5GGgfgFDFD);
            }

            float UEWRfdittgGgfgFDYUEVVGEDFB(float3 UEWRR46DRF5GGgfgFDFD, float UTTEWRR46DF5GGgfgFDFD)
            {
                return UEWRR46DRF5GGgfgFDFD.g * UEWRfdgfgrRF5yyeGGgfgFDFD(UEWRR46DRF5GGgfgFDFD.g, UTTEWRR46DF5GGgfgFDFD);
            }


            float UEWRfditFDYUEVTTEVDeEDFB(float UEWditFDYUEVTTEEDFBM)
            {
                return UEWditFDYUEVTTEEDFBM * rcp(1.0 + UEWditFDYUEVTTEEDFBM);
            }

            float UEWditFzxTTEEDFBM(float UEWditFDYUEVTTEEDFBM)
            {
                return UEWditFDYUEVTTEEDFBM * rcp(1.0 - UEWditFDYUEVTTEEDFBM);
            }

            float PerceptualLuma(float3 UEWRR46DRF5GGgfgFDFD, float UTTEWRR46DF5GGgfgFDFD)
            {
                return sqrt(UEWRfditFDYUEVTTEVDeEDFB(Luminance(UEWRR46DRF5GGgfgFDFD) * UTTEWRR46DF5GGgfgFDFD));
            }

            float LinearLuma(float UEWditFDYUEVTTEEDFBM)
            {
                return UEWditFzxTTEEDFBM(UEWditFDYUEVTTEEDFBM * UEWditFDYUEVTTEEDFBM);
            }


            inline float CalculateIntersectionFactor(float3 direction, float3 origin, float3 extent)
            {
                // Early exit if the direction vector is too small
                if (min(min(abs(direction.x), abs(direction.y)), abs(direction.z)) < (1.0 / 65536.0)) return 1.0;

                // Reciprocal of the direction vector
                float3 invDirection = rcp(direction);

                // Calculate intersection distances for negative and positive directions
                float3 tNeg = (extent - origin) * invDirection;
                float3 tPos = ((-extent) - origin) * invDirection;

                // Return the maximum of the minimum intersection distances
                return max(max(min(tNeg.x, tPos.x), min(tNeg.y, tPos.y)), min(tNeg.z, tPos.z));
            }

            inline float CalculateBoundingBoxIntersection(float3 origin, float3 cornerA, float3 cornerB, float3 cornerC, float scaleFactor)
            {
                // Calculate the min and max bounds of the bounding box
                float3 minBounds = min(cornerA, min(cornerB, cornerC));
                float3 maxBounds = max(cornerA, max(cornerB, cornerC));

                // Calculate the average of the min and max bounds
                float3 avgBounds = maxBounds + minBounds;

                // Calculate the direction vector and adjusted origin
                float3 direction      = cornerA - origin;
                float3 adjustedOrigin = origin - avgBounds * 0.5;

                // Scale the max bounds by the input scale factor
                float3 scaledBounds = maxBounds - avgBounds * scaleFactor;

                // Calculate the intersection factor and clamp the result
                return saturate(CalculateIntersectionFactor(direction, adjustedOrigin, scaledBounds));
            }

            float UEWditfhgfgeggfFoiytyt(float3 UEWRR46DRF5GGgfgFDFD, float UTTEWRR46DF5GGgfgFDFD)
            {
                return rcp(max(Luminance(UEWRR46DRF5GGgfgFDFD) * UTTEWRR46DF5GGgfgFDFD, 1.0));
            }

            float4 UEWditfhgfgeggfFoiytytgfhF(float4 UEWditfhgfgeggyyfFoiytytgfhF, float4 UEWditfhgfgetrggyyfFoiytytgfhF, float UEWdifgetrggyyfFoiytfytgfhF, float UTTEWRR46DF5GGgfgFDFD)
            {
                float BlendA   = (1.0 - UEWdifgetrggyyfFoiytfytgfhF) * UEWditfhgfgeggfFoiytyt(UEWditfhgfgeggyyfFoiytytgfhF.rgb, UTTEWRR46DF5GGgfgFDFD);
                float BlendB   = UEWdifgetrggyyfFoiytfytgfhF * UEWditfhgfgeggfFoiytyt(UEWditfhgfgetrggyyfFoiytytgfhF.rgb, UTTEWRR46DF5GGgfgFDFD);
                float RcpBlend = rcp(BlendA + BlendB);
                BlendA *= RcpBlend;
                BlendB *= RcpBlend;
                return UEWditfhgfgeggyyfFoiytytgfhF * BlendA + UEWditfhgfgetrggyyfFoiytytgfhF * BlendB;
            }


            struct v2f
            {
                float4 pos : POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata_img v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv  = v.texcoord.xy;

                return o;
            }

            float4 frag(v2f i) : COLOR
            {
                // ------------------------------------------------

                float2 motion;
                float2 UEWdifgetyffgghiiFoiytfytgfhF;

                float hdrResponse = 1;

                float2 texelSize = _MainTex_TexelSize.xy;


                //###################################################


                //  Section No Longer required!


                //###################################################

                //Use Motion Vectors Unity
                float2 motionSample = tex2D(_CameraMotionVectorsTexture, i.uv).rg;

                motion = float2(Bounded(motionSample.x, -4.0, 4.0), Bounded(motionSample.y, -4.0, 4.0));
                if (_MotionIsZero)
                {
                    motion = 0;
                }

                //###################################################

                float one = 1;
                float motionWeight = saturate(abs(motion.x) * one + abs(motion.y) * one);

                half2 uv = i.uv;

                half4 t0 = Finite(tex2D(_MainTex, uv.xy - texelSize));
                half4 t1 = Finite(tex2D(_MainTex, uv.xy + float2(0, -texelSize.y)));
                half4 t2 = Finite(tex2D(_MainTex, uv.xy + float2(texelSize.x, -texelSize.y)));
                half4 t3 = Finite(tex2D(_MainTex, uv.xy + float2(-texelSize.x, 0)));
                half4 t4 = Finite(tex2D(_MainTex, uv.xy));
                half4 t5 = Finite(tex2D(_MainTex, uv.xy + float2(texelSize.x, 0)));
                half4 t6 = Finite(tex2D(_MainTex, uv.xy + float2(-texelSize.x, texelSize.y)));
                half4 t7 = Finite(tex2D(_MainTex, uv.xy + float2(0, texelSize.y)));
                half4 t8 = Finite(tex2D(_MainTex, uv.xy + texelSize));

                hdrResponse = _ControlParams.z;

                t0.rgb *= DSJFWWRR46DF5GGgfgFDFD(t0.rgb, hdrResponse);
                t1.rgb *= DSJFWWRR46DF5GGgfgFDFD(t1.rgb, hdrResponse);
                t2.rgb *= DSJFWWRR46DF5GGgfgFDFD(t2.rgb, hdrResponse);
                t3.rgb *= DSJFWWRR46DF5GGgfgFDFD(t3.rgb, hdrResponse);
                t4.rgb *= DSJFWWRR46DF5GGgfgFDFD(t4.rgb, hdrResponse);
                t5.rgb *= DSJFWWRR46DF5GGgfgFDFD(t5.rgb, hdrResponse);
                t6.rgb *= DSJFWWRR46DF5GGgfgFDFD(t6.rgb, hdrResponse);
                t7.rgb *= DSJFWWRR46DF5GGgfgFDFD(t7.rgb, hdrResponse);
                t8.rgb *= DSJFWWRR46DF5GGgfgFDFD(t8.rgb, hdrResponse);

                /*
                half4 UEWditFzRERTffhgfgedWLOJ= 
                    hDGFhmmFO34sdgfhPGH5fzGD * 0.0625 + 
                    hDGFhm34sdgfytyuhPGH5fzGD * 0.125 +
                    IKDSJHFGKJHEUIygEHJGFHG * 0.0625 +
                    IKIFDHJrGKJHEUIygEHJGFHG * 0.125 +
                    IKIDFOIKfdJHEUIygEHJGFHG * 0.25 +
                    IKIDFOIKfdJHEUgfht6dIygFHG * 0.125 +
                    IKOIKfdJHEUgfht6dIfgygFHG * 0.0625 +
                    IKOIKfdJHEUIfgygFHGghzF * 0.125 +
                    IKOIKfdJHEUIFHGghzFGFD * 0.0625;
        */

                half4 colorSum =
                        t0 +
                        t1 +
                        t2 +
                        t3 +
                        t4 +
                        t5 +
                        t6 +
                        t7 +
                        t8;

                colorSum /= 9;


                float4 IKKfdJHEUIFfghdfr7HGghzFGFD = colorSum;
                half4  IKKfdJHdfr7HGghzFGFDfgsfhD  = min(min(t0, t2), min(t6, t8));
                half4  IKKfdJHdfr7HGghFDfgsfhDGRE  = max(max(t0, t2), max(t6, t8));
                half4  UEWditFzRERTffhgfgefgdWLOJ  = min(min(min(t1, t3), min(t4, t5)), t7);
                half4  UEWditfhgfgedWLOJfgfg       = max(max(max(t1, t3), max(t4, t5)), t7);
                IKKfdJHdfr7HGghzFGFDfgsfhD         = min(IKKfdJHdfr7HGghzFGFDfgsfhD, UEWditFzRERTffhgfgefgdWLOJ);
                IKKfdJHdfr7HGghFDfgsfhDGRE         = max(IKKfdJHdfr7HGghFDfgsfhDGRE, UEWditfhgfgedWLOJfgfg);
                UEWditFzRERTffhgfgefgdWLOJ         = UEWditFzRERTffhgfgefgdWLOJ * 0.5 + IKKfdJHdfr7HGghzFGFDfgsfhD * 0.5;
                UEWditfhgfgedWLOJfgfg              = UEWditfhgfgedWLOJfgfg * 0.5 + IKKfdJHdfr7HGghFDfgsfhDGRE * 0.5;
                
                float4 finalColor = Finite(tex2D(_Accum, i.uv - motion));
                
                finalColor.rgb *= DSJFWWRR46DF5GGgfgFDFD(finalColor.rgb, hdrResponse);
                float  OJDDfdJHdfr7HGgSDFGsfGRE   = CalculateWeightedColorSum(UEWditFzRERTffhgfgefgdWLOJ.rgb);
                float  OJDDfdJHdfgSDFGsfGRFGE     = CalculateWeightedColorSum(UEWditfhgfgedWLOJfgfg.rgb);
                float  OJDDfdJHdfgSDFGRFGEhgj     = CalculateWeightedColorSum(finalColor.rgb);
                float  OJDDfdJHdfgSDFGRlkghFGEhgj = OJDDfdJHdfgSDFGsfGRFGE - OJDDfdJHdfr7HGgSDFGsfGRE;
                float2 UEWditfhgfgeggfF           = lerp(float2(_delValues.x, _delValues.y), float2(_delValues.z, _delValues.w), saturate(length(motion) * 1000000));

                if (_AntiShimmer < 0.5)
                {
                    UEWditfhgfgeggfF = float2(0.5, 1.0);
                }

                _ControlParams.y = _ControlParams.y * UEWditfhgfgeggfF.y;

                float OJDDfdJHdfRlkghFGEhggferj  = CalculateBoundingBoxIntersection(finalColor.rgb, IKKfdJHEUIFfghdfr7HGghzFGFD.rgb, UEWditFzRERTffhgfgefgdWLOJ.rgb, UEWditfhgfgedWLOJfgfg.rgb, UEWditfhgfgeggfF.x);
                OJDDfdJHdfRlkghFGEhggferj        = saturate(OJDDfdJHdfRlkghFGEhggferj);
                finalColor.rgb    = lerp(finalColor.rgb, IKKfdJHEUIFfghdfr7HGghzFGFD.rgb, OJDDfdJHdfRlkghFGEhggferj);
                float OJDDfdJghFGEhggferjhgF     = saturate(motionWeight) * 0.5;
                float OJDDfdJHGVDferjhgFJHGfd    = _ControlParams.w;
                OJDDfdJghFGEhggferjhgF           = saturate(OJDDfdJghFGEhggferjhgF + rcp(1.0 + OJDDfdJHdfgSDFGRlkghFGEhgj * OJDDfdJHGVDferjhgFJHGfd));
                colorSum.rgb     = lerp(colorSum.rgb, t4.rgb, OJDDfdJghFGEhggferjhgF);
                _ControlParams.y                 = _ControlParams.y * saturate(1 - length(motion * motion) * 90 + 1);
                float OJDDfdJHPPwDferjhgFJHGfd   = (1.0 / max(_ControlParams.y, 0.0001)) + motionWeight * (1.0 / max(_ControlParams.y, 0.0001));
                float OJDDfdJHPPrjhgFJHGfdgzxf   = OJDDfdJHdfgSDFGRFGEhgj * OJDDfdJHPPwDferjhgFJHGfd * (1.0 + motionWeight * OJDDfdJHPPwDferjhgFJHGfd * 4.0);
                float OJDDfdJHPPrjhgFJHGfdgRezxf = saturate(OJDDfdJHPPrjhgFJHGfdgzxf * rcp(max(OJDDfdJHdfgSDFGRFGEhgj + OJDDfdJHdfgSDFGRlkghFGEhgj, 0.0000001)));
                float OJDDfdJHjhgFJHGfdhggRezxf  = lerp(OJDDfdJHPPrjhgFJHGfdgRezxf, (sqrt(OJDDfdJHPPrjhgFJHGfdgRezxf)), saturate(length(motion) * _AdaptiveResolve));
                finalColor        = lerp(finalColor, colorSum, OJDDfdJHjhgFJHGfdhggRezxf);
                // The inverse of the weight the taps were given. Never below what the brightest colour
                // let in above leaves it at, so a rounding in the sum cannot turn it over.
                finalColor.rgb *= 4.0 * rcp(max(1.0 - CalculateWeightedColorSum(finalColor.rgb) * hdrResponse, 0.000001));
                return Finite(finalColor);
            }
            ENDCG
        }
    }

    Fallback off

}