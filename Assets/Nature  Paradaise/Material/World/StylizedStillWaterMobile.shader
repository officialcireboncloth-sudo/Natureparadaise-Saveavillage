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
        [Header(Air Bening)]
        _ShoreAlpha ("Kebeningan di Tepi (0 = bening)", Range(0, 1)) = 0.1
        _ClearDepth ("Dasar Terlihat Sampai (m)", Range(0.3, 8)) = 5.0
        _Absorption ("Serapan Warna per Meter (RGB)", Vector) = (1.3, 0.3, 0.24, 0)
        [Header(Pola Cahaya di Dasar)]
        _CausticColor ("Warna Pola Cahaya", Color) = (0.92, 1, 0.97, 1)
        _CausticStrength ("Kekuatan Pola Cahaya", Range(0, 1)) = 0.24
        _CausticSize ("Ukuran Pola Cahaya (m)", Range(0.5, 6)) = 1.6
        _CausticSpeed ("Laju Pola Cahaya", Range(0, 3)) = 0.8
        _CausticDepth ("Pola Cahaya Sampai Kedalaman (m)", Range(0.3, 6)) = 1.4
        [Header(Kilau)]
        _SkyColor ("Pantulan Langit", Color) = (0.70, 0.88, 0.98, 1)
        _Reflection ("Kekuatan Pantulan", Range(0, 1)) = 0.28
        _Glint ("Kilau Matahari", Range(0, 2)) = 0.8
        _Sparkle ("Kerlip", Range(0, 1)) = 0.45
        _RingStrength ("Riak Pemain", Range(0, 1)) = 0.8
        _FogAmount ("Pengaruh Kabut Cuaca", Range(0, 1)) = 0.3
        [HideInInspector] _RiverDeepColor ("Warna Tengah Sungai", Color) = (0.18, 0.49, 0.60, 1)
        [HideInInspector] _RiverBankColor ("Warna Tepian Sungai", Color) = (0.35, 0.71, 0.72, 1)
        [HideInInspector] _SeaColor ("Warna Laut di Muara", Color) = (0.30, 0.67, 0.66, 1)
        [HideInInspector] _SeaInfluence ("Transisi ke Laut", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-70" }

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
            float _WaveSize;
            float _DriftSpeed;
            half _RippleStrength;
            half _RimWidth;
            half _RimStrength;
            half _DeepAt;
            half _SeaInfluence;
            half4 _CausticColor;
            half4 _SkyColor;
            half _ShoreAlpha;
            half _ClearDepth;
            half _CausticStrength;
            float _CausticSize;
            float _CausticSpeed;
            half _CausticDepth;
            half _Reflection;
            half _Glint;
            half _Sparkle;
            half _RingStrength;
            half _FogAmount;
            half4 _Absorption;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            // Drawn first: tints the lake bed seen through the water, soaking up red with depth.
            Name "StillWaterBedTint"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Back
            Blend DstColor Zero
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex TintVertex
            #pragma fragment TintFragment

            struct TintAttributes { float3 positionOS : POSITION; half4 waterMask : COLOR; };
            struct TintVaryings { float4 positionCS : SV_POSITION; half depth : TEXCOORD0; };

            TintVaryings TintVertex(TintAttributes input)
            {
                TintVaryings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.depth = input.waterMask.a * 6.0h;
                return output;
            }

            half4 TintFragment(TintVaryings input) : SV_Target
            {
                return half4(exp(-_Absorption.rgb * (input.depth + 0.15h)), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "StillWaterForward"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Back
            // Clear water: the bottom shows through, fading out with depth. Premultiplied alpha.
            Blend One OneMinusSrcAlpha
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex WaterVertex
            #pragma fragment WaterFragment
            #pragma multi_compile_fog

            #include "WaterCommon.hlsl"

            TEXTURE2D(_WavePattern);
            SAMPLER(sampler_WavePattern);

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
                half4 daylightAndFog : TEXCOORD2;
                half2 viewEffects : TEXCOORD3;
                float3 positionWS : TEXCOORD4;
            };

            Varyings WaterVertex(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionWS = positionWS;

                float2 xz = positionWS.xz / _WaveSize;
                float phase = _Time.y * _DriftSpeed / _WaveSize;
                output.waveUV.xy = float2(dot(xz, float2(0.92, 0.39)), dot(xz, float2(-0.39, 0.92)))
                    + frac(phase * float2(0.52, -0.83));
                output.waveUV.zw = float2(dot(xz, float2(0.39, -1.31)), dot(xz, float2(1.31, 0.39)))
                    + float2(0.37, 0.58) + frac(phase * float2(-0.31, 0.68));

                // The baked vertex mask stores metres to shore (0–2), sea influence,
                // distance from visible river transitions, and depth (0–6 metres).
                output.waterMask = input.waterMask;
                output.daylightAndFog = half4(NPWaterDaylight(0.38h), ComputeFogFactor(output.positionCS.z));
                half grazing = 1.0h - saturate(SafeNormalize(GetWorldSpaceViewDir(positionWS)).y);
                half clarity = 1.0h - smoothstep(65.0, 185.0, distance(GetCameraPositionWS(), positionWS));
                output.viewEffects = half2(grazing * grazing * grazing, clarity);
                return output;
            }

            half4 WaterFragment(Varyings input) : SV_Target
            {
                half2 broad = SAMPLE_TEXTURE2D(_WavePattern, sampler_WavePattern, input.waveUV.xy).rg;
                half2 detail = SAMPLE_TEXTURE2D(_WavePattern, sampler_WavePattern, input.waveUV.zw).rg;
                half breakup = broad.g * 0.64h + detail.g * 0.36h;
                half bank = input.waterMask.r * 2.0h;
                half depthMetres = input.waterMask.a * 6.0h;
                half shallowBank = 1.0h - smoothstep(0.08h, 1.65h, bank);
                half depthFade = smoothstep(0.06h, _DeepAt, depthMetres);
                half3 water = lerp(_ShallowColor.rgb, _DeepColor.rgb, depthFade * (1.0h - shallowBank * 0.38h));

                half riverMix = 1.0h - input.waterMask.b;
                half3 river = lerp(_RiverDeepColor.rgb, _RiverBankColor.rgb, shallowBank);
                water = lerp(water, river, riverMix);
                water = lerp(water, _SeaColor.rgb, input.waterMask.g * _SeaInfluence * 0.86h);
                water *= lerp(0.92h, 1.07h, breakup);

                half curves = broad.r * 0.58h + detail.r * 0.42h;
                half sparkle = curves * lerp(0.38h, 1.0h, broad.g) * _RippleStrength * input.viewEffects.y;
                water = lerp(water, _RippleColor.rgb, sparkle * lerp(1.0h, 0.65h, riverMix));

                // Sunlight patterns on the bottom where the water is shallow.
                half shallow = (1.0h - smoothstep(0.1h, _CausticDepth, depthMetres)) * input.viewEffects.y;
                half caustic = 0.0h;
                [branch] if (shallow > 0.01h)
                    caustic = NPWaterCausticsLayered(input.positionWS.xz, broad.gr, _CausticSize, _Time.y * _CausticSpeed) * shallow;

                half3 normal = NPWaterNormal(broad, detail, 0.45h);
                half4 light = NPWaterLight(normal, input.positionWS);
                water = lerp(water, _SkyColor.rgb, saturate(light.a * _Reflection + 0.05h * _Reflection));

                half width = max(0.04h, _RimWidth + (breakup - 0.50h) * 0.24h);
                half rim = (1.0h - smoothstep(width * 0.24h, width, bank))
                    * smoothstep(0.33h, 0.69h, breakup) * _RimStrength;
                rim *= (1.0h - riverMix) * input.viewEffects.y;
                half rings = NPWaterRings(input.positionWS.xz, _Time.y) * _RingStrength * input.viewEffects.y;
                half foam = saturate(rim + rings);

                half sunUp = saturate(_MainLightPosition.y * 4.0h);
                half twinkle = NPWaterSparkle(broad, detail) * _Sparkle * input.viewEffects.y * sunUp;
                half3 shine = light.rgb * _Glint + _MainLightColor.rgb * twinkle;
                half3 daylight = input.daylightAndFog.rgb;
                water = NPWaterSaturate(water, 1.12h) * daylight;

                // Premultiplied: the water covers the bottom by alpha; caustics, ripples and glints add light.
                half clear = smoothstep(0.0h, _ClearDepth, depthMetres);
                half alpha = lerp(_ShoreAlpha, 1.0h, clear * clear);
                alpha = saturate(alpha + light.a * 0.12h + sparkle * 0.3h);
                half3 color = water * alpha + shine
                    + _CausticColor.rgb * daylight * (caustic * _CausticStrength * (1.0h - alpha * 0.6h));
                color = lerp(color, _RimColor.rgb * daylight, rim);
                color = lerp(color, half3(0.95h, 1.0h, 1.0h) * daylight, rings);
                alpha = lerp(alpha, 1.0h, foam);
#if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                if (IsFogEnabled())
                {
                    half fogKeep = lerp(1.0h, ComputeFogIntensity(input.daylightAndFog.a), _FogAmount);
                    color = color * fogKeep + unity_FogColor.rgb * alpha * (1.0h - fogKeep);
                }
#endif
                return half4(color, alpha);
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
            #pragma target 2.0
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
