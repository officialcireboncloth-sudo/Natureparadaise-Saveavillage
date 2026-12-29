Shader "Nature Paradise/World/Morning Life"
{
    // Falling leaves and butterflies in one small mesh (see MorningLife). The shapes are drawn from the UV, no textures.
    // uv.z: 0 = leaf, 1 = butterfly wing (u runs from the body to the wing tip).
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Attributes { float4 positionOS:POSITION; half4 color:COLOR; float3 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; half4 color:COLOR; float3 uv:TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                // Soft daylight from above: thin wings and leaves glow from both sides.
                Light sun = GetMainLight();
                half3 light = SampleSH(half3(0, 1, 0)) + sun.color * (0.35h + 0.4h * saturate(sun.direction.y));
                // Mesh colours arrive as sRGB values: without this they look washed out.
                o.color = half4(SRGBToLinear(input.color.rgb) * light, input.color.a);
                o.uv = input.uv;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float2 uv = i.uv.xy;
                half3 color = i.color.rgb;
                if (i.uv.z < 0.5)
                {
                    float across = abs(uv.y - 0.5), width = 0.34 * pow(saturate(sin(uv.x * 3.14159)), 0.75);
                    clip(width - across);
                    color *= across < 0.035 ? 0.72h : 1.0h - 0.25h * (half)(across / 0.34);
                }
                else
                {
                    float upper = length((uv - float2(0.52, 0.66)) / float2(0.52, 0.33)), lower = length((uv - float2(0.36, 0.27)) / float2(0.36, 0.26));
                    float edge = min(upper, lower);
                    clip(1.0 - edge);
                    color = edge > 0.78 ? color * 0.16h : color;
                    if (length(uv - float2(0.74, 0.7)) < 0.075) color = half3(1, 1, 1) * max(max(i.color.r, i.color.g), i.color.b);
                }
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
