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
        [Normal] [NoScaleOffset] _WaveNormal ("Normal Arus", 2D) = "bump" {}
        [NoScaleOffset] _SkyReflectionMap ("Panorama Pantulan Langit", 2D) = "white" {}
        [NoScaleOffset] _CausticMap ("Pola Caustic (B)", 2D) = "black" {}
        _ReflectionTint ("Tint Pantulan", Color) = (0.88, 0.96, 1, 1)
        _NormalStrength ("Kekuatan Normal", Range(0, 2)) = 0.42
        _SkyReflectionStrength ("Pantulan Langit", Range(0, 1)) = 0.41
        _Roughness ("Roughness Permukaan", Range(0.06, 1)) = 0.42
        _SpecularStrength ("Kekuatan Specular", Range(0, 1)) = 0.12
        _ShallowOpacity ("Opasitas Dangkal", Range(0, 1)) = 0.42
        _ClarityDepth ("Kejernihan (m)", Range(0.1, 6)) = 1.15
        _RefractionStrength ("Pembiasan PC", Range(0, 1)) = 0.33
        _CausticStrength ("Kekuatan Caustic Dangkal", Range(0, 0.5)) = 0.14
        _CausticSize ("Ukuran Pola Caustic (m)", Range(2, 16)) = 5.5
        _CausticMaxDepth ("Batas Kedalaman Caustic (m)", Range(0.4, 4)) = 1.7
        _ChannelDepth ("Perkiraan Kedalaman Alur (m)", Range(0.2, 4)) = 1.15
        [HideInInspector] _UseBakedDepth ("Gunakan Kedalaman Mesh", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent-80"
        }

        Pass
        {
            Name "RiverForward"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Back
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex RiverVertex
            #pragma fragment RiverFragment
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_FlowPattern);
            SAMPLER(sampler_FlowPattern);

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _ShallowColor;
                half4 _RippleColor;
                half4 _FoamColor;
                half4 _ReflectionTint;
                float _FlowSpeed;
                float _TileWidth;
                float _TileLength;
                float _CausticSize;
                half _RippleStrength;
                half _FoamWidth;
                half _FoamStrength;
                half _NormalStrength;
                half _SkyReflectionStrength;
                half _Roughness;
                half _SpecularStrength;
                half _ShallowOpacity;
                half _ClarityDepth;
                half _RefractionStrength;
                half _CausticStrength;
                half _CausticMaxDepth;
                half _ChannelDepth;
                half _UseBakedDepth;
            CBUFFER_END

            #include "InlandWaterLighting.hlsl"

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
                half4 riverMask : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half fog : TEXCOORD3;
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

                // RGB stores distance to bank (0-2 m), confluence, and outlet fade.
                // Pulau C also carries the actual water depth (0-6 m) in alpha.
                output.riverMask = input.riverMask;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 RiverFragment(Varyings input) : SV_Target
            {
                half2 ripples = SAMPLE_TEXTURE2D(_FlowPattern, sampler_FlowPattern, input.rippleUV.xy).rg;
                half2 detail = SAMPLE_TEXTURE2D(_FlowPattern, sampler_FlowPattern, input.rippleUV.zw).rg;

                half bankMetres = input.riverMask.r * 2.0h;
                half junction = input.riverMask.g;
                half channelFade = input.riverMask.b;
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

                // Keep the normals aligned to the same downstream UVs as the moving streaks.
                float2 uvDx = ddx(input.rippleUV.xy);
                float2 uvDy = ddy(input.rippleUV.xy);
                float2 worldDx = ddx(input.positionWS.xz);
                float2 worldDy = ddy(input.positionWS.xz);
                float handedness = sign(uvDx.x * uvDy.y - uvDx.y * uvDy.x);
                half2 across = SafeNormalize(float3((worldDx * uvDy.y - worldDy * uvDx.y) * handedness, 0.0)).xy;
                half2 downstream = SafeNormalize(float3((worldDy * uvDx.x - worldDx * uvDy.x) * handedness, 0.0)).xy;
                half2 normal = InlandWaterNormal(input.rippleUV.xy) * 0.68h
                    + InlandWaterNormal(input.rippleUV.zw) * 0.32h;
                half2 slope = (normal.x * across + normal.y * downstream) * _NormalStrength
                    * lerp(0.45h, 1.0h, channelFade);
                half estimatedDepth = lerp(0.05h, _ChannelDepth, 1.0h - shallow);
                half depth = lerp(estimatedDepth, input.riverMask.a * 6.0h, _UseBakedDepth);
                half opacity = InlandWaterOpacity(depth, _ShallowOpacity, _ClarityDepth);
                return ShadeInlandWater(input.positionCS, input.positionWS, slope, depth,
                    half4(water, opacity), half4(_FoamColor.rgb, foam), input.fog);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
