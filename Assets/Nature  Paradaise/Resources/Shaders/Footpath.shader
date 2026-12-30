// The dirt of the island's roads laid over the rock of the waterfall cliffs, where the terrain cannot be painted. Same picture
// and light as the terrain layer; the vertex alpha and a little noise fray the edges.
Shader "Nature Paradise/World/Footpath"
{
    Properties
    {
        [MainTexture] _MainTex("Tanah", 2D) = "white" {}
        _Tint("Warna", Vector) = (1,1,1,1)
        _Tile("Ukuran gambar (m)", Float) = 5
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+60" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -2, -2
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Tint;
                float _Tile;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; half4 color:COLOR; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half3 normal:TEXCOORD1; half2 edgeFog:TEXCOORD2; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normal = TransformObjectToWorldNormal(v.normalOS);
                o.edgeFog = half2(v.color.a, ComputeFogFactor(o.positionCS.z));
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                half3 dirt = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.positionWS.xz / _Tile).rgb * _Tint.rgb;
                half uneven = sin(i.positionWS.x * 2.3 + sin(i.positionWS.z * 1.7)) * sin(i.positionWS.z * 2.9 + 1.3) * 0.13;
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS), i.positionWS, half4(1, 1, 1, 1));
                half3 n = normalize(i.normal);
                half3 light = SampleSH(n) + sun.color * (saturate(dot(n, sun.direction)) * sun.shadowAttenuation);
                return half4(MixFog(dirt * light, i.edgeFog.y), smoothstep(0.25, 0.75, i.edgeFog.x + uneven * (1.0 - i.edgeFog.x) * 2.0));
            }
            ENDHLSL
        }
    }
}
