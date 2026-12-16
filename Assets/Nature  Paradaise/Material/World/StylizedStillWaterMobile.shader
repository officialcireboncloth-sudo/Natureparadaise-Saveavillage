Shader "Nature Paradise/World/Stylized Still Water Mobile"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _WavePattern ("Riak (R) dan Variasi (G)", 2D) = "gray" {}
        [MainColor] _ShallowColor ("Air Dangkal", Color) = (0.30, 0.69, 0.69, 1)
        _DeepColor ("Air Dalam", Color) = (0.11, 0.36, 0.52, 1)
        _RippleColor ("Kilau Riak", Color) = (0.64, 0.87, 0.89, 1)
        _RimColor ("Warna Tepian", Color) = (0.77, 0.93, 0.91, 1)
        _WaveSize ("Ukuran Pola Riak (m)", Range(4, 40)) = 18
        _DriftSpeed ("Laju Riak (m/s)", Range(0, 1.5)) = 0.4
        _RippleStrength ("Kekuatan Riak", Range(0, 1)) = 0.24
        _RimWidth ("Lebar Riak Tepian (m)", Range(0.10, 1.5)) = 0.65
        _RimStrength ("Kekuatan Riak Tepian", Range(0, 1)) = 0.24
        _DeepAt ("Peralihan Air Dalam (m)", Range(0.2, 6)) = 3.8
        [Normal] [NoScaleOffset] _WaveNormal ("Normal Map Riak", 2D) = "bump" {}
        [NoScaleOffset] _SkyReflectionMap ("Panorama Pantulan Langit", 2D) = "white" {}
        [NoScaleOffset] _CausticMap ("Pola Caustic (B)", 2D) = "black" {}
        _ReflectionTint ("Tint Pantulan", Color) = (0.92, 0.98, 1, 1)
        _NormalStrength ("Kekuatan Normal", Range(0, 2)) = 0.38
        _SkyReflectionStrength ("Pantulan Langit", Range(0, 1)) = 0.52
        _Roughness ("Roughness Permukaan", Range(0.06, 1)) = 0.39
        _SpecularStrength ("Kekuatan Specular", Range(0, 1)) = 0.11
        _ShallowOpacity ("Opasitas Dangkal", Range(0, 1)) = 0.34
        _ClarityDepth ("Kejernihan (m)", Range(0.1, 6)) = 1.65
        _RefractionStrength ("Pembiasan PC", Range(0, 1)) = 0.38
        _CausticStrength ("Kekuatan Caustic Dangkal", Range(0, 0.5)) = 0.16
        _CausticSize ("Ukuran Pola Caustic (m)", Range(2, 16)) = 6.5
        _CausticMaxDepth ("Batas Kedalaman Caustic (m)", Range(0.4, 4)) = 2.35
        [HideInInspector] _RiverDeepColor ("Warna Tengah Sungai", Color) = (0.18, 0.49, 0.60, 1)
        [HideInInspector] _RiverBankColor ("Warna Tepian Sungai", Color) = (0.35, 0.71, 0.72, 1)
        [HideInInspector] _SeaColor ("Warna Laut di Muara", Color) = (0.30, 0.67, 0.66, 1)
        [HideInInspector] _SeaInfluence ("Transisi ke Laut", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-80" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _ShallowColor;
            half4 _DeepColor;
            half4 _RippleColor;
            half4 _RimColor;
            half4 _RiverDeepColor;
            half4 _RiverBankColor;
            half4 _SeaColor;
            half4 _ReflectionTint;
            float _WaveSize;
            float _DriftSpeed;
            float _CausticSize;
            half _RippleStrength;
            half _RimWidth;
            half _RimStrength;
            half _DeepAt;
            half _SeaInfluence;
            half _NormalStrength;
            half _SkyReflectionStrength;
            half _Roughness;
            half _SpecularStrength;
            half _ShallowOpacity;
            half _ClarityDepth;
            half _RefractionStrength;
            half _CausticStrength;
            half _CausticMaxDepth;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "StillWaterForward"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Back
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex WaterVertex
            #pragma fragment WaterFragment
            #pragma multi_compile_fog

            TEXTURE2D(_WavePattern);
            SAMPLER(sampler_WavePattern);
            #include "InlandWaterLighting.hlsl"

            static const float2 BroadU = float2(0.92, 0.39);
            static const float2 BroadV = float2(-0.39, 0.92);
            static const float2 DetailU = float2(0.39, -1.31);
            static const float2 DetailV = float2(1.31, 0.39);

            struct Attributes
            {
                float3 positionOS : POSITION;
                half4 waterMask : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 waveUV : TEXCOORD0;
                half4 waterMask : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half2 fadeAndFog : TEXCOORD3;
            };

            Varyings WaterVertex(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(positionWS);

                float2 xz = positionWS.xz / _WaveSize;
                float phase = _Time.y * _DriftSpeed / _WaveSize;
                output.waveUV.xy = float2(dot(xz, BroadU), dot(xz, BroadV))
                    + frac(phase * float2(0.52, -0.83));
                output.waveUV.zw = float2(dot(xz, DetailU), dot(xz, DetailV))
                    + float2(0.37, 0.58) + frac(phase * float2(-0.31, 0.68));

                // The baked vertex mask stores metres to shore (0–2), sea influence,
                // distance from visible river transitions, and depth (0–6 metres).
                output.waterMask = input.waterMask;
                output.positionWS = positionWS;
                half clarity = 1.0h - smoothstep(65.0, 185.0, distance(GetCameraPositionWS(), positionWS));
                output.fadeAndFog = half2(clarity, ComputeFogFactor(output.positionCS.z));
                return output;
            }

            half4 WaterFragment(Varyings input) : SV_Target
            {
                half2 broad = SAMPLE_TEXTURE2D(_WavePattern, sampler_WavePattern, input.waveUV.xy).rg;
                half2 detail = SAMPLE_TEXTURE2D(_WavePattern, sampler_WavePattern, input.waveUV.zw).rg;
                half breakup = broad.g * 0.64h + detail.g * 0.36h;
                half bank = input.waterMask.r * 2.0h;
                half shallowBank = 1.0h - smoothstep(0.08h, 1.65h, bank);
                half depth = input.waterMask.a * 6.0h;
                half depthFade = smoothstep(0.06h, _DeepAt, depth);
                half3 water = lerp(_ShallowColor.rgb, _DeepColor.rgb, depthFade * (1.0h - shallowBank * 0.38h));

                half riverMix = 1.0h - input.waterMask.b;
                half3 river = lerp(_RiverDeepColor.rgb, _RiverBankColor.rgb, shallowBank);
                water = lerp(water, river, riverMix);
                water = lerp(water, _SeaColor.rgb, input.waterMask.g * _SeaInfluence * 0.86h);
                water *= lerp(0.92h, 1.07h, breakup);

                half curves = broad.r * 0.58h + detail.r * 0.42h;
                half sparkle = curves * lerp(0.38h, 1.0h, broad.g) * _RippleStrength * input.fadeAndFog.x;
                water = lerp(water, _RippleColor.rgb, sparkle * lerp(1.0h, 0.65h, riverMix));

                half width = max(0.04h, _RimWidth + (breakup - 0.50h) * 0.24h);
                half rim = (1.0h - smoothstep(width * 0.24h, width, bank))
                    * smoothstep(0.33h, 0.69h, breakup) * _RimStrength;
                rim *= (1.0h - riverMix) * input.fadeAndFog.x;
                half2 n0 = InlandWaterNormal(input.waveUV.xy);
                half2 n1 = InlandWaterNormal(input.waveUV.zw);
                half2 slope = (n0.x * BroadU + n0.y * BroadV) * 0.66h
                    + (n1.x * DetailU + n1.y * DetailV) * 0.34h;
                slope *= _NormalStrength;
                half opacity = InlandWaterOpacity(depth, lerp(_ShallowOpacity, RiverSeamOpacity, riverMix),
                    lerp(_ClarityDepth, RiverSeamClarity, riverMix));
                return ShadeInlandWater(input.positionCS, input.positionWS, slope, depth,
                    half4(water, opacity), half4(_RimColor.rgb, rim), input.fadeAndFog.y);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
