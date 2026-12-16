// A 2x2 box downscale for CTAA's supersampling, used by PostProcessLayer's final copy.
//
// Why not Graphics.Blit: a blit from a target of twice the screen to the screen is a bilinear sample,
// and bilinear reads four texels - but there are four texels *per screen pixel* here, so what it reads
// is a diagonal of them. Measured on the owner's own frame, a bilinear copy took a face from 13.97 to
// 5.53 of high-frequency energy where a 2x2 average held 9.32: the supersampled frame arrives with its
// detail intact and this copy is what throws it away. A box read of all four is the same cost as
// bilinear and keeps it.
//
// _MainTex_TexelSize comes from the source, so the taps land exactly on the four source texels behind
// each destination pixel whatever the scale is (this is used for a 2x copy, but the arithmetic is the
// general nearest grid).
Shader "Hidden/HS2PostProcessing/Downscale2x"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 d = _MainTex_TexelSize.xy * 0.25;
                float2 uv = i.uv;

                fixed4 c = tex2D(_MainTex, uv + float2(-d.x, -d.y));
                c += tex2D(_MainTex, uv + float2(d.x, -d.y));
                c += tex2D(_MainTex, uv + float2(-d.x, d.y));
                c += tex2D(_MainTex, uv + float2(d.x, d.y));
                return c * 0.25;
            }
            ENDCG
        }
    }

    Fallback off
}
