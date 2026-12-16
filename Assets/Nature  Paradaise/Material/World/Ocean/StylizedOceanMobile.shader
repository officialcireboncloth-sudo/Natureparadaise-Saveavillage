Shader "Nature Paradise/World/Stylized Ocean Mobile"
{
    Properties
    {
        [MainColor] _ShallowColor ("Tepi Laut", Color) = (0.035, 0.81, 0.70, 1)
        _ShelfColor ("Laut Dangkal", Color) = (0.025, 0.59, 0.68, 1)
        _DeepColor ("Laut Dalam", Color) = (0.045, 0.36, 0.56, 1)
        _ShallowOpacity ("Opasitas Tepi Laut", Range(0, 1)) = 0.22
        _FogHalfDepth ("Kejernihan Bawah Air (m)", Range(0.5, 6)) = 2.9
        _RippleColor ("Tint Pantulan Langit", Color) = (0.92, 0.98, 1, 1)
        [NoScaleOffset] _SkyReflectionMap ("Panorama Pantulan Langit", 2D) = "white" {}
        _SkyReflectionStrength ("Pantulan Langit", Range(0, 1)) = 0.85
        _RefractionStrength ("Pembiasan PC", Range(0, 1)) = 0.55
        _FoamColor ("Warna Buih", Color) = (0.95, 1, 0.98, 1)
        [NoScaleOffset] _WavePattern ("Ombak (R), Buih (G), Caustic (B)", 2D) = "gray" {}
        [Normal] [NoScaleOffset] _WaveNormal ("Normal Map Ombak", 2D) = "bump" {}
        _NormalStrength ("Kekuatan Normal", Range(0, 2)) = 0.78
        _Roughness ("Roughness Permukaan", Range(0.06, 1)) = 0.34
        _SpecularStrength ("Kekuatan Specular", Range(0, 1)) = 0.13
        _WaveSize ("Ukuran Pola Ombak (m)", Range(8, 80)) = 34
        _WaveSpeed ("Laju Riak (m/s)", Range(0, 3)) = 0.72
        _RippleStrength ("Variasi Warna Ombak", Range(0, 1)) = 0.10
        _CausticStrength ("Kekuatan Caustic Dangkal", Range(0, 0.5)) = 0.19
        _CausticSize ("Ukuran Pola Caustic (m)", Range(2, 16)) = 7.5
        _FoamWidth ("Lebar Buih Pantai (m)", Range(0.8, 5)) = 1.45
        _FoamStrength ("Kekuatan Buih", Range(0, 1)) = 0.94
        _ContactFoamWidth ("Lebar Buih Kontak PC (m)", Range(0, 1.5)) = 0.42
        _DeepAt ("Peralihan Laut Dalam (m)", Range(4, 10)) = 8.2
        [HideInInspector] _ShoreMap ("Kedalaman (R) dan Jarak Pantai (G)", 2D) = "white" {}
        [HideInInspector] _ShoreMapRect ("Asal XZ dan Skala Peta Pantai", Vector) = (0, 0, 1, 1)
        [HideInInspector] _ShoreMapRange ("Rentang Kedalaman dan Jarak", Vector) = (12, 32, 0, 0)
        [HideInInspector] _SwampCutout ("Mask Rawa", 2D) = "black" {}
        [HideInInspector] _SwampCutoutRect ("Asal XZ dan Skala Mask Rawa", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent-100"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _ShallowColor;
            half4 _ShelfColor;
            half4 _DeepColor;
            half4 _RippleColor;
            half4 _FoamColor;
            float4 _ShoreMapRect;
            float4 _ShoreMapRange;
            float4 _SwampCutoutRect;
            float _WaveSize;
            float _WaveSpeed;
            float _FoamWidth;
            float _ContactFoamWidth;
            float _CausticSize;
            half _RippleStrength;
            half _FoamStrength;
            half _DeepAt;
            half _ShallowOpacity;
            half _FogHalfDepth;
            half _NormalStrength;
            half _Roughness;
            half _SpecularStrength;
            half _SkyReflectionStrength;
            half _RefractionStrength;
            half _CausticStrength;
        CBUFFER_END

        static const float2 BroadU = float2(0.92, 0.39);
        static const float2 BroadV = float2(-0.39, 0.92);
        static const float2 DetailU = float2(1.12, -0.69);
        static const float2 DetailV = float2(0.69, 1.12);
        ENDHLSL

        Pass
        {
            Name "OceanForward"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Back
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex OceanVertex
            #pragma fragment OceanFragment
            #pragma multi_compile_fog

            #if !defined(SHADER_API_MOBILE)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #endif

            TEXTURE2D(_WavePattern);
            SAMPLER(sampler_WavePattern);
            TEXTURE2D(_WaveNormal);
            SAMPLER(sampler_WaveNormal);
            TEXTURE2D(_SkyReflectionMap);
            SAMPLER(sampler_SkyReflectionMap);
            TEXTURE2D(_ShoreMap);
            SAMPLER(sampler_ShoreMap);
            TEXTURE2D(_SwampCutout);
            SAMPLER(sampler_SwampCutout);

            struct Attributes
            {
                float3 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 waveUV : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float2 shoreUV : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings OceanVertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.shoreUV = (output.positionWS.xz - _ShoreMapRect.xy) * _ShoreMapRect.zw;
                output.fog = ComputeFogFactor(output.positionCS.z);

                float2 xz = output.positionWS.xz / _WaveSize;
                float phase = _Time.y * _WaveSpeed / _WaveSize;
                // The smaller waves cross the swell so their crests disperse instead of forming bands.
                output.waveUV.xy = float2(dot(xz, BroadU), dot(xz, BroadV))
                    + frac(phase * float2(0.27, -1.0));
                output.waveUV.zw = float2(dot(xz, DetailU), dot(xz, DetailV))
                    + float2(0.37, 0.58) + frac(phase * float2(-0.43, 0.61));
                return output;
            }

            #if !defined(SHADER_API_MOBILE)
                float OceanEyeDepth(float rawDepth)
                {
                    return IsPerspectiveProjection() ? LinearEyeDepth(rawDepth, _ZBufferParams)
                        : LinearDepthToEyeDepth(rawDepth);
                }
            #endif

            half OceanCaustic(float2 seabedXZ, half2 slope)
            {
                float2 uv = seabedXZ / _CausticSize + frac(_Time.y * float2(0.023, -0.017))
                    + slope * 0.14h;
                return SAMPLE_TEXTURE2D(_WavePattern, sampler_WavePattern, uv).b;
            }

            half4 OceanFragment(Varyings input) : SV_Target
            {
                // The continuous sea plane extends beneath the transparent inland water.
                float2 swampUV = (input.positionWS.xz - _SwampCutoutRect.xy) * _SwampCutoutRect.zw;
                if (all(swampUV > 0.0) && all(swampUV < 1.0))
                {
                    clip(0.5h - SAMPLE_TEXTURE2D_LOD(_SwampCutout, sampler_SwampCutout, swampUV, 0).r);
                }

                float2 shore = SAMPLE_TEXTURE2D(_ShoreMap, sampler_ShoreMap, saturate(input.shoreUV)).rg
                    * _ShoreMapRange.xy;
                half2 broad = SAMPLE_TEXTURE2D(_WavePattern, sampler_WavePattern, input.waveUV.xy).rg;
                half2 detail = SAMPLE_TEXTURE2D(_WavePattern, sampler_WavePattern, input.waveUV.zw).rg;

                // Offshore distance smooths the depth at the edge of each rectangular Terrain tile.
                float depth = clamp(shore.x, shore.y * 0.30, 0.38 + shore.y * 0.57);
                half deepWater = smoothstep(2.35, _DeepAt, depth);
                half3 water = lerp(_ShallowColor.rgb, _ShelfColor.rgb, smoothstep(0.06, 3.22, depth));
                water = lerp(water, _DeepColor.rgb, deepWater);
                // Absorb the seabed gradually, then fully mask it at the offshore depth.
                half seabedVisibility = (1.0h - _ShallowOpacity) * exp2(-depth / _FogHalfDepth);
                half opacity = 1.0h - seabedVisibility * (1.0h - deepWater);

                half3 viewDirection = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half detailFade = 1.0h - smoothstep(75.0, 235.0, distance(GetCameraPositionWS(), input.positionWS));
                half2 broadNormal = UnpackNormal(SAMPLE_TEXTURE2D(_WaveNormal, sampler_WaveNormal, input.waveUV.xy)).xy;
                half2 detailNormal = UnpackNormal(SAMPLE_TEXTURE2D(_WaveNormal, sampler_WaveNormal, input.waveUV.zw)).xy;
                // Rotate each normal back to world XZ before combining the two moving layers.
                half2 slope = (broadNormal.x * BroadU + broadNormal.y * BroadV) * 0.68h
                    + (detailNormal.x * DetailU + detailNormal.y * DetailV) * 0.32h;
                slope *= _NormalStrength * lerp(0.20h, 1.0h, detailFade);
                half3 normalWS = normalize(half3(slope.x, 1.0h, slope.y));
                half grazing = 1.0h - saturate(dot(normalWS, viewDirection));
                half swell = broad.r * 0.64h + detail.r * 0.36h;
                half breakup = broad.g * 0.55h + detail.g * 0.45h;
                water *= 1.0h + (2.0h * swell - 1.0h) * _RippleStrength * detailFade;
                half fresnel = grazing * grazing * grazing;
                half shoreReflection = lerp(0.36h, 1.0h, smoothstep(0.15h, 3.5h, depth));
                half skyReflection = _SkyReflectionStrength * (0.13h + fresnel * 0.78h) * shoreReflection;

                half3 lightDirection = _MainLightPosition.xyz;
                half3 halfDirection = SafeNormalize(viewDirection + lightDirection);
                half roughness = saturate(_Roughness + (swell - 0.50h) * 0.17h);
                half2 reflectionSlope = slope * lerp(0.64h, 1.0h, fresnel);
                half3 reflectionNormal = normalize(half3(reflectionSlope.x, 1.0h, reflectionSlope.y));
                half3 reflectedDirection = reflect(-viewDirection, reflectionNormal);
                // A panorama of the map skybox avoids the low global reflection intensity.
                float2 skyUV = float2(0.5 + atan2(reflectedDirection.x, reflectedDirection.z + 1e-6) * INV_TWO_PI,
                    0.5 + asin(clamp(reflectedDirection.y, 0.015h, 1.0h)) * INV_PI);
                half3 sky = SAMPLE_TEXTURE2D_LOD(_SkyReflectionMap, sampler_SkyReflectionMap,
                    skyUV, roughness * 2.8h + (1.0h - fresnel) * 0.55h).rgb;
                half lightLevel = max(_MainLightColor.r, max(_MainLightColor.g, _MainLightColor.b));
                half skyExposure = lerp(0.10h, 0.86h, smoothstep(0.08h, 0.75h, lightLevel));
                sky *= _RippleColor.rgb * skyExposure;
                half exponent = exp2(lerp(8.5h, 3.0h, roughness));
                half specular = pow(max(0.001h, saturate(dot(normalWS, halfDirection))), exponent);
                specular *= _SpecularStrength * saturate(dot(normalWS, lightDirection))
                    * smoothstep(0.0h, 0.12h, lightDirection.y) * lerp(0.26h, 0.90h, fresnel);

                // The baked shore distance anchors the foam on every graphics tier.
                float foamWidth = _FoamWidth * lerp(0.55h, 1.35h, breakup);
                half foam = 1.0h - smoothstep(foamWidth * 0.36, foamWidth, shore.y);
                #if !defined(SHADER_API_MOBILE)
                    // If URP is using its far-depth fallback, the contact foam fades to zero.
                    float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    float rawDepth = SampleSceneDepth(screenUV);
                    float sceneEye = OceanEyeDepth(rawDepth);
                    float waterEye = -TransformWorldToView(input.positionWS).z;
                    float depthToHeight = max(0.0, viewDirection.y)
                        / max(0.1, dot(viewDirection, -GetViewForwardDir()));
                    float gap = (sceneEye - waterEye) * depthToHeight;
                    float contactWidth = _ContactFoamWidth * lerp(0.64h, 1.36h, breakup);
                    half contact = smoothstep(0.004, 0.035, gap)
                        * (1.0h - smoothstep(0.04, max(0.041, contactWidth), gap));
                    foam = max(foam, contact * step(0.001, contactWidth) * detailFade);
                #endif
                foam *= _FoamStrength * lerp(0.62h, 1.0h, smoothstep(0.20h, 0.75h, breakup));

                half3 daylight = 0.30h + 0.70h * saturate(_MainLightColor.rgb);
                water = lerp(water * daylight * opacity, sky, skyReflection);
                water = lerp(water, _FoamColor.rgb * daylight, foam);
                opacity = lerp(lerp(opacity, 1.0h, skyReflection), 1.0h, foam);
                // Sun glints add reflected light without increasing the water's opacity.
                water += specular * _MainLightColor.rgb * (1.0h - foam);
                water = MixFogColor(water, unity_FogColor.rgb * opacity, input.fog);
                half causticMask = _CausticStrength * smoothstep(0.10h, 0.44h, depth)
                    * (1.0h - smoothstep(1.40h, 3.05h, depth)) * detailFade
                    * smoothstep(0.06h, 0.35h, lightDirection.y);
                half3 causticColor = half3(0.76h, 0.94h, 1.0h) * saturate(_MainLightColor.rgb);

                #if !defined(SHADER_API_MOBILE)
                    if (_CameraOpaqueTexture_TexelSize.z > 4.0
                        && sceneEye < _ProjectionParams.z - 0.01 && gap > 0.0 && opacity < 0.99h)
                    {
                        float2 distortion = TransformWorldToViewDir(float3(slope.x, 0, slope.y), false).xy
                            * (_RefractionStrength * 0.055) * smoothstep(0.0, 0.65, gap);
                        float2 refractedUV = saturate(screenUV + distortion);
                        float refractedDepth = SampleSceneDepth(refractedUV);
                        // Reject a distorted tap that would pull a foreground object into the water.
                        if (OceanEyeDepth(refractedDepth) <= waterEye + 0.02)
                        {
                            refractedUV = screenUV;
                            refractedDepth = rawDepth;
                        }
                        half3 seabed = SampleSceneColor(refractedUV);
                        if (causticMask > 0.001h)
                        {
                            float bottomGap = (OceanEyeDepth(refractedDepth) - waterEye) * depthToHeight;
                            #if !UNITY_REVERSED_Z
                                refractedDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, refractedDepth);
                            #endif
                            float3 bottomWS = ComputeWorldSpacePosition(refractedUV, refractedDepth, UNITY_MATRIX_I_VP);
                            half caustic = OceanCaustic(bottomWS.xz, slope) * causticMask
                                * (1.0h - smoothstep(1.40h, 3.05h, bottomGap));
                            seabed += caustic * causticColor * (0.32h + 0.68h * saturate(seabed));
                        }
                        half3 transmission = exp2(-min(gap, depth) * half3(0.72h, 0.19h, 0.09h));
                        return half4(water + seabed * transmission * (1.0h - opacity), 1.0h);
                    }
                #endif
                if (causticMask > 0.001h)
                {
                    // Approximate the view ray's hit on the seabed using the baked shore depth.
                    float2 bottomXZ = input.positionWS.xz - viewDirection.xz * (depth / max(0.40h, viewDirection.y));
                    half3 caustic = OceanCaustic(bottomXZ, slope) * causticMask * causticColor
                        * (1.0h - opacity) * 0.65h;
                    water += MixFogColor(caustic, half3(0, 0, 0), input.fog);
                }
                return half4(water, opacity);
            }
            ENDHLSL
        }
    }

    Fallback Off
}

