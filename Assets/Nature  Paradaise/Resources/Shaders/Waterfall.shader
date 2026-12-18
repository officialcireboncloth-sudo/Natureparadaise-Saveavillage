// Falling water, its foam pool and mist for the river sources. One cheap pass, no textures: streaks and foam
// come from value noise. _Mode 0 = curtain (uv.y 0 at the lip, 1 at the pool), 1 = foam disc (uv centred at
// .5,.5), 2 = mist puff (soft round sprite). Vertex colour alpha fades edges. Lit only by the main light colour
// and the sky, so it follows day and night like the rest of the water.
Shader "Nature Paradise/Waterfall"
{
    Properties
    {
        _Color ("Air", Color) = (0.55, 0.78, 0.86, 0.82)
        _FoamColor ("Busa", Color) = (0.97, 0.99, 1.0, 1.0)
        _Speed ("Laju Jatuh", Float) = 1.6
        _Length ("Panjang (m)", Float) = 6
        _Width ("Lebar (m)", Float) = 3
        [Enum(Curtain,0,Foam,1,Mist,2)] _Mode ("Bentuk", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-30" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Waterfall"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _FoamColor;
                float _Speed;
                float _Length;
                float _Width;
                float _Mode;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                half3 light : TEXCOORD1;
                half fog : TEXCOORD2;
            };

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(world);
                output.uv = input.uv;
                output.color = input.color;
                Light mainLight = GetMainLight();
                output.light = saturate(mainLight.color * 0.65 + SampleSH(half3(0, 1, 0)) * 0.8);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _Time.y;
                float2 uv = input.uv;
                half3 color;
                half alpha;
                if (_Mode < 0.5)
                {
                    // Long streaks racing down, broken up by a slower second layer; white water near the pool.
                    float across = uv.x * _Width * 3.5;
                    float down = uv.y * _Length;
                    float streak = Noise(float2(across, down * 0.35 - t * _Speed * 0.9));
                    float breakup = Noise(float2(across * 2.3 + 7.0, down * 0.8 - t * _Speed * 1.4));
                    float white = saturate(streak * 0.7 + breakup * 0.5 - 0.35) + smoothstep(0.72, 1.0, uv.y) * 0.8 + smoothstep(0.12, 0.0, uv.y) * 0.35;
                    color = lerp(_Color.rgb, _FoamColor.rgb, saturate(white));
                    float edge = smoothstep(0.0, 0.12, uv.x) * smoothstep(1.0, 0.88, uv.x);
                    alpha = saturate(_Color.a * (0.65 + streak * 0.45) + white * 0.3) * edge;
                }
                else if (_Mode < 1.5)
                {
                    // Churning foam ring around the plunge point.
                    float2 c = uv - 0.5;
                    float r = length(c) * 2.0;
                    float ang = atan2(c.y, c.x);
                    float churn = Noise(float2(ang * 3.0 + t * 0.6, r * 6.0 - t * 1.8)) * 0.6 + Noise(float2(ang * 7.0 - t, r * 12.0)) * 0.4;
                    float foam = saturate(churn * 1.4 - r * 0.9);
                    color = _FoamColor.rgb;
                    alpha = foam * smoothstep(1.0, 0.55, r) * 0.95;
                }
                else
                {
                    // Mist puff.
                    float r = length(uv - 0.5) * 2.0;
                    color = _FoamColor.rgb;
                    alpha = smoothstep(1.0, 0.0, r) * 0.35;
                }
                color *= input.light;
                color = MixFog(color, input.fog);
                return half4(color, alpha * input.color.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
