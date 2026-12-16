//LIVENDA CTAA - CINEMATIC TEMPORAL ANTI ALIASING
// CTAA NXT Cinematic Temporal Anti-Aliasing Copyright 2017-2020 Livenda Labs Pty Ltd 

Shader "Hidden/CTAA_Enhance_PC"
{
	Properties
	{
		_MainTex ("Base (RGB)", 2D) = "white" {}
		_AEXCTAA ("Pixel Width", Float) = 1
		_AEYCTAA ("Pixel Height", Float) = 1 
		_AESCTAA ("Strength", Range(0, 5.0)) = 0.60
		_AEMAXCTAA ("Clamp", Range(0, 1.0)) = 0.05
	}

	SubShader
	{
		Pass
		{
			ZTest Always Cull Off ZWrite Off
			Fog { Mode off }
			
			CGPROGRAM

				#pragma vertex vert_img
				#pragma fragment frag
				#pragma fragmentoption ARB_precision_hint_fastest 
				#include "UnityCG.cginc"

				// See CTAA_PC.shader: sampler2D_half is Graphics' PPv2's, and this stack has no such
				// macro. Spelled out here so the pass compiles - only the precision hint is lost.
				#ifndef sampler2D_half
				#define sampler2D_half sampler2D
				#endif

				sampler2D _MainTex;
				half _AEXCTAA;
				half _AEYCTAA;
				half _AESCTAA;
				half _StrengthMAX;
				half _AEMAXCTAA;
			
				
				uniform sampler2D _Motion0;
				uniform float _motionDelta;
				sampler2D_half _CameraMotionVectorsTexture;

				uniform sampler2D _Motion0Dynamic;
				uniform float _motionDeltaDynamic;
				uniform float _AdaptiveEnhanceStrength;

				fixed4 frag(v2f_img i):COLOR
				{
					half2 coords = i.uv;
					half4 color = tex2D(_MainTex, coords);
					half4 original = color;
					
					/*
					float4 mo1 = tex2D(_Motion0, i.uv  );
 					float2 ssVel = ( mo1.xy * 2 -1 ) * mo1.z;
 					ssVel *=  _motionDelta;

 					float4 mo2 = tex2D(_Motion0Dynamic, i.uv  );
 					float2 ssVel2 = ( mo2.xy * 2 -1 ) * mo2.z;
 					ssVel2 *=  _motionDeltaDynamic;
					

 					ssVel += ssVel2;
					*/

					half2 motionJ = tex2D(_CameraMotionVectorsTexture, i.uv).rg;
					
					half4 blur  = tex2D(_MainTex, coords + half2(0.5 *  _AEXCTAA,       -_AEYCTAA));
						  blur += tex2D(_MainTex, coords + half2(      -_AEXCTAA, 0.5 * -_AEYCTAA));
						  blur += tex2D(_MainTex, coords + half2(       _AEXCTAA, 0.5 *  _AEYCTAA));
						  blur += tex2D(_MainTex, coords + half2(0.5 * -_AEXCTAA,        _AEYCTAA));
					blur /= 4;
					
					float delta = lerp(_AESCTAA, _StrengthMAX, saturate(length(motionJ)*_AdaptiveEnhanceStrength) );
					
					half4 lumaStrength = half4(0.2126, 0.7152, 0.0722, 0) * (delta) * 0.666;

					half4 sharp = color - blur;
					color += clamp(dot(sharp, lumaStrength), -_AEMAXCTAA, _AEMAXCTAA);

					return color; 
				}

			ENDCG
		}

		//=====================================================================

		Pass
		{
			ZTest Always Cull Off ZWrite Off
			Fog { Mode off }
			
			CGPROGRAM

				#pragma vertex vert_img
				#pragma fragment frag
				#pragma fragmentoption ARB_precision_hint_fastest 
				#include "UnityCG.cginc"

				#ifndef sampler2D_half
				#define sampler2D_half sampler2D
				#endif

				sampler2D _MainTex;
				sampler2D_half _CameraMotionVectorsTexture;
				half _AEXCTAA;
				half _AEYCTAA;
				half _AESCTAA;
				half _AEMAXCTAA;

				// See CTAA_PC.shader: the resolve is only safe on colours that are finite and not
				// negative, and so is this pass - a NaN fails all three comparisons.
				inline half Bounded(half x, half lowest, half highest)
				{
					return (x < 0.0 || x > 0.0 || x == 0.0) ? clamp(x, lowest, highest) : 0.0;
				}

				inline half4 Finite(half4 c)
				{
					return half4(Bounded(c.r, 0.0, 65472.0), Bounded(c.g, 0.0, 65472.0), Bounded(c.b, 0.0, 65472.0), Bounded(c.a, 0.0, 65472.0));
				}

				fixed4 frag(v2f_img i):COLOR
				{
					
					half2 motionJ = tex2D(_CameraMotionVectorsTexture, i.uv).rg;
					half2 coords = i.uv;
					half4 color = Finite(tex2D(_MainTex, coords));

					half4 blur  = Finite(tex2D(_MainTex, coords + half2(0.5 *  _AEXCTAA,       -_AEYCTAA)));
						  blur += Finite(tex2D(_MainTex, coords + half2(      -_AEXCTAA, 0.5 * -_AEYCTAA)));
						  blur += Finite(tex2D(_MainTex, coords + half2(       _AEXCTAA, 0.5 *  _AEYCTAA)));
						  blur += Finite(tex2D(_MainTex, coords + half2(0.5 * -_AEXCTAA,        _AEYCTAA)));
					blur /= 4;

					float delta = lerp(0.2, 1.2, saturate(length(motionJ)*500));

					half3 lumaStrength = half3(0.2126, 0.7152, 0.0722)*(_AESCTAA*delta+delta);
					half3 sharp = color.rgb - blur.rgb;
					_AEMAXCTAA = 0.009;//// + delta;
					half amount = Bounded(dot(sharp, lumaStrength), -_AEMAXCTAA, _AEMAXCTAA);

					// Brightening is added, as it always was. Darkening is a scale: taking the same number off
					// every channel drove the smaller ones below zero on a dark pixel and left the largest one
					// alone - a dark brown became a pure red, and negative channels went into the resolve. The
					// brightest channel lands exactly where it did; the others now follow it in proportion.
					if (amount < 0.0)
						color.rgb *= saturate(1.0 + amount / max(max(color.r, max(color.g, color.b)), 0.000001));
					else
						color.rgb += amount;

					return color;
				}

			ENDCG
		}

		//=====================================================================
	}

	FallBack off
}
