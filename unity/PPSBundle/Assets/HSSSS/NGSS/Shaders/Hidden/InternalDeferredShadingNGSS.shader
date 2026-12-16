// Upgrade NOTE: replaced 'mul(UNITY_MATRIX_MVP,*)' with 'UnityObjectToClipPos(*)'

Shader "Hidden/HSSSS/Deferred Shading NGSS"
{
    Properties
    {
        _LightTexture0 ("", any) = "" {}
        _LightTextureB0 ("", 2D) = "" {}
        _ShadowMapTexture ("", any) = "" {}
        _SrcBlend ("", Float) = 1
        _DstBlend ("", Float) = 1
    }

    SubShader
    {
        // Pass 1: Lighting pass
        //  LDR case - Lighting encoded into a subtractive ARGB8 buffer
        //  HDR case - Lighting additively blended into floating point buffer
        Pass
        {
            ZWrite Off
            Blend [_SrcBlend] [_DstBlend]

            CGPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex vert_deferred
            #pragma fragment frag

            #pragma multi_compile_lightpass
            #pragma multi_compile ___ UNITY_HDR_ON

            // pre-integrated skin options
            #pragma multi_compile ___ _FACEWORKS_TYPE1 _FACEWORKS_TYPE2
            #pragma multi_compile ___ _SCREENSPACE_SSS
            // transmission options
            #pragma multi_compile ___ _BAKED_THICKNESS
            // soft shadows options
            #pragma multi_compile ___ _RAINY_WETNESS

            // Compile local deferred shadows through the NGSS sampling library.
            // This is an explicit HSSSS variant so runtime selection does not
            // depend on a global keyword being enabled at the right moment.
            #define NGSS_HSSSS_LOCAL_SHADOWS 1
            // UnityPBSLighting includes the stock library under the same include guard.
            #include "UnityCG.cginc"
            #include "Assets/HSSSS/NGSS/UnityDeferredLibrary.cginc"
            #ifndef NGSS_SUPPORT_LOCAL
                #error HSSSS NGSS local shadow sampler missing
            #endif

            #include "Assets/HSSSS/Lighting/StandardSkin.cginc"
            #include "Assets/HSSSS/Framework/Deferred.cginc"

            #ifdef _SCREENSPACE_SSS
                uniform RWTexture2D<int> _HSSSSIrradianceR : register(u1);
                uniform RWTexture2D<int> _HSSSSIrradianceG : register(u2);
                uniform RWTexture2D<int> _HSSSSIrradianceB : register(u3);
                uniform half4 _DeferredSpecularParams;
            #endif

            uniform float4 _CameraGBufferTexture3_TexelSize;
            #define _TexelSize _CameraGBufferTexture3_TexelSize

            half4 CalculateLight (unity_v2f_deferred i)
            {
                ASurface s = aDeferredSurface(i);
                ADirect d = aDeferredDirect(s);

                half3 diffuse = 0.0h;
                half3 specular = 0.0h;

                half3 irradiance;
                aDirect(d, s, diffuse, specular, irradiance);

                diffuse = aHdrClamp(diffuse);
                // Sanitize specular before it is accumulated into the screen-space SSS UAV
                // buffers below; a NaN/negative here becomes a black speckle after recombine.
                specular = aSanitize(aHdrClamp(specular));

                #ifdef _SCREENSPACE_SSS
                    if (s.scatteringMask != SHADING_MODEL_SKIN)
                    {
                        return half4(diffuse + specular, 0.0h);
                    }

                    else
                    {
                         uint2 coord = round((s.screenUv - 0.5f * _TexelSize.xy) * _TexelSize.zw);
                         if (all(coord >= uint2(0,0)) && all(coord < _TexelSize.zw))
                         {
                            InterlockedAdd(_HSSSSIrradianceR[coord], (int)round(clamp(irradiance.r, 0.0h, 100.0h) * 4096.0f));
                            InterlockedAdd(_HSSSSIrradianceG[coord], (int)round(clamp(irradiance.g, 0.0h, 100.0h) * 4096.0f));
                            InterlockedAdd(_HSSSSIrradianceB[coord], (int)round(clamp(irradiance.b, 0.0h, 100.0h) * 4096.0f));
                         }

                        return half4(diffuse + specular, 0.0h);
                    }
                #else
                    return half4(diffuse + specular, 1.0h);
                #endif
            }

            #ifdef UNITY_HDR_ON
            half4 frag (unity_v2f_deferred i) : SV_Target
            #else
            fixed4 frag (unity_v2f_deferred i) : SV_Target
            #endif
            {
                half4 c = CalculateLight(i);
                #ifdef UNITY_HDR_ON
                return c;
                #else
                return exp2(-c);
                #endif
            }

            ENDCG
        }

        // Pass 2: Final decode pass.
        // Used only with HDR off, to decode the logarithmic buffer into the main RT
        Pass
        {
            ZTest Always Cull Off ZWrite Off
            Stencil
            {
                ref [_StencilNonBackground]
                readmask [_StencilNonBackground]
                // Normally just comp would be sufficient, but there's a bug and only front face stencil state is set (case 583207)
                compback equal
                compfront equal
            }

            CGPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex vert
            #pragma fragment frag

            sampler2D _LightBuffer;
            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 texcoord : TEXCOORD0;
            };

            v2f vert (float4 vertex : POSITION, float2 texcoord : TEXCOORD0)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(vertex);
                o.texcoord = texcoord.xy;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                return -log2(tex2D(_LightBuffer, i.texcoord));
            }
            ENDCG
        }
    }

Fallback Off
}
