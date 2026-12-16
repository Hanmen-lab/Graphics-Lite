// HS2PostProcessing: Volumetric Lights 2's light shader without keywords (see KeywordFree.hlsl).
Shader "HS2PostProcessing/VolumetricLights/VolumetricLight"
{
	Properties
	{
		[HideInInspector] _MainTex("Main Texture", 2D) = "white" {}
		[HideInInspector] _NoiseTex("Noise Texture", Any) = "white" {}
		[HideInInspector] _NoiseScale("Noise Scale", Range(0.001, 0.04)) = 0.025
		[HideInInspector] _Color("Color", Color) = (1,1,1)
		[HideInInspector] _Density("Density", Float) = 1.0
		[HideInInspector] _NoiseStrength("Noise Strength", Float) = 1.0
		[HideInInspector] _NoiseScale("Noise Scale", Float) = 1.0
        [HideInInspector] _NoiseFinalMultiplier("Noise Final Multiplier", Float) = 1.0
		[HideInInspector] _RayMarchSettings("Raymarch Settings", Vector) = (2, 0.01, 1.0, 0.1)
		[HideInInspector] _WindDirection("Wind Direction", Vector) = (1, 0, 0)
		[HideInInspector] _BoundsCenter("Bounds Center", Vector) = (0,0,0)
		[HideInInspector] _BoundsExtents("Bounds Size", Vector) = (0,0,0)
		[HideInInspector] _MeshBoundsCenter("Non transformed Bounds Center", Vector) = (0,0,0)
		[HideInInspector] _MeshBoundsExtents("Non transformed Bounds Size", Vector) = (0,0,0)
		[HideInInspector] _ConeBoundsCenter("Cone Bounds Center", Vector) = (0,0,0)
		[HideInInspector] _ConeBoundsExtents("Cone Bounds Extents", Vector) = (1,1,1)
		[HideInInspector] _ConeTipData("Cone Tip Data", Vector) = (0,0,0,0.1)
		[HideInInspector] _ExtraGeoData("Extra Geometry Data", Vector) = (1.0, 0, 0)
        [HideInInspector] _Border("Border", Float) = 0.1
        [HideInInspector] _DistanceFallOff("Length Falloff", Float) = 0
        [HideInInspector] _NearClipDistance("Near Clip Distance", Float) = 0
        [HideInInspector] _FallOff("FallOff Physical", Vector) = (1.0, 2.0, 1.0)
        [HideInInspector] _ConeAxis("Cone Axis", Vector) = (0,0,0,0.5)
        [HideInInspector] _AreaExtents("Area Extents", Vector) = (0,0,0,1)
        [HideInInspector] _LightColor("Light Color", Color) = (1,1,1)
        [HideInInspector] _ToLightDir("To Light Dir", Vector) = (1,1,1,0)
        [HideInInspector] _BlendSrc("Blend Src", Int) = 1
        [HideInInspector] _BlendDest("Blend Dest", Int) = 1
		[HideInInspector] _BlendOp("Blend Op", Int) = 0
        [HideInInspector] _ShadowIntensity("Shadow Intensity", Vector) = (0,1,0,0)
        [HideInInspector] _BlueNoise("Blue Noise", 2D) = "black" {}
		[HideInInspector] _Cookie2D("Cookie (2D)", 2D) = "black" {}
		[HideInInspector] _Cookie2D_SS("Cookie (Scale and Speed)", Vector) = (1,1,0,0)
		[HideInInspector] _Cookie2D_Offset("Cookie (Offset)", Vector) = (0,0,0,0)
		[HideInInspector] _ShadowCubemap("Shadow Texture (Cubemap)", Any) = "" {}
		[HideInInspector] _RayMarchMaxSteps("Raymarch Max Steps", Int) = 16
		[HideInInspector] _DirectLightData("Direct Light Data", Vector) = (1, 8, 4)
		[HideInInspector] _VLLightType("Light Type", Float) = 0
		[HideInInspector] _VLShadowMode("Shadow Mode", Float) = 0
		[HideInInspector] _VLNoise("Noise", Float) = 0
		[HideInInspector] _VLBlueNoise("Blue Noise", Float) = 0
		[HideInInspector] _VLPhysicalAtten("Physical Attenuation", Float) = 0
		[HideInInspector] _VLDirectLight("Direct Light", Float) = 0
		[HideInInspector] _VLCustomBounds("Custom Bounds", Float) = 0
	}
		SubShader
		{
			Tags { "RenderType" = "Transparent" "Queue" = "Transparent+100" "DisableBatching" = "True" "IgnoreProjector" = "True" }
			BlendOp [_BlendOp]
			Blend [_BlendSrc] [_BlendDest]
			ZTest Always
			Cull Front
			ZWrite Off

			Pass
			{
				HLSLPROGRAM
				#pragma prefer_hlslcc gles
				#pragma exclude_renderers d3d11_9x
				#pragma target 3.5 // raised from 3.0: separate sampler objects (SamplerState) need SM3.5 in Unity 2018.4
				#pragma vertex vert
				#pragma fragment frag
                // No keywords: the light's options are the _VL* values (KeywordFree.hlsl).
                #define VL_DIRECT_LIGHT_CODE

				#include "CommonsBuiltin.hlsl"
				#include "Primitives.hlsl"
                #include "ShadowOcclusion.hlsl"
				#include "Raymarch.hlsl"
				#include "Lighting.hlsl"

				struct appdata
				{
					float4 vertex : POSITION;
					UNITY_VERTEX_INPUT_INSTANCE_ID
				};

				struct v2f
				{
					float4 pos     : SV_POSITION;
					float4 scrPos  : TEXCOORD0;
			        float3 wpos    : TEXCOORD1;
					UNITY_VERTEX_INPUT_INSTANCE_ID
					UNITY_VERTEX_OUTPUT_STEREO
				};

				int _ForcedInvisible;

				v2f vert(appdata v)
				{
					v2f o;

					UNITY_SETUP_INSTANCE_ID(v);
					UNITY_TRANSFER_INSTANCE_ID(v, o);
					UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

					o.pos    = UnityObjectToClipPos(v.vertex.xyz);
                    o.wpos   = mul(unity_ObjectToWorld, v.vertex).xyz;
					o.scrPos = ComputeScreenPos(o.pos);
					#if defined(UNITY_REVERSED_Z)
						o.pos.z = o.pos.w * UNITY_NEAR_CLIP_VALUE * 0.99995; //  0.99995 avoids precision issues on some Android devices causing unexpected clipping of light mesh
					#else
						o.pos.z = o.pos.w - 0.000005;
					#endif

					if (_ForcedInvisible == 1) {
						o.pos.xy = -10000;
                    }

					return o;
				}

				half4 frag(v2f i) : SV_Target
				{
					UNITY_SETUP_INSTANCE_ID(i);
					UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

					float3 rayStart = GetRayStart(i.wpos);
					float3 ray = i.wpos - rayStart;
					float t1 = length(ray);
					float3 rayDir = ray / t1;
					float t0 = ComputeIntersection(rayStart, rayDir);

                    UNITY_BRANCH
                    if (VL_HAS_CUSTOM_BOUNDS) {
                        float b0, b1;
                        BoundsIntersection(rayStart, rayDir, b0, b1);
                        t0 = max(t0, b0);
                        t1 = min(t1, b1);
                    }


					float2 uv = i.scrPos.xy / i.scrPos.w;

					float tfar = t1;
					
					ClampRayDepth(rayStart, uv, i.wpos, t1);
                    if (t0>=t1) return 0;

					SetJitter(uv);
                    //t0 += jitter * JITTERING;
					t0 = clamp(t0 + jitter * JITTERING, t0,  t1 * 0.99);

                    UNITY_BRANCH
                    if (VL_HAS_SHADOWS || VL_IS_SPOT_COOKIE || VL_HAS_TRANSLUCENCY) {
                        ComputeShadowTextureCoords(rayStart, rayDir, t0, t1);
                    }

					half4 color = Raymarch(rayStart, rayDir, t0, t1);

					UNITY_BRANCH
					if (VL_HAS_DIRECT_LIGHT && t1 < tfar) {
						AddDirectLighting(rayStart + t1 * rayDir, uv, color);
					}


				    // Apply dither
					color = max(0, color - (half)(jitter * DITHERING));

					// Final alpha
					color *= _LightColor.a;

					return color;
				}
				ENDHLSL
			}

		}
}
