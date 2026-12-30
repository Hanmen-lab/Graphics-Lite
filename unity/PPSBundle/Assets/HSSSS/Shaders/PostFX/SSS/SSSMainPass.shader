Shader "Hidden/HSSSS/SSSMainPassLighting"
{
    Properties
    {
        _MainTex ("Render Input", 2D) = "white" {}
    }

    SubShader
    {
        ZTest Always Cull Off ZWrite Off Fog { Mode Off }

        CGINCLUDE
        #pragma target 5.0
        #pragma only_renderers d3d11

        // Direct diffuse irradiance is captured before the albedo multiply.
        // The blur therefore never divides coloured scene pixels by a dark tattoo.
        ENDCG

        // pass 0 : calculate diffuse light
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag

            #include "UnityCG.cginc"
            #include "UnityDeferredLibrary.cginc"
            #include "Assets/HSSSS/Framework/Utility.cginc"

            uniform Texture2D _CameraGBufferTexture0;
            uniform Texture2D _CameraGBufferTexture3;

            uniform SamplerState sampler_CameraGBufferTexture0;
            uniform SamplerState sampler_CameraGBufferTexture3;

            // Pre-decal copy of GBuffer2, published by DeferredRenderer's "HSSSS.SkinMask" buffer at
            // AfterGBuffer. Guarded because Common.cginc declares the same sampler for the other
            // passes in this shader.
            #ifndef HSSSS_SKINMASK_BUFFER_DECLARED
            #define HSSSS_SKINMASK_BUFFER_DECLARED
            uniform sampler2D _HSSSSSkinMaskBuffer;
            #endif

            uniform bool _BlurAlbedoTexture;
            uniform RWTexture2D<int> _HSSSSIrradianceR : register(u1);
            uniform RWTexture2D<int> _HSSSSIrradianceG : register(u2);
            uniform RWTexture2D<int> _HSSSSIrradianceB : register(u3);
            uniform float4 _MainTex_TexelSize;


            half4 frag(v2f_img IN) : SV_Target
            {
                half4 gbuffer3 = _CameraGBufferTexture3.Sample(sampler_CameraGBufferTexture3, IN.uv);

                // Skin mask from the PRE-DECAL snapshot, never the live GBuffer2.
                //
                // This one line is what put a pale circle on decalled skin. The mask decides which
                // pixels enter the subsurface blur: skin writes alpha 0, everything else writes
                // above 0. Decals write their normal blend factor into that same alpha, and with
                // Normal Edge Blending that factor is (1 - dist^3) - nonzero across the ENTIRE decal
                // quad, not just the visible artwork. So a circular patch of skin was being dropped
                // out of the blur while the skin around it stayed blurred, and the boundary of that
                // patch is the ring.
                //
                // It only showed with LUT Profile "none" because _SCREENSPACE_SSS shares a
                // multi_compile set with _FACEWORKS_TYPE1/2 - picking an nvidia profile silently
                // evicts it from the variant, so screen-space SSS was not actually running there.
                half skinMask = tex2D(_HSSSSSkinMaskBuffer, IN.uv).w;

                uint2 coord = (uint2)floor(IN.uv / _MainTex_TexelSize.xy);
                half3 unlit = float3(_HSSSSIrradianceR[coord], _HSSSSIrradianceG[coord], _HSSSSIrradianceB[coord]) / 4096.0f;
                if (_BlurAlbedoTexture)
                    unlit *= _CameraGBufferTexture0.Sample(sampler_CameraGBufferTexture0, IN.uv).rgb;
                unlit = (unlit == unlit) ? unlit : half3(0.0h, 0.0h, 0.0h);
                unlit = clamp(unlit, 0.0h, 65504.0h);
                // 0.1, not 0.0: the four profile levels are 0, 1/3, 2/3 and 1, and the snapshot is
                // ARGB32 against GBuffer2's 2-bit alpha, so a threshold between 0 and 1/3 absorbs
                // any copy noise without changing which level lands on which side.
                return skinMask > 0.1h ? half4(gbuffer3.xyz, 0.0h) : half4(unlit, 1.0h);

            }
            ENDCG
        }

        // pass 1 : diffuse blur in x-axis
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag

            #include "Common.cginc"

            half4 frag(v2f_img IN) : SV_Target
            {
                return DiffuseBlur(IN, RandomAxis(IN).xy);
            }
            ENDCG
        }


        // pass 2 : diffuse blur in y-axis
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag

            #include "Common.cginc"

            half4 frag(v2f_img IN) : SV_Target
            {
                return DiffuseBlur(IN, RandomAxis(IN).yx * float2(1.0f, -1.0f));
            }
            ENDCG
        }

        // pass 3 : final collect pass
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag

            #include "UnityCG.cginc"
            #include "UnityDeferredLibrary.cginc"
            #include "Assets/HSSSS/Framework/Utility.cginc"

            uniform Texture2D _MainTex;
            uniform Texture2D _CameraGBufferTexture0;
            uniform Texture2D _CameraReflectionsTexture;

            uniform RWTexture2D<int> _HSSSSIrradianceR : register(u1);
            uniform RWTexture2D<int> _HSSSSIrradianceG : register(u2);
            uniform RWTexture2D<int> _HSSSSIrradianceB : register(u3);

            uniform SamplerState sampler_MainTex;
            uniform SamplerState sampler_CameraGBufferTexture0;
            uniform SamplerState sampler_CameraReflectionsTexture;

            uniform float4 _MainTex_TexelSize;

            uniform uint _FrameCount;
            uniform bool _BlurAlbedoTexture;

            uniform sampler2D _HSSSSBeforeBlur;

            half4 frag(v2f_img IN) : SV_Target
            {
                half3 albedo = _CameraGBufferTexture0.Sample(sampler_CameraGBufferTexture0, IN.uv);
                half4 color = _MainTex.Sample(sampler_MainTex, IN.uv);

                uint2 coord = round((IN.uv - 0.5f * _MainTex_TexelSize.xy) * _MainTex_TexelSize.zw);
                //uint2 coord = IN.uv * _ScreenParams.xy;

                if (color.w < 1.0h)
                {
                    return half4(color.xyz, 1.0h);
                }

                else
                {
                    half3 irradiance = float3(_HSSSSIrradianceR[coord], _HSSSSIrradianceG[coord], _HSSSSIrradianceB[coord]) / 4096.0f;
                    half3 beforeBlur = tex2D(_HSSSSBeforeBlur, IN.uv).rgb;
                    // Replace only direct diffuse + transmission. All other scene lighting stays sharp.
                    half3 delta = _BlurAlbedoTexture
                        ? color.xyz - irradiance * albedo
                        : (color.xyz - irradiance) * albedo;
                    return half4(max(beforeBlur + delta, 0.0h), 1.0h);
                }
            }
            ENDCG
        }

        // pass 4 : normal blur in x-axis
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag

            #include "Common.cginc"

            fixed4 frag(v2f_img IN) : SV_Target
            {
                return NormalBlur(IN, RandomAxis(IN).xy);
            }
            ENDCG
        }

        // pass 5 : normal blur in y-axis
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag

            #include "Common.cginc"

            fixed4 frag(v2f_img IN) : SV_Target
            {
                return NormalBlur(IN, RandomAxis(IN).yx * float2(1.0f, -1.0f));
            }
            ENDCG
        }
    }
}
