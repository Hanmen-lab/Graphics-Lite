// HS2PostProcessing: Volumetric Lights 2's dust particles without keywords (see KeywordFree.hlsl).
Shader "HS2PostProcessing/VolumetricLights/DustParticles" {

Properties {
     _MainTex ("Particle Texture", 2D) = "white" {}
	[HideInInspector] _ParticleDistanceAtten ("Distance Atten", Float) = 10
	[HideInInspector] _ParticleTintColor ("Tint Color", Color) = (0.5,0.5,0.5,0.5)
		[HideInInspector] _BoundsCenter("Bounds Center", Vector) = (0,0,0)
		[HideInInspector] _BoundsExtents("Bounds Size", Vector) = (0,0,0)
		[HideInInspector] _ConeTipData("Cone Tip Data", Vector) = (0,0,0,0.1)
		[HideInInspector] _ExtraGeoData("Extra Geo Data", Vector) = (1.0, 0, 0)
        [HideInInspector] _Border("Border", Float) = 0.1
        [HideInInspector] _DistanceFallOff("Length Falloff", Float) = 0
        [HideInInspector] _NearClipDistance("Near Clip Distance", Float) = 0
        [HideInInspector] _FallOff("FallOff Physical", Vector) = (1.0, 2.0, 1.0)
        [HideInInspector] _ConeAxis("Cone Axis", Vector) = (0,0,0,0.5)
        [HideInInspector] _AreaExtents("Area Extents", Vector) = (0,0,0,1)
        [HideInInspector] _ShadowIntensity("Shadow Intensity", Vector) = (0,1,0,0)
		[HideInInspector] _Cookie2D("Cookie (2D)", 2D) = "black" {}
		[HideInInspector] _Cookie2D_SS("Cookie (Scale and Speed)", Vector) = (1,1,0,0)
        [HideInInspector] _Cookie2D_Offset("Cookie (Offset)", Vector) = (0,0,0,0)
		[HideInInspector] _VLLightType("Light Type", Float) = 0
		[HideInInspector] _VLShadowMode("Shadow Mode", Float) = 0
		[HideInInspector] _VLNoise("Noise", Float) = 0
		[HideInInspector] _VLBlueNoise("Blue Noise", Float) = 0
		[HideInInspector] _VLPhysicalAtten("Physical Attenuation", Float) = 0
		[HideInInspector] _VLDirectLight("Direct Light", Float) = 0
		[HideInInspector] _VLCustomBounds("Custom Bounds", Float) = 0
}

SubShader {

    Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
    Blend SrcAlpha One
    ColorMask RGB
    Cull Off Lighting Off ZWrite Off

        Pass {

            CGPROGRAM
    		#pragma prefer_hlslcc gles
			#pragma exclude_renderers d3d11_9x
            #pragma target 3.5 // raised from 3.0: separate sampler objects (SamplerState) need SM3.5 in Unity 2018.4
            #pragma vertex vert
            #pragma fragment frag
            // No VL_* keywords: the light's options are the _VL* values (KeywordFree.hlsl).
            #pragma multi_compile_instancing
            #include "DustParticlesForwardPass.hlsl"
            ENDCG
        }
    }
}
