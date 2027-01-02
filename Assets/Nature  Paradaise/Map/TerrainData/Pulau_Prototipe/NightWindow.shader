// Lamplight behind window panes: laid over the same faces, only where the picture shows glass.
Shader "Nature Paradise/World/Night Window"
{
    Properties
    {
        _BaseMap("Picture", 2D) = "white" {}
        _Hue("Hue of the glass from, to, least saturation, least brightness", Vector) = (.5, .64, .12, .15)
        _All("All of it", Float) = 0
        _Warm("Light", Color) = (1, .66, .27, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-20" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Back Offset -1, -1
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial) float4 _BaseMap_ST; float4 _Hue; half4 _Warm; float _All; CBUFFER_END
            float _NP_GlowNight;
            struct A { float3 at : POSITION; float2 uv : TEXCOORD0; };
            struct P { float4 at : SV_POSITION; float2 uv : TEXCOORD0; };
            P V(A i) { P o; o.at = _NP_GlowNight < .002 ? float4(2, 2, 2, 1) : TransformObjectToHClip(i.at); o.uv = i.uv; return o; }
            half4 F(P i) : SV_Target
            {
                half3 c = LinearToSRGB(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb); half top = max(c.r, max(c.g, c.b)), low = min(c.r, min(c.g, c.b)), d = max(top - low, .0001h);
                half hue = c.r >= top ? frac((c.g - c.b) / d / 6.0h + 1.0h) : c.g >= top ? (2.0h + (c.b - c.r) / d) / 6.0h : (4.0h + (c.r - c.g) / d) / 6.0h;
                half glass = smoothstep(_Hue.x - .02h, _Hue.x + .02h, hue) * (1.0h - smoothstep(_Hue.y - .02h, _Hue.y + .02h, hue)) * smoothstep(_Hue.z - .05h, _Hue.z + .05h, d / max(top, .001h)) * smoothstep(_Hue.w - .05h, _Hue.w + .05h, top);
                glass = max(glass, _All);
                return half4(_Warm.rgb * (.72h + .55h * top), glass * _NP_GlowNight * .92h);
            }
            ENDHLSL
        }
    }
}
