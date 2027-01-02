// The island's own trees: colours in the vertices, soft round light over the crown, leaves that stir in the wind (vertex alpha).
Shader "Nature Paradise/World/Island Tree"
{
    Properties
    {
        _Shade("Warna bayangan", Color) = (.56,.66,.74,1)
        _Sun("Warna kena matahari", Color) = (1.14,1.08,.94,1)
        _Sway("Ayunan (meter)", Range(0,.4)) = .1
        _Deep("Tint gelap", Color) = (0,0,0,0)
        _Light("Tint terang", Color) = (0,0,0,0)
        [HideInInspector] _NP_Veil("Terlihat saat menutupi pemain (TreeVeil)", Range(0,1)) = 1
        [HideInInspector] _NPSrc("", Float) = 1
        [HideInInspector] _NPDst("", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Shade, _Sun, _Deep, _Light;
            half _Sway, _NP_Veil;
        CBUFFER_END
        float4 _NP_StormWind, _NP_SeasonTerrainTint;
        float _NP_SeasonSnowAmount;
        float3 _LightDirection;
        struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; half4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Varyings { float4 positionCS:SV_POSITION; half4 color:TEXCOORD1; float3 positionWS:TEXCOORD2; half3 normalWS:TEXCOORD3; };
        float3 Moved(Attributes v)
        {
            float3 world = TransformObjectToWorld(v.positionOS.xyz), foot = GetObjectToWorldMatrix()._m03_m13_m23;
            float gust = sin(dot(foot.xz, float2(.21, .13)) - _Time.y * .9) * .5 + .5, own = _Time.y * 2.1 + dot(world, float3(1.9, 1.3, 2.3));
            float2 lean = float2(.86, .5) * gust * .9 + float2(sin(own), cos(own * .83)) * (.14 + .2 * gust) + _NP_StormWind.xz * _NP_StormWind.w * 1.4;
            float a = v.color.a * v.color.a * _Sway;
            return world + float3(lean.x, sin(own * .7) * .12, lean.y) * a;
        }
        Varyings Vert(Attributes v)
        {
            Varyings o;
            UNITY_SETUP_INSTANCE_ID(v);
            o.positionWS = Moved(v);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            half3 albedo = v.color.rgb;
            half leaf = saturate((albedo.g - albedo.r * .92h) * 14.0h);
            // The colour of the crown; alpha of _Light = 1 for blossom trees, which the season leaves alone.
            half tone = saturate(dot(albedo, half3(.3h, .6h, .1h)) * 1.5h - .25h);
            albedo = lerp(albedo, lerp(_Deep.rgb, _Light.rgb, tone), leaf * _Deep.a);
            half3 season = dot(_NP_SeasonTerrainTint.rgb, 1) > .01 ? _NP_SeasonTerrainTint.rgb : half3(1, 1, 1);
            albedo *= lerp(half3(1, 1, 1), season, leaf * (1.0h - _Light.a) * .8h);
            albedo = lerp(albedo, half3(.86, .9, .95), saturate(_NP_SeasonSnowAmount) * .8h * saturate(o.normalWS.y * 1.4h));
            o.color = half4(albedo, ComputeFogFactor(o.positionCS.z));
            return o;
        }
        half4 Frag(Varyings i, bool front:SV_IsFrontFace):SV_Target
        {
            half3 n = normalize(i.normalWS);
            Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS + n * .35), i.positionWS, half4(1, 1, 1, 1));
            half lit = saturate(dot(n, sun.direction) * .62h + .42h); lit = lit * lit * (3.0h - 2.0h * lit);
            lit *= lerp(.35h, 1.0h, sun.shadowAttenuation);
            half3 light = SampleSH(half3(0, 1, 0)) * lerp(_Shade.rgb, half3(1, 1, 1), .5h + .3h * n.y) + sun.color * (_Sun.rgb * lit * .95h);
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light lamp = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                    light += lamp.color * (saturate(dot(n, lamp.direction) * .6h + .4h) * lamp.distanceAttenuation);
                LIGHT_LOOP_END
            #endif
            return half4(MixFog(i.color.rgb * light, i.color.a), _NP_Veil);
        }
        struct Flat { float4 positionCS:SV_POSITION; half3 normalWS:TEXCOORD0; };
        Flat VertDepth(Attributes v) { Flat o; UNITY_SETUP_INSTANCE_ID(v); o.positionCS = TransformWorldToHClip(Moved(v)); o.normalWS = TransformObjectToWorldNormal(v.normalOS); return o; }
        Flat VertShadow(Attributes v)
        {
            Flat o; UNITY_SETUP_INSTANCE_ID(v); o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            o.positionCS = TransformWorldToHClip(ApplyShadowBias(Moved(v), o.normalWS, _LightDirection));
            #if UNITY_REVERSED_Z
                o.positionCS.z = min(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                o.positionCS.z = max(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
            return o;
        }
        half4 Depth(Flat i):SV_Target { return 0; }
        half4 Normals(Flat i):SV_Target { return half4(normalize(i.normalWS), 0); }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            Blend [_NPSrc] [_NPDst], One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            Cull Off ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertShadow
            #pragma fragment Depth
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            Cull Off ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertDepth
            #pragma fragment Depth
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthNormalsOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertDepth
            #pragma fragment Normals
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
}
