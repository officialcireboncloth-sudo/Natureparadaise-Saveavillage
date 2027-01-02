// The water of a fountain in one pass: pools with rings that run outwards, and falling sheets and jets that stream.
// uv0 = metres (pool: x, z from the middle; stream: across, down). uv1.x = height above the nozzle, uv1.y = phase: jets rise and sink.
// Colour: r 0 = pool, 1 = stream; g = foam; b = how far from the middle the water falls into the pool (x 4 m); a = opacity.
Shader "Nature Paradise/Fountain Water"
{
    Properties
    {
        _Deep ("Dalam", Color) = (0.16, 0.60, 0.70, 0.94)
        _Shallow ("Dangkal", Color) = (0.42, 0.84, 0.85, 0.88)
        _Foam ("Busa", Color) = (0.96, 1.0, 1.0, 1.0)
        _Speed ("Laju", Float) = 2.4
        _Pulse ("Naik turun", Float) = 0.16
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-25" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Fountain"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Deep;
                half4 _Shallow;
                half4 _Foam;
                float _Speed;
                float _Pulse;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; float2 lift : TEXCOORD1; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; half3 light : TEXCOORD1; half fog : TEXCOORD2; };

            float Hash(float2 p) { p = frac(p * float2(0.1031, 0.1137)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x * 97.0); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings o; float3 p = input.positionOS;
                p.y += input.lift.x * _Pulse * sin(_Time.y * 1.5 + input.lift.y);
                o.positionCS = TransformWorldToHClip(TransformObjectToWorld(p)); o.uv = input.uv; o.color = input.color;
                Light sun = GetMainLight(); o.light = saturate(sun.color * 0.62 + SampleSH(half3(0, 1, 0)) * 0.8); o.fog = ComputeFogFactor(o.positionCS.z); return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _Time.y; float2 uv = input.uv; half3 color; half alpha = input.color.a; half foam = input.color.g;
                if (input.color.r < 0.5)
                {
                    float r = length(uv), fall = input.color.b * 4.0, away = abs(r - fall), n = Noise(uv * 1.7 + t * 0.2);
                    // Rings run away from where the water falls in; between them a slow net of light.
                    half ring = smoothstep(0.80, 0.97, sin((away + n * 0.22) * 15.0 - t * 4.2)) * exp(-away * 1.7) * 0.75;
                    half net = smoothstep(0.085, 0.015, abs(Noise(uv * 2.3 + t * 0.28) - Noise(uv.yx * 2.3 - t * 0.24 + 9.0))) * 0.34;
                    half churn = Noise(uv * 7.0 + float2(t * 0.8, -t * 0.6)) * 0.6 + Noise(uv * 13.0 - t) * 0.4;
                    half white = saturate(ring + net + smoothstep(0.62 - foam * 0.5, 0.80 - foam * 0.4, churn) * foam);
                    half4 body = lerp(_Deep, _Shallow, saturate(n * 0.45 + foam * 0.5 + 0.12)); color = lerp(body.rgb, _Foam.rgb, white); alpha *= lerp(body.a, 1.0, white);
                }
                else
                {
                    float across = uv.x * 9.0, down = uv.y;
                    half a = Noise(float2(across, down * 1.5 - t * _Speed * 1.6)), b = Noise(float2(across * 2.1 + 5.0, down * 3.2 - t * _Speed * 3.0));
                    half white = saturate(smoothstep(0.38, 0.72, a * 0.6 + b * 0.4) * 0.85 + foam);
                    color = lerp(_Shallow.rgb, _Foam.rgb, white); alpha *= saturate(0.5 + white * 0.5);
                }
                return half4(MixFog(color * input.light, input.fog), alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
