// A fish seen through the water: its own texture, lit softly, tinted toward the water colour and see-through.
// Drawn after the water (which writes depth), with the fish placed just at the surface and flattened, so it reads
// as a fish swimming under the surface on top-down water that is otherwise opaque.
Shader "Nature Paradise/Submerged Fish"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        _WaterColor ("Water Tint", Color) = (0.12, 0.42, 0.5, 1)
        _Tint ("Tint Amount", Range(0, 1)) = 0.35
        _Alpha ("Opacity", Range(0, 1)) = 0.72
        _Unlit ("Unlit (shadow)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-40" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _WaterColor;
                half _Tint;
                half _Alpha;
                half _Unlit;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half3 normalWS : TEXCOORD1; half fog : TEXCOORD2; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.normalWS = (half3)TransformObjectToWorldNormal(input.normalOS);
                output.fog = (half)ComputeFogFactor(position.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                Light light = GetMainLight();
                half lambert = saturate(dot(normalize(input.normalWS), (half3)light.direction)) * 0.55h + 0.45h;
                half3 colour = lerp(albedo.rgb * light.color * lambert, albedo.rgb, _Unlit);
                colour = lerp(colour, _WaterColor.rgb * max(light.color, 0.25h), _Tint);
                colour = MixFog(colour, input.fog);
                return half4(colour, _Alpha * albedo.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
