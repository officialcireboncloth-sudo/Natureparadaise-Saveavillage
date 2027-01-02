// Laid stone: flags, setts and bricks. The picture holds the stones (R tone of each, G brush work, B its lit and shaded rim,
// A distance to the joint); the colours come from here. Moss grows in the joints, but only in patches.
Shader "Nature Paradise/World/Painted Masonry"
{
    Properties
    {
        [NoScaleOffset] _Stones("Stones", 2D) = "gray" {}
        [NoScaleOffset] _Paint("Painted Noise", 2D) = "gray" {}
        _Tile("Metres per Picture", Float) = 3
        _Dark("Stone Dark", Color) = (0.6,0.55,0.48,1)
        _Light("Stone Light", Color) = (0.8,0.74,0.65,1)
        _Joint("Joint", Color) = (0.85,0.79,0.7,1)
        _Moss("Moss", Color) = (0.5,0.56,0.22,1)
        _MossAmount("Moss Amount", Range(0,1)) = 0.5
        _Bump("Depth of the Joints", Range(0,1)) = 0.3
        _WetLine("Height of the Tide Mark", Float) = -100
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Dark, _Light, _Joint, _Moss;
            float _Tile, _WetLine;
            half _MossAmount, _Bump;
        CBUFFER_END
        TEXTURE2D(_Stones); SAMPLER(sampler_Stones);
        TEXTURE2D(_Paint); SAMPLER(sampler_Paint);
        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            float2 uv : TEXCOORD2;
            half fog : TEXCOORD4;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };
        Varyings Vert(Attributes input)
        {
            Varyings o;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input,o);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
            o.positionCS = p.positionCS; o.positionWS = p.positionWS;
            o.normalWS = TransformObjectToWorldNormal(input.normalOS);
            o.uv = input.uv / _Tile;
            o.fog = ComputeFogFactor(p.positionCS.z);
            return o;
        }
        half4 Frag(Varyings input) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            half4 stone = SAMPLE_TEXTURE2D(_Stones,sampler_Stones,input.uv);
            float3 at = input.positionWS;
            float2 broad = float2(at.x + at.y * .6, at.z + at.y * .4);
            half4 patches = SAMPLE_TEXTURE2D(_Paint,sampler_Paint,broad * .061), brush = SAMPLE_TEXTURE2D(_Paint,sampler_Paint,broad * .23);
            half3 n = normalize(input.normalWS);

            // The joints are a little lower; the depth fades with the mip levels.
            half deep = smoothstep(.05h,.55h,stone.a);
            float3 dx = ddx(at), dy = ddy(at), r1 = cross(dy,n), r2 = cross(n,dx);
            float det = dot(dx,r1);
            float3 slope = sign(det) * (ddx(deep) * r1 + ddy(deep) * r2);
            half3 bent = normalize(abs(det) * n - slope * (_Bump * .03) + n * 1e-6);

            half3 base = lerp(_Dark.rgb,_Light.rgb,saturate(stone.r * .72h + stone.g * .5h - .1h));
            base *= .93h + .14h * patches.b;                 // whole areas a little darker or lighter
            base *= 1.0h + (stone.b - .5h) * .34h;           // worn, lit rim on one side, shade on the other
            half moss = smoothstep(1.0h - _MossAmount * .75h,1.16h - _MossAmount * .75h,patches.b * .8h + brush.b * .35h);
            half wide = lerp(.3h,.62h,moss);
            half joint = 1.0h - smoothstep(wide - .22h,wide,stone.a + (brush.g - .5h) * .5h * moss);
            base = lerp(base,lerp(_Joint.rgb,_Moss.rgb * (.8h + .45h * brush.g),moss),joint * lerp(.75h,.95h,moss));
            half wet = smoothstep(.35h,-.25h,at.y - _WetLine + (brush.b - .5h) * .5h);
            base = lerp(base,base * half3(.6h,.68h,.62h),wet);

            Light sun = GetMainLight(TransformWorldToShadowCoord(at),at,half4(1,1,1,1));
            half3 light = sun.color * (saturate(dot(bent,sun.direction)) * sun.shadowAttenuation) + SampleSH(n);
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light lamp = GetAdditionalLight(lightIndex,input.positionWS,half4(1,1,1,1));
                    light += lamp.color * (saturate(dot(bent,lamp.direction)) * lamp.distanceAttenuation * lamp.shadowAttenuation);
                LIGHT_LOOP_END
            #endif
            return half4(MixFog(base * light,input.fog),1);
        }
        half4 DepthFrag(Varyings input) : SV_Target { return 0; }
        half4 NormalFrag(Varyings input) : SV_Target { return half4(normalize(input.normalWS),0); }
        ENDHLSL
        Pass
        {
            Name "MasonryForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection, _LightPosition;
            Varyings ShadowVert(Attributes input)
            {
                Varyings o = Vert(input);
                float3 direction = _LightDirection;
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    direction = normalize(_LightPosition-o.positionWS);
                #endif
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(o.positionWS,o.normalWS,direction));
                #if UNITY_REVERSED_Z
                    o.positionCS.z = min(o.positionCS.z,o.positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #else
                    o.positionCS.z = max(o.positionCS.z,o.positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #endif
                return o;
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment NormalFrag
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
