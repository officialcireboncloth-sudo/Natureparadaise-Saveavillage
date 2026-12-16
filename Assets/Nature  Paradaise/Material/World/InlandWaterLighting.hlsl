#ifndef NATURE_PARADISE_INLAND_WATER_LIGHTING
#define NATURE_PARADISE_INLAND_WATER_LIGHTING

#if !defined(SHADER_API_MOBILE)
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
#endif

TEXTURE2D(_WaveNormal);
SAMPLER(sampler_WaveNormal);
TEXTURE2D(_SkyReflectionMap);
SAMPLER(sampler_SkyReflectionMap);
TEXTURE2D(_CausticMap);
SAMPLER(sampler_CausticMap);

// Matches the flowing material at the shared lake and marsh seams on Pulau C.
static const half RiverSeamOpacity = 0.42h;
static const half RiverSeamClarity = 1.15h;

half InlandWaterOpacity(half depth, half edgeOpacity, half clarityDepth)
{
    return 1.0h - (1.0h - edgeOpacity) * exp2(-depth / clarityDepth);
}

half2 InlandWaterNormal(float2 uv)
{
    return UnpackNormal(SAMPLE_TEXTURE2D(_WaveNormal, sampler_WaveNormal, uv)).xy;
}

half InlandWaterCaustic(float2 bottomXZ, half2 slope)
{
    float2 uv = bottomXZ / _CausticSize + frac(_Time.y * float2(0.023, -0.017)) + slope * 0.14h;
    return SAMPLE_TEXTURE2D(_CausticMap, sampler_CausticMap, uv).b;
}

#if !defined(SHADER_API_MOBILE)
float InlandWaterEyeDepth(float rawDepth)
{
    return IsPerspectiveProjection() ? LinearEyeDepth(rawDepth, _ZBufferParams)
        : LinearDepthToEyeDepth(rawDepth);
}
#endif

half4 ShadeInlandWater(float4 positionCS, float3 positionWS, half2 slope, half depth,
    half4 body, half4 foam, half fogFactor)
{
    half3 viewDirection = GetWorldSpaceNormalizeViewDir(positionWS);
    half detailFade = 1.0h - smoothstep(55.0, 165.0, distance(GetCameraPositionWS(), positionWS));
    slope *= detailFade;
    half3 surfaceNormal = normalize(half3(slope.x, 1.0h, slope.y));
    half grazing = 1.0h - saturate(dot(surfaceNormal, viewDirection));
    half fresnel = grazing * grazing * grazing;
    half2 reflectionSlope = slope * lerp(0.65h, 1.0h, fresnel);
    half3 reflectionNormal = normalize(half3(reflectionSlope.x, 1.0h, reflectionSlope.y));
    half3 reflected = reflect(-viewDirection, reflectionNormal);
    float2 skyUV = float2(0.5 + atan2(reflected.x, reflected.z + 1e-6) * INV_TWO_PI,
        0.5 + asin(clamp(reflected.y, 0.015h, 1.0h)) * INV_PI);
    half3 sky = SAMPLE_TEXTURE2D_LOD(_SkyReflectionMap, sampler_SkyReflectionMap, skyUV,
        _Roughness * 2.8h + (1.0h - fresnel) * 0.55h).rgb;
    half lightLevel = max(_MainLightColor.r, max(_MainLightColor.g, _MainLightColor.b));
    sky *= _ReflectionTint.rgb * lerp(0.10h, 0.86h, smoothstep(0.08h, 0.75h, lightLevel));
    half reflection = _SkyReflectionStrength * (0.13h + 0.72h * fresnel)
        * lerp(0.50h, 1.0h, smoothstep(0.15h, 1.7h, depth));

    half3 lightDirection = _MainLightPosition.xyz;
    half3 daylight = 0.23h + 0.77h * saturate(_MainLightColor.rgb);
    half3 color = lerp(body.rgb * body.a * daylight, sky, reflection);
    color = lerp(color, foam.rgb * daylight, foam.a);
    half opacity = lerp(lerp(body.a, 1.0h, reflection), 1.0h, foam.a);
    half3 halfDirection = SafeNormalize(viewDirection + lightDirection);
    half glint = pow(max(0.001h, saturate(dot(surfaceNormal, halfDirection))),
        exp2(lerp(8.5h, 3.0h, _Roughness)));
    glint *= _SpecularStrength * saturate(dot(surfaceNormal, lightDirection))
        * smoothstep(0.0h, 0.12h, lightDirection.y) * lerp(0.26h, 0.90h, fresnel);
    color += glint * _MainLightColor.rgb * (1.0h - foam.a);
    color = MixFogColor(color, unity_FogColor.rgb * opacity, fogFactor);

    half causticMask = _CausticStrength * smoothstep(0.07h, 0.36h, depth)
        * (1.0h - smoothstep(_CausticMaxDepth * 0.48h, _CausticMaxDepth, depth))
        * detailFade * smoothstep(0.06h, 0.35h, lightDirection.y);
    half3 causticColor = half3(0.76h, 0.94h, 1.0h) * saturate(_MainLightColor.rgb) * _ReflectionTint.rgb;

    #if !defined(SHADER_API_MOBILE)
    if (_CameraOpaqueTexture_TexelSize.z > 4.0 && _RefractionStrength > 0.001h && opacity < 0.99h)
    {
        float2 screenUV = GetNormalizedScreenSpaceUV(positionCS);
        float rawDepth = SampleSceneDepth(screenUV);
        float sceneEye = InlandWaterEyeDepth(rawDepth);
        float waterEye = -TransformWorldToView(positionWS).z;
        float depthToHeight = max(0.0, viewDirection.y)
            / max(0.1, dot(viewDirection, -GetViewForwardDir()));
        float gap = (sceneEye - waterEye) * depthToHeight;
        // Limit the opaque-texture path to the local bed so it does not pull the
        // ocean or another water surface into the result at an outlet.
        if (sceneEye < _ProjectionParams.z - 0.01 && gap > 0.0 && gap < depth + 0.75)
        {
            float2 distortion = TransformWorldToViewDir(float3(slope.x, 0, slope.y), false).xy
                * (_RefractionStrength * 0.055) * smoothstep(0.0, 0.65, gap);
            float2 refractedUV = saturate(screenUV + distortion);
            float refractedDepth = SampleSceneDepth(refractedUV);
            float refractedEye = InlandWaterEyeDepth(refractedDepth);
            float bottomGap = (refractedEye - waterEye) * depthToHeight;
            if (refractedEye >= _ProjectionParams.z - 0.01 || refractedEye <= waterEye + 0.02 || bottomGap > depth + 0.75)
            {
                refractedUV = screenUV;
                refractedDepth = rawDepth;
                bottomGap = gap;
            }

            half3 seabed = SampleSceneColor(refractedUV);
            if (causticMask > 0.001h)
            {
                #if !UNITY_REVERSED_Z
                    refractedDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, refractedDepth);
                #endif
                float3 bottomWS = ComputeWorldSpacePosition(refractedUV, refractedDepth, UNITY_MATRIX_I_VP);
                half caustic = InlandWaterCaustic(bottomWS.xz, slope) * causticMask
                    * (1.0h - smoothstep(_CausticMaxDepth * 0.48h, _CausticMaxDepth, bottomGap));
                seabed += caustic * causticColor * (0.32h + 0.68h * saturate(seabed));
            }
            half3 transmission = exp2(-min(gap, depth) * half3(0.70h, 0.19h, 0.11h));
            return half4(color + seabed * transmission * (1.0h - opacity), 1.0h);
        }
    }
    #endif

    if (causticMask > 0.001h)
    {
        float2 bottomXZ = positionWS.xz - viewDirection.xz * (depth / max(0.40h, viewDirection.y));
        half3 caustic = InlandWaterCaustic(bottomXZ, slope) * causticMask * causticColor
            * (1.0h - opacity) * 0.65h;
        color += MixFogColor(caustic, half3(0, 0, 0), fogFactor);
    }
    return half4(color, opacity);
}

#endif
