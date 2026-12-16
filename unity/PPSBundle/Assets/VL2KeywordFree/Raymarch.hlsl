
Texture2D _BlueNoise;

float4 _BlueNoise_TexelSize;

void SetJitter(float2 uv) {
    uv *= _ScreenParams.xy / (_Downscaling + 1);
    UNITY_BRANCH
    if (VL_HAS_BLUENOISE) {
        float2 noiseUV = uv * _BlueNoise_TexelSize.xy + _WindDirection.ww;
        jitter = _BlueNoise.SampleLevel(sampler_PointRepeat, noiseUV, 0).r;
    } else {
        const float3 magic = float3( 0.06711056, 0.00583715, 52.9829189 );
        jitter = frac( magic.z * frac( dot( uv, magic.xy ) ) );
    }

}


inline float3 ProjectOnPlane(float3 v, float3 planeNormal) {
    float sqrMag = dot(planeNormal, planeNormal);
    float dt = dot(v, planeNormal);
	return v - planeNormal * dt / sqrMag;
}

inline float3 GetRayStart(float3 wpos) {
    float3 cameraPosition = _WorldSpaceCameraPos;
    #if defined(ORTHO_SUPPORT)
	    float3 cameraForward = UNITY_MATRIX_V[2].xyz;
	    float3 rayStart = ProjectOnPlane(wpos - cameraPosition, cameraForward) + cameraPosition;
        return lerp(cameraPosition, rayStart, unity_OrthoParams.w);
    #else
        return cameraPosition;
    #endif
}


half SampleDensity(float3 wpos) {

    half density = 1.0;
    UNITY_BRANCH
    if (VL_HAS_NOISE) {
        density = tex3Dlod(_NoiseTex, float4(wpos * _NoiseScale - _WindDirection.xyz, 0)).r;
        density = saturate( (1.0 - density * _NoiseStrength) * _NoiseFinalMultiplier);
    }

    return density * DistanceAttenuation(wpos);
}

void AddFog(float3 wpos, float energyStep, half4 baseColor, inout half4 sum) {

   half density = SampleDensity(wpos);

   if (density > 0) {
   	half4 fgCol = half4(baseColor.rgb, baseColor.a * density);
        fgCol.rgb *= fgCol.aaa;
        fgCol.a = min(1.0, fgCol.a);

        fgCol *= energyStep;
        sum += fgCol * (1.0 - sum.a);
   }
}



half4 Raymarch(float3 rayStart, float3 rayDir, float t0, float t1) {

    // diffusion
    half spec = VL_IS_POINT ? dot(rayDir, normalize(_ConeTipData.xyz - _WorldSpaceCameraPos)) : dot(rayDir, _ToLightDir.xyz);
    half diffusion = 1.0 + spec * spec * _ToLightDir.w;
    half4 lightColor = half4(_LightColor.rgb * diffusion, _LightColor.a);

    // compute raymarch step
    float rs = MIN_STEPPING + max(0, log(t1-t0)) / FOG_STEPPING;
    half4 sum = half4(0,0,0,0);

    // raymarch
    float3 wpos = rayStart + rayDir * t0;
    rayDir *= rs;

    half energyStep = min(1.0, _Density * half(rs));

	float t = 0;
    t1 -= t0;

    // The shadow source is the same for the whole draw: 2 cubemap, 1 shadow map, cookie or
    // translucency, 0 none.
    int shadowSource = VL_HAS_CUBEMAP ? 2 : (VL_HAS_SHADOWS || VL_IS_SPOT_COOKIE || VL_HAS_TRANSLUCENCY) ? 1 : 0;
    bool plainShadows = VL_HAS_SHADOWS;

    for (int k=0;k<_RayMarchMaxSteps;k++) {
        if (t >= t1) break;
        half4 baseColor = lightColor;
        UNITY_BRANCH
        if (shadowSource == 2) {
       	    half atten = GetShadowCubemapAtten(wpos);
            baseColor = lerp(_ShadowColor, lightColor, atten);
        } else if (shadowSource == 1) {
       	    half3 atten = GetShadowAtten(t / t1);
            baseColor = plainShadows ? lerp(_ShadowColor, lightColor, atten.r) : half4(lightColor.rgb * atten, lightColor.a);
        }
        AddFog(wpos, energyStep, baseColor, sum);
        if (sum.a > 0.99) break;
        t += rs;
        wpos += rayDir;
    }

    return sum;
}