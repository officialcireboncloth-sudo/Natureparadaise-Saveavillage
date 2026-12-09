Shader "Nature Paradise/World/Stylized Ocean Mobile"
{
    Properties
    {
        [MainColor] _ShallowColor ("Tepi Laut", Color) = (0.32, 0.72, 0.68, 1)
        _ShelfColor ("Laut Dangkal", Color) = (0.14, 0.52, 0.65, 1)
        _DeepColor ("Laut Dalam", Color) = (0.06, 0.25, 0.40, 1)
        _RippleColor ("Kilau Riak", Color) = (0.52, 0.78, 0.83, 1)
        _FoamColor ("Warna Buih", Color) = (0.82, 0.96, 0.91, 1)
        [NoScaleOffset] _WavePattern ("Pola Riak (R) dan Variasi (G)", 2D) = "gray" {}
        _WaveSize ("Ukuran Pola Riak (m)", Range(8, 80)) = 31
        _WaveSpeed ("Laju Riak (m/s)", Range(0, 3)) = 0.72
        _RippleStrength ("Kekuatan Riak", Range(0, 1)) = 0.16
        _FoamWidth ("Lebar Buih Pantai (m)", Range(0.8, 5)) = 2.7
        _FoamStrength ("Kekuatan Buih", Range(0, 1)) = 0.72
        _DeepAt ("Peralihan Laut Dalam (m)", Range(4, 10)) = 8.2
        [HideInInspector] _ShoreMap ("Kedalaman (R) dan Jarak Pantai (G)", 2D) = "white" {}
        [HideInInspector] _ShoreMapRect ("Asal XZ dan Skala Peta Pantai", Vector) = (0, 0, 1, 1)
        [HideInInspector] _ShoreMapRange ("Rentang Kedalaman dan Jarak", Vector) = (12, 32, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry+15"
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
            float _WaveSize;
            float _WaveSpeed;
            float _FoamWidth;
            half _RippleStrength;
            half _FoamStrength;
            half _DeepAt;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "OceanForward"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex OceanVertex
            #pragma fragment OceanFragment
            #pragma multi_compile_fog

            TEXTURE2D(_WavePattern);
            SAMPLER(sampler_WavePattern);
            TEXTURE2D(_ShoreMap);
            SAMPLER(sampler_ShoreMap);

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
                // Different directions, scale and drift keep the two patterns from lining up.
                output.waveUV.xy = float2(dot(xz, float2(0.92, 0.39)), dot(xz, float2(-0.39, 0.92)))
                    + frac(phase * float2(0.27, -1.0));
                output.waveUV.zw = float2(dot(xz, float2(0.33, -1.29)), dot(xz, float2(1.29, 0.33)))
                    + float2(0.37, 0.58) + frac(phase * float2(-0.43, 0.61));
                return output;
            }

            half4 OceanFragment(Varyings input) : SV_Target
            {
                float2 shore = SAMPLE_TEXTURE2D(_ShoreMap, sampler_ShoreMap, saturate(input.shoreUV)).rg
                    * _ShoreMapRange.xy;
                half2 broad = SAMPLE_TEXTURE2D(_WavePattern, sampler_WavePattern, input.waveUV.xy).rg;
                half2 detail = SAMPLE_TEXTURE2D(_WavePattern, sampler_WavePattern, input.waveUV.zw).rg;

                // Offshore distance smooths the depth at the edge of each rectangular Terrain tile.
                float depth = clamp(shore.x, shore.y * 0.30, 0.38 + shore.y * 0.57);
                half3 water = lerp(_ShallowColor.rgb, _ShelfColor.rgb, smoothstep(0.06, 3.22, depth));
                water = lerp(water, _DeepColor.rgb, smoothstep(2.35, _DeepAt, depth));

                float3 toCamera = GetWorldSpaceViewDir(input.positionWS);
                half grazing = 1.0h - saturate(SafeNormalize(toCamera).y);
                half detailFade = 1.0h - smoothstep(75.0, 235.0, distance(GetCameraPositionWS(), input.positionWS));
                half breakup = broad.g * 0.63h + detail.g * 0.37h;
                water *= lerp(0.92h, 1.07h, breakup);
                half ripple = (broad.r * 0.48h + detail.r * 0.52h) * lerp(0.31h, 0.96h, broad.g);
                half gleam = grazing * grazing * grazing * 0.11h;
                water = lerp(water, _RippleColor.rgb, gleam + ripple * _RippleStrength * detailFade);

                float surf = shore.y / _FoamWidth;
                float uneven = surf + (broad.g - 0.5) * 0.33 + (detail.g - 0.5) * 0.16;
                half lip = (1.0h - smoothstep(0.095, 0.38, uneven))
                    * smoothstep(0.35h, 0.66h, breakup);
                float phase = frac(uneven * 1.12 + broad.g * 0.47 + _Time.y * _WaveSpeed * 0.21);
                half crest = (1.0h - smoothstep(0.035, 0.17, abs(phase - 0.52)))
                    * (1.0h - smoothstep(0.48, 1.29, surf))
                    * smoothstep(0.37h, 0.70h, detail.g) * 0.76h;
                half foam = max(lip, crest) * _FoamStrength * detailFade;
                water = lerp(water, _FoamColor.rgb, foam);

                half3 daylight = 0.30h + 0.70h * saturate(_MainLightColor.rgb);
                return half4(MixFog(water * daylight, input.fog), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Back
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment

            float4 DepthVertex(float3 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS);
            }

            float DepthFragment(float4 positionCS : SV_POSITION) : SV_Target
            {
                return positionCS.z;
            }
            ENDHLSL
        }
    }

    Fallback Off
}

