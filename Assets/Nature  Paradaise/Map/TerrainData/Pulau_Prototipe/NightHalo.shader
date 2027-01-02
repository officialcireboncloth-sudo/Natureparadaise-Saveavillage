// Soft light round lamps and fires. uv = place in the disc (-1..1); uv2.x = size of a disc that turns to the camera, 0 for light lying on the ground; uv2.y = flicker.
Shader "Nature Paradise/World/Night Halo"
{
    Properties { _Strength("Strength", Float) = 1 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+20" }
        Pass
        {
            Blend One One ZWrite Off Cull Off Offset -2, -2
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) float _Strength; CBUFFER_END
            float _NP_GlowNight;
            struct A { float3 at : POSITION; float2 uv : TEXCOORD0; float2 kind : TEXCOORD1; half4 color : COLOR; };
            struct P { float4 at : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            P V(A i)
            {
                P o; float3 p = TransformObjectToWorld(i.at);
                float beat = 1.0 - i.kind.y * (.16 + .1 * sin(_Time.y * 9.0 + p.x * 3.0) + .06 * sin(_Time.y * 23.0 + p.z));
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz, back = UNITY_MATRIX_V[2].xyz;
                p += (right * i.uv.x + up * i.uv.y) * i.kind.x * beat + back * (i.kind.x > 0.0 ? .35 : 0.0);
                o.at = _NP_GlowNight < .002 ? float4(2, 2, 2, 1) : TransformWorldToHClip(p);
                o.uv = i.uv; o.color = half4(i.color.rgb * (i.color.a * beat * _NP_GlowNight * _Strength), 1); return o;
            }
            half4 F(P i) : SV_Target { half r = saturate(1.0h - dot(i.uv, i.uv)); return half4(i.color.rgb * r * r, 0); }
            ENDHLSL
        }
    }
}
