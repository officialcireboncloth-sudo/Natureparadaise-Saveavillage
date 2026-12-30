Shader "Nature Paradise/World/Morning Life"
{
    // Falling leaves and butterflies in one small mesh (see MorningLife). 
    // uv.z: 0 = petal (drawn from the UV), 1..3 = butterfly wing (u runs from the body to the wing tip), 4 = leaf; those are
    // the four pictures of the texture.
    Properties { _Pictures("Sayap dan daun", 2D) = "white" {} }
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
            TEXTURE2D(_Pictures); SAMPLER(sampler_Pictures);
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
                    float cell = floor(i.uv.z - 0.5);
                    float2 at = (float2(fmod(cell, 2.0), cell < 1.5 ? 1.0 : 0.0) + clamp(uv, 0.01, 0.99)) * 0.5;
                    half4 picture = SAMPLE_TEXTURE2D(_Pictures, sampler_Pictures, at);
                    clip(picture.a - 0.4);
                    color *= picture.rgb * (cell > 2.5 ? 2.2h : 1.15h);
                }
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
