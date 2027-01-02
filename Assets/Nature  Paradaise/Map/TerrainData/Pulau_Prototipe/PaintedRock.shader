// The breakable rocks of the wild island: warm grey granite with dark cracks, worn pale edges, lichen, moss on what faces
// the sky and soil at the foot. Vertex colour from WildRockPlanner: R = how open the spot is (cracks dark), G = edge wear.
// Painted sister of Wild Rock (Pulau C): brush strokes from noise in place of the grain, light in soft steps.
Shader "Nature Paradise/World/Painted Rock"
{
    Properties
    {
        [NoScaleOffset] _Grain("Grain", 2D) = "gray" {}
        [NoScaleOffset] _Paint("Painted Noise", 2D) = "gray" {}
        _Strokes("Strength of the Strokes", Range(0,1)) = 1
        _Dark("Stone Dark", Color) = (0.5,0.475,0.44,1)
        _Light("Stone Light", Color) = (0.84,0.81,0.745,1)
        _Edge("Worn Edge", Color) = (0.92,0.89,0.83,1)
        _Lichen("Lichen", Color) = (0.78,0.72,0.47,1)
        _Moss("Moss", Color) = (0.36,0.45,0.18,1)
        _MossLight("Moss Light", Color) = (0.55,0.62,0.27,1)
        _Soil("Soil", Color) = (0.4,0.335,0.25,1)
        _MossAmount("Moss Amount", Range(0,1)) = 0.72
        _Bump("Roughness of Surface", Range(0,2)) = 0.8
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Dark, _Light, _Edge, _Lichen, _Moss, _MossLight, _Soil;
            half _MossAmount, _Bump, _Strokes;
        CBUFFER_END
        TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
        TEXTURE2D(_Paint); SAMPLER(sampler_Paint);
        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            float3 stone : TEXCOORD2;   // metres on the stone itself, shifted for every rock
            half4 color : TEXCOORD3;    // open, edge, height above the foot in metres, tone of this rock
            half fog : TEXCOORD4;
            half3 normalOS : TEXCOORD5;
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
            o.normalOS = input.normalOS;
            float4x4 m = GetObjectToWorldMatrix();
            float size = length(float3(m._m00,m._m10,m._m20));
            float2 place = float2(m._m03,m._m23);
            float own = frac(sin(dot(floor(place * 10.0) * .1, float2(12.9898,78.233))) * 43758.5453);
            o.stone = input.positionOS.xyz * size + own * 7.3;
            o.color = half4(input.color.r, input.color.g, input.positionOS.y * size, own);
            o.fog = ComputeFogFactor(p.positionCS.z);
            return o;
        }
        half Grain(float3 p, half3 w)
        {
            return dot(half3(SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p.zy).r, SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p.xz).r, SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p.xy).r), w);
        }
        half4 Strokes(float3 p, half3 w)
        {
            return SAMPLE_TEXTURE2D(_Paint,sampler_Paint,p.yz * float2(.7,1.15)) * w.x + SAMPLE_TEXTURE2D(_Paint,sampler_Paint,p.xz) * w.y + SAMPLE_TEXTURE2D(_Paint,sampler_Paint,p.yx * float2(.7,1.15)) * w.z;
        }
        half4 Frag(Varyings input) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            half3 w = abs(normalize(input.normalOS)); w = w * w * w; w /= w.x + w.y + w.z;
            half4 paint = Strokes(input.stone * .19, w);
            half fine = lerp(.67h, .48h + .4h * paint.g, _Strokes);
            half broad = .5h + .4h * paint.r;
            half grain = saturate((fine - .42h) * 2.1h), patches = saturate((broad - .5h) * 2.4h);
            half open = input.color.r, edge = input.color.g, foot = input.color.b, own = input.color.a;

            // Unevenness from how the grain changes across the screen; far away it fades by itself with the mip levels.
            half3 n = normalize(input.normalWS);
            float3 dx = ddx(input.positionWS), dy = ddy(input.positionWS);
            float3 r1 = cross(dy,n), r2 = cross(n,dx);
            float det = dot(dx,r1);
            float3 slope = sign(det) * (ddx(fine) * r1 + ddy(fine) * r2);
            n = normalize(abs(det) * n - slope * (_Bump * .035) + n * 1e-6);

            half3 base = lerp(_Dark.rgb,_Light.rgb,saturate(grain * .5h + patches * .5h));
            // No two rocks alike: some browner, some cooler, some darker.
            base *= lerp(half3(.86h,.875h,.89h),half3(1.10h,1.05h,.96h),own);
            base *= lerp(1.0h, .84h + .2h * paint.g, _Strokes); // darker and lighter strokes
            base = lerp(base,_Edge.rgb,edge * saturate(grain * 1.3h) * .55h);
            half lichen = smoothstep(.6h,.85h,paint.b) * paint.r * open;
            base = lerp(base,_Lichen.rgb,lichen * .38h);
            half up = input.normalWS.y - .12h + (paint.b - .5h) * .5h;
            half moss = smoothstep(1.02h - _MossAmount * .55h,1.3h - _MossAmount * .55h,up) + smoothstep(.62h,.25h,open) * saturate(input.normalWS.y + .5h) * .5h;
            base = lerp(base,lerp(_Moss.rgb,_MossLight.rgb,grain),saturate(moss) * .85h);
            half soil = smoothstep(.34h,.0h,foot + (fine - .7h) * .35h);
            base = lerp(base,_Soil.rgb,soil * .7h);
            half hollow = lerp(.5h,1.0h,smoothstep(.05h,.7h,open));

            Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS),input.positionWS,half4(1,1,1,1));
            half3 light = sun.color * (lerp(saturate(dot(n,sun.direction)), smoothstep(.02h,.62h,dot(n,sun.direction)) * .92h, .7h * _Strokes) * sun.shadowAttenuation * lerp(.75h,1.0h,open));
            light += SampleSH(n) * hollow;
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light lamp = GetAdditionalLight(lightIndex,input.positionWS,half4(1,1,1,1));
                    light += lamp.color * (saturate(dot(n,lamp.direction)) * lamp.distanceAttenuation * lamp.shadowAttenuation);
                LIGHT_LOOP_END
            #endif
            return half4(MixFog(base * light * lerp(.8h,1.0h,hollow),input.fog),1);
        }
        half4 DepthFrag(Varyings input) : SV_Target { return 0; }
        half4 NormalFrag(Varyings input) : SV_Target { return half4(normalize(input.normalWS),0); }
        ENDHLSL
        Pass
        {
            Name "WildRockForward"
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
