// Meadow Cover with the painted tones of the ground below it. _Joined: many plants in one mesh, whose feet are kept in the second texture place.
Shader "Nature Paradise/World/Painted Cover"
{
    // Lawn grass and flowers of the wild island (see MeadowCover): one texture, lit like the ground they stand on, so a dense
    // lawn melts into the terrain. No shadow casting.
    Properties
    {
        [MainTexture] _MainTex("Gambar", 2D) = "white" {}
        _Root("Warna pangkal", Color) = (1,1,1,1)
        _Tip("Warna ujung", Color) = (1,1,1,1)
        _TipB("Warna ujung, petak lain", Color) = (1,1,1,1)
        _Gray("Gambar abu-abu (hanya bentuk)", Range(0,1)) = 0
        _Height("Tinggi model", Range(.05,2)) = .4
        _Sway("Ayunan ujung (meter)", Range(0,.3)) = .07
        [NoScaleOffset] _Paint("Painted Noise", 2D) = "gray" {}
        _Joined("Many in One Mesh", Float) = 0
        _Cutoff("Potong", Range(0,1)) = .4
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Assets/Nature  Paradaise/Resources/Shaders/PlantTouch.hlsl"
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            half4 _Root, _Tip, _TipB;
            half _Gray, _Height, _Sway, _Joined, _Cutoff;
        CBUFFER_END
        TEXTURE2D(_Paint); SAMPLER(sampler_Paint);
        #define NP_PAINT_IN_VERTEX
        #include "PaintedNoise.hlsl"
        float4 _NP_StormWind, _NP_SeasonTerrainTint;
        float _NP_SeasonSnowAmount;
        struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; float4 foot:TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; half4 color:TEXCOORD1; float3 positionWS:TEXCOORD2; };
        Varyings Vert(Attributes v)
        {
            Varyings o;
            UNITY_SETUP_INSTANCE_ID(v);
            float3 world = TransformObjectToWorld(v.positionOS.xyz), foot = _Joined > .5 ? v.foot.xyz : GetObjectToWorldMatrix()._m03_m13_m23;
            half up = saturate((_Joined > .5 ? v.foot.w : v.positionOS.y) / _Height);
            // A gust runs over the meadow; every tuft leans with it and trembles a little on its own, the tips most.
            float gust = sin(dot(world.xz, float2(.21, .13)) - _Time.y * 1.05) * .5 + .5;
            gust *= .55 + .45 * sin(dot(world.xz, float2(-.09, .17)) - _Time.y * .43);
            float own = _Time.y * 2.3 + dot(foot.xz, float2(1.7, 2.9));
            float2 lean = float2(.86, .5) * (gust * 1.1 + .12) + float2(sin(own), cos(own * .81)) * (.1 + .16 * gust);
            lean += _NP_StormWind.xz * _NP_StormWind.w * (1.1 + .5 * sin(own * 2.1));
            float amount = _Sway * up * sqrt(up);
            float2 push = lean * amount;
            world += float3(push.x, -dot(push, push) / max(.1, 2 * _Height), push.y);
            world += NP_PlantTouchWS(TransformObjectToWorld(v.positionOS.xyz), foot.y);
            o.positionWS = world;
            o.positionCS = TransformWorldToHClip(world);
            o.uv = TRANSFORM_TEX(v.uv, _MainTex);
            half plot = saturate((sin(dot(foot.xz, float2(.13, .071))) + sin(dot(foot.xz, float2(-.083, .157)) + 2.1)) * .35 + .5);
            half3 tint = lerp(_Root.rgb, lerp(_Tip.rgb, _TipB.rgb, plot), up * (.55h + .45h * up));
            half3 season = dot(_NP_SeasonTerrainTint.rgb, 1) > .01 ? _NP_SeasonTerrainTint.rgb : half3(1, 1, 1);
            tint *= lerp(half3(1, 1, 1), season, _Gray);
            tint *= lerp(half3(1, 1, 1), NP_LawnTone(NP_Broad(foot.xz)), _Gray); // grass only: a flower keeps its colour
            o.color = half4(tint, ComputeFogFactor(o.positionCS.z));
            return o;
        }
        half4 Picture(Varyings i)
        {
            half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
            clip(c.a - _Cutoff);
            return c;
        }
        half4 Frag(Varyings i):SV_Target
        {
            half4 picture = Picture(i);
            half3 albedo = lerp(picture.rgb, half3(1, 1, 1), _Gray) * i.color.rgb;
            albedo = lerp(albedo, half3(.86, .9, .95), saturate(_NP_SeasonSnowAmount) * .8h);
            Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS), i.positionWS, half4(1, 1, 1, 1));
            half3 light = SampleSH(half3(0, 1, 0)) + sun.color * (saturate(sun.direction.y) * sun.shadowAttenuation);
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light lamp = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                    light += lamp.color * (saturate(lamp.direction.y * .7h + .3h) * lamp.distanceAttenuation);
                LIGHT_LOOP_END
            #endif
            return half4(MixFog(albedo * light, i.color.a), 1);
        }
        half4 Depth(Varyings i):SV_Target { Picture(i); return 0; }
        half4 Normals(Varyings i):SV_Target { Picture(i); return half4(0, 1, 0, 0); }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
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
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Depth
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Normals
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
}
