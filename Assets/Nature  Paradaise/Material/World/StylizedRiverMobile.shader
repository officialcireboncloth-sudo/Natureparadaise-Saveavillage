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
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry+10"
        }

        Pass
        {
            Name "RiverForward"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 2.0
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
                float _FlowSpeed;
                float _TileWidth;
                float _TileLength;
                half _RippleStrength;
                half _FoamWidth;
                half _FoamStrength;
            CBUFFER_END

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
            };

            Varyings RiverVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);

                // UV1 is in metres across and downstream. Repeating the time
                // offsets keeps long play sessions within a small phase range.
                float2 uv = input.riverUV / float2(_TileWidth, _TileLength);
                float phase = _Time.y * _FlowSpeed / _TileLength;
                output.rippleUV.xy = uv - float2(0.0, frac(phase));
                output.rippleUV.zw = uv * float2(0.78, 0.62) + float2(0.31, 0.53 - frac(phase * 0.37));

                // Vertex color stores bank distance (0-2 m), the confluence,
                // and the outlet fade. Shade once per vertex for the day cycle.
                output.masksAndFog = half4(input.riverMask.rgb, ComputeFogFactor(output.positionCS.z));
                output.daylight = 0.23h + 0.77h * saturate(_MainLightColor.rgb);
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
                water = lerp(water, _FoamColor.rgb, foam);
                return half4(MixFog(water * input.daylight, input.masksAndFog.w), 1.0h);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
