Shader "Nature Paradise/World/Stylized River Mobile"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _FlowPattern ("Ripples (R) and Foam Breakup (G)", 2D) = "black" {}
        [MainColor] _DeepColor ("Channel Color", Color) = (0.18, 0.49, 0.60, 1)
        _ShallowColor ("Bank Color", Color) = (0.35, 0.71, 0.72, 1)
        _RippleColor ("Ripple Color", Color) = (0.72, 0.95, 0.94, 1)
        _FoamColor ("Foam Color", Color) = (0.84, 0.96, 0.90, 1)
        _FlowSpeed ("Flow Speed (m/s)", Range(0, 5)) = 1.45
        _TileWidth ("Pattern Width (m)", Range(1, 14)) = 5.5
        _TileLength ("Pattern Length (m)", Range(3, 32)) = 12
        _RippleStrength ("Ripple Strength", Range(0, 1)) = 0.56
        _FoamWidth ("Foam Width (m)", Range(0.06, 0.85)) = 0.23
        _FoamStrength ("Foam Strength", Range(0, 1)) = 0.67
        [Header(Air Bening)]
        _ShoreAlpha ("Kebeningan di Tepi (0 = bening)", Range(0, 1)) = 0.15
        _ChannelAlpha ("Kebeningan di Tengah (1 = pekat)", Range(0, 1)) = 0.5
        _ClearDepth ("Bening Sampai Jarak dari Tepi (m)", Range(0.2, 3)) = 2.0
        _Absorption ("Serapan Warna per Meter (RGB)", Vector) = (1.4, 0.35, 0.3, 0)
        [Header(Pola Cahaya di Dasar)]
        _CausticColor ("Warna Pola Cahaya", Color) = (0.92, 1, 0.97, 1)
        _CausticStrength ("Kekuatan Pola Cahaya", Range(0, 1)) = 0.2
        _CausticSize ("Ukuran Pola Cahaya (m)", Range(0.5, 6)) = 1.4
        _CausticSpeed ("Laju Pola Cahaya", Range(0, 3)) = 1.2
        [Header(Kilau)]
        _SkyColor ("Pantulan Langit", Color) = (0.70, 0.88, 0.98, 1)
        _Reflection ("Kekuatan Pantulan", Range(0, 1)) = 0.25
        _Glint ("Kilau Matahari", Range(0, 2)) = 0.8
        _Sparkle ("Kerlip", Range(0, 1)) = 0.5
        _RingStrength ("Riak Pemain", Range(0, 1)) = 0.7
        _FogAmount ("Pengaruh Kabut Cuaca", Range(0, 1)) = 0.3
        [HideInInspector] _ShoreMap ("Peta Pantai Laut", 2D) = "black" {}
        [HideInInspector] _ShoreMapRect ("Asal XZ dan Skala Peta Pantai", Vector) = (0, 0, 1, 1)
        [HideInInspector] _ShoreMapRange ("Rentang Peta Pantai", Vector) = (12, 36, 0, 40)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent-65"
        }

        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_FlowPattern);
            SAMPLER(sampler_FlowPattern);

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _ShallowColor;
                half4 _RippleColor;
                half4 _FoamColor;
                float _FlowSpeed;
                float _TileWidth;
                float _TileLength;
                half _RippleStrength;
                half _FoamWidth;
                half _FoamStrength;
                half4 _CausticColor;
                half4 _SkyColor;
                half _ShoreAlpha;
                half _ClearDepth;
                half _CausticStrength;
                float _CausticSize;
                float _CausticSpeed;
                half _Reflection;
                half _Glint;
                half _Sparkle;
                half _RingStrength;
                half _FogAmount;
                half _ChannelAlpha;
                half4 _Absorption;
                float4 _ShoreMapRect;
                float4 _ShoreMapRange;
        CBUFFER_END

        TEXTURE2D(_ShoreMap);
        SAMPLER(sampler_ShoreMap);

        // 0 upstream, 1 where the river has reached the sea. The sea runs a few metres up each river mouth
        // (see the ocean shader), so the river fades out there instead of ending in an edge.
        half RiverMouth(float3 positionWS)
        {
            float2 uv = (positionWS.xz - _ShoreMapRect.xy) * _ShoreMapRect.zw;
            // Blue: 1 where the river meets the open sea, 0 from about 12 m upstream (measured along the river).
            half mouth = SAMPLE_TEXTURE2D_LOD(_ShoreMap, sampler_ShoreMap, saturate(uv), 0).b;
            return smoothstep(0.35h, 0.85h, mouth);
        }
        ENDHLSL

        Pass
        {
            // Drawn first: tints the riverbed seen through the water, soaking up red with depth so the bed
            // turns aqua-green instead of grey.
            Name "RiverBedTint"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Back
            Blend DstColor Zero
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex TintVertex
            #pragma fragment TintFragment

            struct TintAttributes { float3 positionOS : POSITION; half4 riverMask : COLOR; };
            struct TintVaryings { float4 positionCS : SV_POSITION; half bank : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            TintVaryings TintVertex(TintAttributes input)
            {
                TintVaryings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.bank = input.riverMask.r * 2.0h;
                return output;
            }

            half4 TintFragment(TintVaryings input) : SV_Target
            {
                // No depth is stored for rivers: estimate it from the distance to the bank (0-2 m).
                half depth = 0.12h + input.bank * 0.45h;
                // At the mouth the sea's own seabed tint takes over.
                return half4(lerp(exp(-_Absorption.rgb * depth), 1.0h, RiverMouth(input.positionWS)), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "RiverForward"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Back
            // Clear water: the riverbed shows through everywhere, most near the banks. Premultiplied alpha.
            // No depth write: where the river fades into the sea the ocean must still draw beneath it.
            Blend One OneMinusSrcAlpha
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex RiverVertex
            #pragma fragment RiverFragment
            #pragma multi_compile_fog

            #include "WaterCommon.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 riverUV : TEXCOORD1;
                half4 riverMask : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 rippleUV : TEXCOORD0;
                half4 masksAndFog : TEXCOORD1;
                half3 daylight : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
            };

            Varyings RiverVertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);

                // UV1 is in metres across and downstream. Repeating the time
                // offsets keeps long play sessions within a small phase range.
                float2 uv = input.riverUV / float2(_TileWidth, _TileLength);
                float phase = _Time.y * _FlowSpeed / _TileLength;
                output.rippleUV.xy = uv - float2(0.0, frac(phase));
                output.rippleUV.zw = uv * float2(0.78, 0.62) + float2(0.31, 0.53 - frac(phase * 0.37));

                // Vertex color stores bank distance (0-2 m), the confluence,
                // and the outlet fade. Shade once per vertex for the day cycle.
                output.masksAndFog = half4(input.riverMask.rgb, ComputeFogFactor(output.positionCS.z));
                output.daylight = NPWaterDaylight(0.38h);
                return output;
            }

            half4 RiverFragment(Varyings input) : SV_Target
            {
                half2 ripples = SAMPLE_TEXTURE2D(_FlowPattern, sampler_FlowPattern, input.rippleUV.xy).rg;
                half2 detail = SAMPLE_TEXTURE2D(_FlowPattern, sampler_FlowPattern, input.rippleUV.zw).rg;

                half bankMetres = input.masksAndFog.x * 2.0h;
                half junction = input.masksAndFog.y;
                half channelFade = input.masksAndFog.z;
                half shallow = 1.0h - smoothstep(0.08h, 1.65h, bankMetres);
                half3 water = lerp(_DeepColor.rgb, _ShallowColor.rgb, shallow);
                water *= 0.91h + 0.16h * detail.g;

                half streak = max(smoothstep(0.13h, 0.76h, ripples.r), detail.r * 0.37h);
                streak *= _RippleStrength * lerp(1.0h, 0.52h, junction) * lerp(0.48h, 1.0h, channelFade);
                water = lerp(water, _RippleColor.rgb, streak);

                half breakUp = 0.66h * ripples.g + 0.34h * detail.g;
                half crest = max(0.02h, _FoamWidth + (breakUp - 0.49h) * 0.20h);
                half foam = (1.0h - smoothstep(crest * 0.38h, crest + 0.12h, bankMetres))
                    * smoothstep(0.21h, 0.68h, breakUp)
                    * _FoamStrength * channelFade;

                // Sunlight patterns near the banks, where the riverbed shows through.
                half nearBank = 1.0h - smoothstep(0.1h, _ClearDepth + 0.6h, bankMetres);
                half caustic = 0.0h;
                [branch] if (nearBank > 0.01h)
                    caustic = NPWaterCausticsLayered(input.positionWS.xz, half2(detail.g, ripples.g), _CausticSize,
                        _Time.y * _CausticSpeed) * nearBank * channelFade;

                half3 normal = NPWaterNormal(ripples, detail, 0.5h);
                half4 light = NPWaterLight(normal, input.positionWS);
                water = lerp(water, _SkyColor.rgb, saturate(light.a * _Reflection + 0.05h * _Reflection));

                half rings = NPWaterRings(input.positionWS.xz, _Time.y) * _RingStrength;
                foam = saturate(foam + rings);

                half sunUp = saturate(_MainLightPosition.y * 4.0h);
                half twinkle = NPWaterSparkle(ripples, detail) * _Sparkle * sunUp;
                half3 shine = light.rgb * _Glint + _MainLightColor.rgb * twinkle;
                water = NPWaterSaturate(water, 1.12h) * input.daylight;

                // Premultiplied: the water covers the bed by alpha; streaks, caustics and glints add light on top.
                half alpha = lerp(_ShoreAlpha, _ChannelAlpha, smoothstep(0.0h, _ClearDepth, bankMetres));
                alpha = saturate(alpha + light.a * 0.12h + streak * 0.35h);
                half3 color = water * alpha + shine
                    + _CausticColor.rgb * input.daylight * (caustic * _CausticStrength * (1.0h - alpha * 0.6h));
                color = lerp(color, _FoamColor.rgb * input.daylight, foam);
                alpha = lerp(alpha, 1.0h, foam);
                // Where the sea has come up the river mouth, the river dissolves into it instead of ending in an edge.
                half keep = 1.0h - RiverMouth(input.positionWS);
                color *= keep;
                alpha *= keep;
#if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                if (IsFogEnabled())
                {
                    half fogKeep = lerp(1.0h, ComputeFogIntensity(input.masksAndFog.w), _FogAmount);
                    color = color * fogKeep + unity_FogColor.rgb * alpha * (1.0h - fogKeep);
                }
#endif
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
