// Everything that glows for a moment while hunting: flashes, sparks, trails, the line of the shot. Unlit, tinted by the vertex.
Shader "Nature Paradise/Effect/Hunt"
{
    Properties
    {
        _MainTex("Shape", 2D) = "white" {}
        _Glow("Glow (0 = paint, 1 = light)", Range(0,1)) = 0.35
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest("Depth Test", Float) = 4
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+400" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off ZTest [_ZTest] Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half _Glow;
            CBUFFER_END
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float3 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float3 uv : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = float3(TRANSFORM_TEX(v.uv.xy, _MainTex), v.uv.z); // z = 1: paint, whatever _Glow says
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.xy) * i.color;
                return half4(c.rgb * c.a, c.a * (1.0h - _Glow * (1.0h - (half)i.uv.z)));
            }
            ENDHLSL
        }
    }
}
