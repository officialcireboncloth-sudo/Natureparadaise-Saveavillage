Shader "Nature Paradise/Crop"
{
    // Everything grown in the field: colours come from the mesh, leaf veins, petal streaks, skins and wood grain are drawn here.
    // Mesh: COLOR = colour (sRGB) and darkness inside the plant (A), UV0 = place on the leaf or skin, UV1 = what it is made of, one number for it.
    Properties
    {
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [HideInInspector] _PresentationFade("Presentation Visibility", Range(0,1)) = 1
        _Veins("Leaf veins", Range(0,1)) = .5
        _Grain("Painted grain", Range(0,1)) = .55
        _Glow("Light through leaves", Range(0,1)) = .45
        _Wrap("Soft light", Range(0,.6)) = .35
        _Wind("Wind", Range(0,.06)) = .018
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Assets/Nature  Paradaise/Resources/Shaders/PlantTouch.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half _Veins, _Grain, _Glow, _Wrap, _Wind;
        CBUFFER_END
        UNITY_INSTANCING_BUFFER_START(PlantInstances)
            UNITY_DEFINE_INSTANCED_PROP(half4, _BaseColor)
            UNITY_DEFINE_INSTANCED_PROP(half, _PresentationFade)
        UNITY_INSTANCING_BUFFER_END(PlantInstances)
        #define LEAF 0
        #define STEM 1
        #define PETAL 2
        #define FRUIT 3
        #define WOOD 4
        #define NET 5
        #define STRIPE 6
        #define FUZZ 7
        #define SOIL 8
        #define PALM 9
        #define GRASS 10
        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; float2 made : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Varyings
        {
            float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; nointerpolation half2 made : TEXCOORD3; half4 color : COLOR; float4 posOS : TEXCOORD4; half3 normOS : TEXCOORD5; half3 vertexLight : TEXCOORD6;
            UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO
        };
        Varyings Vert(Attributes i)
        {
            Varyings o = (Varyings)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i,o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            float3 p = i.positionOS.xyz; half loose = abs(i.made.x - WOOD) < .5 || abs(i.made.x - SOIL) < .5 ? 0 : 1;
            float3 root = GetObjectToWorldMatrix()._m03_m13_m23; float beat = _Time.y * 1.5 + dot(root.xz, float2(.8, .6));
            float3 moved = NP_CropTouchOS(p) * loose; float high = saturate(p.y * 1.1);
            moved.xz += float2(sin(beat) + .4 * sin(beat * 2.7 + p.x * 6), .6 * cos(beat * .8 + p.z * 5)) * (_Wind * high * sqrt(high) * loose);
            VertexPositionInputs at = GetVertexPositionInputs(p + moved); o.positionCS = at.positionCS; o.positionWS = at.positionWS; o.normalWS = TransformObjectToWorldNormal(i.normalOS); o.uv = i.uv; o.made = i.made; o.color = i.color; o.posOS = float4(p, ComputeFogFactor(at.positionCS.z)); o.normOS = i.normalOS;
            #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                o.vertexLight = VertexLighting(at.positionWS, o.normalWS);
            #endif
            return o;
        }
        float H1(float3 p) { p = frac(p * .3183099 + .1); p *= 17; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
        half Noise(float3 x)
        {
            float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f);
            return lerp(lerp(lerp(H1(i), H1(i + float3(1,0,0)), f.x), lerp(H1(i + float3(0,1,0)), H1(i + float3(1,1,0)), f.x), f.y), lerp(lerp(H1(i + float3(0,0,1)), H1(i + float3(1,0,1)), f.x), lerp(H1(i + float3(0,1,1)), H1(i + 1), f.x), f.y), f.z);
        }
        // 1 on the line where x is whole, soft at every distance and gone when lines come too close together.
        half Lines(float x, half thick) { float w = fwidth(x); half d = abs(frac(x + .5) - .5); return (1 - smoothstep(thick, thick + w + .02, d)) * saturate(1.3 - w * 2.2); }
        half Net(float3 p)
        {
            float3 i = floor(p), f = frac(p); float a = 9, b = 9;
            for (int z = -1; z <= 1; z++) for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) { float3 g = float3(x,y,z), c = i + g; float3 r = g + float3(H1(c), H1(c + 7.3), H1(c + 3.1)) * .8 - f; float d = dot(r, r); if (d < a) { b = a; a = d; } else b = min(b, d); }
            return 1 - smoothstep(.04, .2, sqrt(b) - sqrt(a));
        }
        void Fade(Varyings i)
        {
            UNITY_SETUP_INSTANCE_ID(i); half show = UNITY_ACCESS_INSTANCED_PROP(PlantInstances, _PresentationFade);
            if (show < 1) clip(show - max(.0001, frac(52.9829189 * frac(dot(floor(i.positionCS.xy), float2(.06711056, .00583715))))));
        }
        /// Colour; gloss and how much light passes through come back with it.
        half3 Paint(Varyings i, bool front, out half gloss, out half thin)
        {
            int kind = (int)(i.made.x + .5); half num = i.made.y; float2 uv = i.uv; half3 c = i.color.rgb * (i.color.rgb * (i.color.rgb * .305306011h + .682171111h) + .012522878h);
            float3 p = i.posOS.xyz; half big = Noise(p * 11) - .5, small = Noise(p * 46 + 5) - .5; gloss = .06; thin = 0; half tone = (big * .34 + small * .3) * _Grain;
            if (kind == LEAF || kind == PALM || kind == GRASS)
            {
                half vein = 0, puff = 0, rim; half ribs = kind == LEAF && num > 19 ? 1 : 0; thin = 1; gloss = .12;
                if (kind == LEAF)
                {
                    half a = abs(uv.x); rim = a; vein = 1 - smoothstep(.05, .05 + fwidth(uv.x) + .05, a); 
                    half pale = num > 19 ? 1 : 0; num -= pale * 20; if (num > .5) { float s = uv.y * num - a * num * .3; vein = max(vein, Lines(s, .035) * .62 * smoothstep(1, .55, a)); puff = cos(s * 6.2832) * -.06; }
                    tone += (Noise(float3(uv.x * 5, uv.y * 14 - a * 4, p.x * 20)) - .5) * .22 * _Grain;
                }
                else if (kind == PALM)
                {
                    float s = uv.x * num * .5; half d = abs(frac(s + .5) - .5) * uv.y * 2 / max(1, num * .2); rim = uv.y; half w = fwidth(uv.y); vein = (1 - smoothstep(.03, .06 + w, d)) * smoothstep(.02, .1, uv.y); float q = uv.y * 6 - d * 9; vein = max(vein, Lines(q, .04) * .55 * smoothstep(1, .7, uv.y)); puff = cos(q * 6.2832) * -.05;
                }
                else { rim = abs(uv.x); vein = (1 - smoothstep(.12, .3, rim)) * .5; tone += (Noise(float3(uv.x * 9, uv.y * 2, p.y * 3)) - .5) * .3 * _Grain; }
                half near = saturate(1.5 - fwidth(uv.y) * 7); c *= 1 + (tone + puff * near) * 1.15; c = lerp(c, c * half3(1.24, 1.1, .7), saturate(big * 1.5) * _Grain); // some warmer spots
                c = lerp(c, c * 1.12 + half3(.085, .1, .035), vein * _Veins * near); c = lerp(c, half3(.78, .86, .56) * (.6 + .5 * i.color.g), vein * ribs * .6 * near); c *= 1 + smoothstep(.72, 1, rim) * .14; if (!front) c = lerp(c, dot(c, half3(.3,.6,.1)) * half3(.95, 1.1, .8), .25) * 1.08;
            }
            else if (kind == PETAL) { thin = .75; gloss = .05; half line1 = Noise(float3(uv.x * 7, uv.y * 1.6, num + 3)) - .5; c *= 1 + line1 * .26 * _Grain + small * .1 * _Grain; c *= .86 + .2 * smoothstep(0, .6, uv.y); }
            else if (kind == STEM) { c *= 1 + tone; thin = .25; }
            else if (kind == WOOD) { float s = Noise(float3(uv.x * 7, uv.y * 1.3, num * 9)) + .35 * Noise(float3(uv.x * 19, uv.y * 3, 2)); c *= .72 + .46 * s; c *= 1 - .3 * Lines(s * 4, .05); }
            else if (kind == SOIL) { c *= 1 + (big * .5 + small * .75) * (num > 2.5 ? .9 : num > .5 ? .45 : 1); if (num > 2.5) c *= .75 + .6 * step(.5, Noise(p * 150)); }
            else if (kind == NET) { half n = Net(i.normOS * 4.6); half rough = Noise(i.normOS * 24); c = lerp(c * half3(.78, .86, .62), c * 1.16 + .03, saturate(n * .95 + rough * .15)); c *= 1 + big * .2; gloss = .1; }
            else if (kind == STRIPE)
            {
                float wob = (Noise(float3(i.normOS.y * 7, uv.x * 9, 4)) - .5) * .5 + (Noise(float3(i.normOS.y * 20, uv.x * 26, 1)) - .5) * .3; half s = abs(frac(uv.x * 5 + wob) - .5) * 2; half dark = smoothstep(.34, .5, s) * (1 - .15 * big); c = lerp(c * half3(1.25, 1.12, .95), c * half3(.13, .22, .18), dark); c *= 1 + small * .25 * _Grain; gloss = .5;
            }
            else if (kind == FUZZ) { half f = Noise(p * float3(190, 90, 190)) - .5; c *= 1 + f * .5 + big * .25; gloss = .02; }
            else // FRUIT
            {
                gloss = .55; c *= 1 + big * .22 * _Grain + small * .1 * _Grain;
                if (num > .5 && num < 1.5) { half d = Noise(p * 85); c = lerp(c, c * 1.5 + .03, smoothstep(.74, .86, d) * .5); gloss = .35; }
                else if (num > 1.5 && num < 2.5) { half d = Noise(float3(p.x * 90, p.y * 45, p.z * 90)); c = lerp(c, c * 1.9 + .03, smoothstep(.68, .84, d) * .55); gloss = .4; }
                else if (num > 2.5 && num < 3.5) gloss = .95;
                else if (num > 3.5 && num < 4.5) gloss = .15;
                else if (num > 4.5) { c *= .9 + .18 * Noise(float3(uv.x * 22, uv.y * 1.4, 3)); c *= 1 - .22 * Lines(uv.x * 11 + (Noise(float3(uv.y * 5, uv.x * 11, 1)) - .5) * .4, .03); gloss = .35; }
            }
            return c;
        }
        half3 Direct(Light l, half3 n, half3 view, half3 c, half gloss, half thin)
        {
            half ndl = dot(n, l.direction); half soft = saturate((ndl + _Wrap) / (1 + _Wrap)); soft = soft * soft * (3 - 2 * soft) * .5 + soft * .5; half shade = l.shadowAttenuation; half3 halfway = SafeNormalize(l.direction + view);
            half through = thin * _Glow * (saturate(-ndl * .8 + .25) * .5 + pow(saturate(dot(view, -l.direction)), 3) * .6) * lerp(.45, 1, shade); half power = exp2(2.5 + gloss * 5); half spec = pow(saturate(dot(n, halfway)), power) * gloss * .5 * saturate(ndl * 3);
            return (c * soft * shade + c * half3(1.15, 1.15, .7) * through + spec * shade) * l.color * l.distanceAttenuation;
        }
        half4 Frag(Varyings i, FRONT_FACE_TYPE front : FRONT_FACE_SEMANTIC) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(i); UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); Fade(i); half gloss, thin; half3 c = Paint(i, IS_FRONT_VFACE(front, true, false), gloss, thin) * UNITY_ACCESS_INSTANCED_PROP(PlantInstances, _BaseColor).rgb;
            half3 n = normalize(i.normalWS), view = GetWorldSpaceNormalizeViewDir(i.positionWS); half dim = i.color.a; float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
            #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                shadowCoord = float4(GetNormalizedScreenSpaceUV(i.positionCS), 0, 1);
            #endif
            half indirectAO = 1, directAO = 1;
            #if defined(_SCREEN_SPACE_OCCLUSION)
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS)); indirectAO = ao.indirectAmbientOcclusion; directAO = ao.directAmbientOcclusion;
            #endif
            half3 deep = lerp(c * half3(.72, .84, .9), c, dim); half3 result = deep * max(SampleSH(n), 0) * indirectAO * lerp(.55, 1.05, dim);
            result += Direct(GetMainLight(shadowCoord, i.positionWS, half4(1,1,1,1)), n, view, deep, gloss, thin) * directAO * lerp(.6, 1, dim);
            result += deep * pow(1 - saturate(dot(n, view)), 3) * .12 * SampleSH(half3(0,1,0)) * (1 + gloss);
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0; inputData.positionWS = i.positionWS; inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                #if USE_FORWARD_PLUS
                    for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++lightIndex) { FORWARD_PLUS_SUBTRACTIVE_LIGHT_CHECK result += Direct(GetAdditionalLight(lightIndex, i.positionWS, half4(1,1,1,1)), n, view, deep, gloss, thin) * directAO; }
                #endif
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    result += Direct(GetAdditionalLight(lightIndex, i.positionWS, half4(1,1,1,1)), n, view, deep, gloss, thin) * directAO;
                LIGHT_LOOP_END
            #elif defined(_ADDITIONAL_LIGHTS_VERTEX)
                result += deep * i.vertexLight;
            #endif
            return half4(MixFog(result, i.posOS.w), 1);
        }
        half4 DepthFrag(Varyings i) : SV_Target { UNITY_SETUP_INSTANCE_ID(i); Fade(i); return 0; }
        half4 NormalFrag(Varyings i) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(i); Fade(i); half3 n = normalize(i.normalWS);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct = PackNormalOctQuadEncode(n); return half4(PackFloat2To888(saturate(oct * .5 + .5)), 0);
            #else
                return half4(n, 0);
            #endif
        }
        ENDHLSL
        Pass
        {
            Name "CropForward" Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" } ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection, _LightPosition;
            Varyings ShadowVert(Attributes i)
            {
                Varyings o = Vert(i); float3 d = _LightDirection;
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    d = normalize(_LightPosition - o.positionWS);
                #endif
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(o.positionWS, o.normalWS, d));
                #if UNITY_REVERSED_Z
                    o.positionCS.z = min(o.positionCS.z, o.positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #else
                    o.positionCS.z = max(o.positionCS.z, o.positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #endif
                return o;
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ColorMask R ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormalsOnly" } ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment NormalFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
