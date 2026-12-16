Shader "Hidden/CharMaskPass"
{
	Properties
	{
		_MainTex("MainTex", 2D) = "white" {}
		_Color("Color", Color) = (1,1,1,1)
		_Color("Color2", Color) = (1,1,1,1)
		_Color("Color3", Color) = (1,1,1,1)
		_Color("Color4", Color) = (1,1,1,1)
		_Cutoff("Cutoff", Range(0 , 1)) = 0.5
		[HideInInspector] _texcoord2("", 2D) = "white" {}
		[HideInInspector] _texcoord("", 2D) = "white" {}
		[HideInInspector] __dirty("", Int) = 1
        [HideInInspector] _ZWrite ("__zw", Float) = 1.0
		_TessPhongStrength("Phong Tess Strength", Range(0, 1)) = 0.5
		_TessValue("Max Tessellation", Range(1, 32)) = 16
		_TessMin("Tess Min Distance", Float) = 10
		_TessMax("Tess Max Distance", Float) = 250
	}

	SubShader
	{
		Tags { "RenderType" = "Opaque" }

		Cull Off
		CGINCLUDE
		#pragma target 3.0
		ENDCG
		UsePass "Hanmen/CharMaskPassOpaque/FORWARDBASE"

	}

	SubShader
	{
		Tags{ "RenderType" = "TransparentCutout" }

		Cull Off
		CGINCLUDE
		#pragma target 3.0
		ENDCG

		UsePass "Hanmen/CharMaskPassCutout/FORWARDBASE"
	}

	SubShader
	{
		Tags{ "RenderType" = "Transparent" }

		Cull Off
		CGINCLUDE
		#pragma target 3.0
		ENDCG
		UsePass "Hanmen/CharMaskPassAlpha/FORWARDBASE"
	}

	SubShader
	{
		Tags{ "RenderType" = "HairShader" }

		Cull Off
		CGINCLUDE
		#pragma target 3.0
		ENDCG
		UsePass "Hanmen/CharMaskPassHair/FORWARDBASE"
	}


	Fallback "Legacy Shaders/Transparent/Cutout/VertexLit"

}
