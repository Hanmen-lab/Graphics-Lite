#ifdef VL_DIRECT_LIGHT_CODE

half3 LightingLambert(half3 lightColor, half3 lightDir, half3 normal) {
    half NdotL = saturate(dot(normal, lightDir));
    return lightColor * NdotL;
}

void AddDirectLighting(float3 wpos, float2 uv, inout half4 sum) {
    half3 color, normal;
    UNITY_BRANCH
    if (VL_DIRECT_LIGHT_BLEND) {
        GBufferData gbuffer;
        GetGBufferData(uv, gbuffer);
	    color = (gbuffer.albedo + gbuffer.specular) * _LightColor.rgb;
        normal = gbuffer.normal;
    } else {
        color = _LightColor.rgb;
        normal = SampleSceneNormals(uv);
    }
    half3 atten = GetShadowAttenWS_Soft(wpos) * DistanceAttenuation(wpos);
    half3 lambert = LightingLambert(color, _ToLightDir.xyz, normal);
    half3 directLight = lambert * atten * DIRECT_LIGHT_MULTIPLIER;
    sum.rgb += directLight * (1.0 - sum.a);
}

#endif