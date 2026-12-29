Shader "Nature Paradise/Weather/Ambient Mote"
{
    // Soft glowing dot for pollen by day and fireflies by night. Partly additive (premultiplied blend), so a
    // firefly brightens the dark ground while pollen stays a gentle cream speck. One pass, no textures.
    Properties { _Glow("Additive share", Range(0,1)) = 0.6 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+15" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Glow;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS:SV_POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz); o.color = input.color; o.uv = input.uv;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                half r = length(i.uv * 2 - 1);
                half core = 1 - smoothstep(0.0h, 0.32h, r);
                half halo = (1 - smoothstep(0.1h, 1.0h, r)) * 0.45h;
                half shape = saturate(core + halo) * i.color.a;
                clip(shape - 0.002h);
                // rgb premultiplied; alpha lowered by the additive share so the dot also adds light.
                return half4(i.color.rgb * shape, shape * (1 - _Glow * (1 - core)));
            }
            ENDHLSL
        }
    }
}
