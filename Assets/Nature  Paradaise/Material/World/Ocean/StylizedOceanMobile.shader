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
        [Header(Air Bening)]
        _ShoreAlpha ("Kebeningan di Tepi (0 = bening)", Range(0, 1)) = 0.6
        _ClearDepth ("Dasar Terlihat Sampai (m)", Range(0.5, 6)) = 1.6
        [Header(Pola Cahaya di Dasar)]
        _CausticColor ("Warna Pola Cahaya", Color) = (0.92, 1, 0.97, 1)
        _CausticStrength ("Kekuatan Pola Cahaya", Range(0, 1)) = 0.26
        _CausticSize ("Ukuran Pola Cahaya (m)", Range(0.5, 6)) = 1.9
        _CausticSpeed ("Laju Pola Cahaya", Range(0, 3)) = 0.9
        _CausticDepth ("Pola Cahaya Sampai Kedalaman (m)", Range(0.5, 8)) = 1.6
        [Header(Ombak dan Kilau)]
        _WashStrength ("Kekuatan Ombak ke Pantai", Range(0, 1)) = 0.85
        _SkyColor ("Pantulan Langit", Color) = (0.45, 0.74, 0.92, 1)
        _Reflection ("Kekuatan Pantulan", Range(0, 1)) = 0.14
        _Glint ("Kilau Matahari", Range(0, 2)) = 0.9
        _Sparkle ("Kerlip", Range(0, 1)) = 0.55
        _RingStrength ("Riak Pemain", Range(0, 1)) = 0.8
        _FogAmount ("Pengaruh Kabut Cuaca", Range(0, 1)) = 0.3
        [HideInInspector] _ShoreMap ("Kedalaman (R) dan Jarak Pantai (G)", 2D) = "white" {}
        [HideInInspector] _ShoreMapRect ("Asal XZ dan Skala Peta Pantai", Vector) = (0, 0, 1, 1)
        [HideInInspector] _ShoreMapRange ("Rentang Kedalaman dan Jarak", Vector) = (12, 32, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent-60"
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
            half4 _CausticColor;
            half4 _SkyColor;
            half _ShoreAlpha;
            half _ClearDepth;
            half _CausticStrength;
            float _CausticSize;
            float _CausticSpeed;
            half _CausticDepth;
            half _WashStrength;
            half _Reflection;
            half _Glint;
            half _Sparkle;
            half _RingStrength;
            half _FogAmount;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "OceanForward"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Back
            // Shallow water lets the seabed show through; deep water is fully opaque.
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex OceanVertex
            #pragma fragment OceanFragment
            #pragma multi_compile_fog

            #include "../WaterCommon.hlsl"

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
                // A narrow turquoise band at the beach, then quickly deep blue, as in a cartoon sea.
                half3 water = lerp(_ShallowColor.rgb, _ShelfColor.rgb, smoothstep(0.05, 1.7, depth));
                water = lerp(water, _DeepColor.rgb, smoothstep(1.2, _DeepAt, depth));

                half detailFade = 1.0h - smoothstep(75.0, 235.0, distance(GetCameraPositionWS(), input.positionWS));
                half breakup = broad.g * 0.63h + detail.g * 0.37h;
                water *= lerp(0.92h, 1.07h, breakup);
                // Crisp wave lines, fading at a distance and at low angles where the pattern smears into patches.
                half3 view = SafeNormalize(GetWorldSpaceViewDir(input.positionWS));
                half steep = smoothstep(0.25h, 0.75h, view.y);
                half ripple = (broad.r * 0.48h + detail.r * 0.52h) * lerp(0.31h, 0.96h, broad.g);
                // Thin bright lines along the ridge of the pattern rather than filled patches.
                half rippleLines = (1.0h - smoothstep(0.035h, 0.11h, abs(ripple - 0.5h))) * smoothstep(0.3h, 0.45h, ripple);
                rippleLines = max(rippleLines, (1.0h - smoothstep(0.05h, 0.15h, abs(ripple - 0.5h))) * 0.55h);
                // Darker troughs between the lines give the deep water its cartoon texture.
                water *= lerp(0.82h, 1.0h, smoothstep(0.15h, 0.45h, ripple));
                water = lerp(water, _RippleColor.rgb, rippleLines * _RippleStrength * detailFade * lerp(0.5h, 1.0h, steep));

                // Sunlight patterns on the sandy bottom of the shallows.
                half shallow = (1.0h - smoothstep(0.2h, _CausticDepth, (half)depth)) * detailFade;
                half caustic = 0.0h;
                [branch] if (shallow > 0.01h)
                    caustic = NPWaterCausticsLayered(input.positionWS.xz, broad.gr, _CausticSize, _Time.y * _CausticSpeed) * shallow;
                water = lerp(water, _CausticColor.rgb, caustic * _CausticStrength);

                // Sky colour at grazing angles.
                half3 normal = NPWaterNormal(broad, detail, 0.55h);
                half4 light = NPWaterLight(normal, input.positionWS);
                water = lerp(water, _SkyColor.rgb, saturate(light.a * _Reflection + 0.06h * _Reflection));

                // Foam: a steady lip at the shore, crests rolling in, and a wash line that runs up and back.
                float surf = shore.y / _FoamWidth;
                float uneven = surf + (broad.g - 0.5) * 0.33 + (detail.g - 0.5) * 0.16;
                // A thick lacy foam band: solid at the waterline, breaking into holes further out.
                half lace = smoothstep(0.40h, 0.58h, detail.g * 0.55h + broad.r * 0.45h);
                half edgeLine = 1.0h - smoothstep(0.06, 0.16, uneven);
                half band = 1.0h - smoothstep(0.18, 0.55, uneven);
                half lip = max(edgeLine, band * lace);
                float phase = frac(uneven * 1.12 + broad.g * 0.47 + _Time.y * _WaveSpeed * 0.21);
                half crest = (1.0h - smoothstep(0.035, 0.17, abs(phase - 0.52)))
                    * (1.0h - smoothstep(0.3, 0.85, surf))
                    * smoothstep(0.37h, 0.70h, detail.g) * 0.45h;
                float swash = 0.5 + 0.5 * sin(_Time.y * (0.9 + _WaveSpeed) + uneven * 2.1 + broad.g * 1.3);
                float washAt = 0.08 + 0.34 * swash;
                half washLine = (1.0h - smoothstep(0.03, 0.09, abs(uneven - washAt)))
                    * (1.0h - smoothstep(0.6, 1.0, surf));
                half washSheet = (1.0h - smoothstep(washAt - 0.06, washAt, uneven)) * 0.32h
                    * smoothstep(0.30h, 0.62h, detail.g);
                half wash = max(washLine, washSheet) * _WashStrength;
                half rings = NPWaterRings(input.positionWS.xz, _Time.y) * _RingStrength;
                half foam = saturate(max(max(lip, crest) * _FoamStrength, wash) + rings) * detailFade;
                water = lerp(water, _FoamColor.rgb, foam);

                half3 daylight = NPWaterDaylight(0.42h);
                water = NPWaterSaturate(water, 1.0h);
                half sunUp = saturate(_MainLightPosition.y * 4.0h);
                half twinkle = NPWaterSparkle(broad, detail) * _Sparkle * detailFade * sunUp;
                half3 shine = light.rgb * _Glint + _MainLightColor.rgb * twinkle;
                water = water * daylight + shine;

                half alpha = lerp(_ShoreAlpha, 1.0h, smoothstep(0.0h, _ClearDepth, (half)depth));
                alpha = saturate(max(alpha, foam) + caustic * _CausticStrength * 0.35h + light.a * 0.3h + dot(shine, half3(0.33h, 0.33h, 0.33h)));
                return half4(NPWaterFog(water, input.fog, _FogAmount), alpha);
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

