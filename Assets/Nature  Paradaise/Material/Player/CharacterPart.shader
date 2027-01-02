Shader "Nature Paradise/Character Part"
{
    Properties
    {
        [MainTexture] _TextureSample("Base Texture", 2D) = "white" {}
        [MainColor] _Color("Color Tint", Color) = (1,1,1,1)
        _ShadowColor("Shadow Tint", Color) = (0.64,0.72,0.88,1)
        _ShadeThreshold("Toon Threshold", Range(0,1)) = 0.52
        _ShadeSoftness("Toon Edge Softness", Range(0.01,0.5)) = 0.12
        _ShadeStrength("Form Shadow Strength", Range(0,1)) = 0.45
        _CastShadowStrength("Received Shadow Strength", Range(0,1)) = 0.7
        _AmbientInfluence("Environment Color Influence", Range(0,1)) = 0.25
        _Brightness("Surface Brightness", Range(0.2,2)) = 1.1
        _RimColor("Rim Color", Color) = (0.82,0.9,1,1)
        _RimStrength("Soft Rim Strength", Range(0,0.5)) = 0.06
        [Toggle] _SkinEnabled("Character Skin Treatment", Float) = 0
        _SkinMask("Skin Mask (white = skin)", 2D) = "white" {}
        [Toggle] _AutoSkinMask("Detect Warm Skin Colors Within Mask", Float) = 1
        _SkinColor("Clean Skin Color", Color) = (1,0.77,0.61,1)
        _SkinCleanliness("Skin Texture Smoothing", Range(0,1)) = 0.25
        _SkinBrightness("Skin Brightness", Range(1,1.6)) = 1.12
        _SkinShadowStrength("Skin Shadow Strength", Range(0,1)) = 0.3
        _Tone("Colour the picture was painted in", Color) = (1,1,1,1)
        _Recolor("0 as painted, 1 keep its hues, 2 only its shading", Range(0,2)) = 0
        _Sway("How far free hair hangs off (world)", Vector) = (0,0,0,0)
        _Cutoff("Cut below this alpha (eyes, brows)", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _TextureSample_ST;
            half4 _Color, _ShadowColor, _RimColor, _SkinColor;
            half _ShadeThreshold, _ShadeSoftness, _ShadeStrength, _CastShadowStrength;
            half _AmbientInfluence, _Brightness, _RimStrength, _SkinEnabled;
            half _AutoSkinMask, _SkinCleanliness, _SkinBrightness, _SkinShadowStrength;
            half4 _Tone; float4 _Sway; half _Recolor, _Cutoff;
        CBUFFER_END
        TEXTURE2D(_TextureSample); SAMPLER(sampler_TextureSample);
        TEXTURE2D(_SkinMask); SAMPLER(sampler_SkinMask);
        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            float4 free : TEXCOORD1; // x: how freely it swings, yzw: where it lies at rest
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            float2 uv : TEXCOORD2;
            half fog : TEXCOORD3;
            float4 shadowCoord : TEXCOORD4;
            float3 rest : TEXCOORD5;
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
            p.positionWS += _Sway.xyz*input.free.x; p.positionCS = TransformWorldToHClip(p.positionWS);
            // Loose hair keeps still on the head while shoulders move: what pokes through by a finger stays behind it.
            if (_Recolor > 1.5 && _Cutoff < .01)
            {
                float4 closer = TransformWorldToHClip(p.positionWS+normalize(_WorldSpaceCameraPos-p.positionWS)*.05*smoothstep(.87,.82,input.free.w));
                p.positionCS.z = closer.z/closer.w*p.positionCS.w;
            }
            o.positionCS = p.positionCS; o.positionWS = p.positionWS;
            o.normalWS = TransformObjectToWorldNormal(input.normalOS);
            o.uv = TRANSFORM_TEX(input.uv,_TextureSample);
            o.rest = input.free.yzw;
            o.fog = ComputeFogFactor(p.positionCS.z);
            o.shadowCoord = GetShadowCoord(p);
            return o;
        }
        half WarmSkinMask(half3 color)
        {
            // Conservative fallback for the current single-atlas model. An authored
            // mask can replace this heuristic via Auto Skin Mask = off.
            half warm = smoothstep(0.015h,0.06h,color.r-color.g) * smoothstep(0.015h,0.06h,color.g-color.b);
            return warm * smoothstep(0.25h,0.5h,color.r) * smoothstep(0.12h,0.25h,color.g);
        }
        // Grain made on the spot, so cloth, hair and skin keep a painted surface at any distance.
        float Hash(float3 p) { p = frac(p*.3183099+.1); p *= 17; return frac(p.x*p.y*p.z*(p.x+p.y+p.z)); }
        float Noise(float3 x)
        {
            float3 i = floor(x), f = frac(x); f = f*f*(3-2*f);
            return lerp(lerp(lerp(Hash(i),Hash(i+float3(1,0,0)),f.x),lerp(Hash(i+float3(0,1,0)),Hash(i+float3(1,1,0)),f.x),f.y),
                lerp(lerp(Hash(i+float3(0,0,1)),Hash(i+float3(1,0,1)),f.x),lerp(Hash(i+float3(0,1,1)),Hash(i+float3(1,1,1)),f.x),f.y),f.z)*2-1;
        }
        // Fades where a grain would be smaller than a pixel.
        float Grain(float3 x) { float3 w = fwidth(x); return Noise(x)*saturate(1.6-max(w.x,max(w.y,w.z))*1.6); }
        half4 Frag(Varyings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            half4 painted = SAMPLE_TEXTURE2D_BIAS(_TextureSample,sampler_TextureSample,input.uv,-1);
            clip(painted.a-_Cutoff);
            // One picture, any colour: the painted shading over the tone it was painted in, times the chosen colour.
            half3 light3 = half3(.2126h,.7152h,.0722h);
            half3 hues = painted.rgb/max(_Tone.rgb,.01h), shading = dot(painted.rgb,light3)/max(dot(_Tone.rgb,light3),.01h);
            half3 base = lerp(lerp(painted.rgb,hues,saturate(_Recolor)),shading,saturate(_Recolor-1)) * _Color.rgb;
            // Skin colour changes the skin only, never the shorts painted on the same body.
            base = lerp(base,painted.rgb,_SkinEnabled * (1-smoothstep(.02h,.08h,painted.r-painted.b)));
            half strand = saturate(_Recolor-1), paint = saturate(1-_SkinEnabled*.65-_Cutoff*2);
            float3 at = input.rest;
            half brush = Grain(at*float3(26,26,17)+3.7)*.55+Grain(at*float3(70,70,42))*.45;
            half weave = Grain(at*float3(420,420,420));
            half hairs = Grain(float3(at.x*210,at.y*210,at.z*11))*.6+Grain(float3(at.x*75,at.y*75,at.z*7)+9)*.6;
            half grain = lerp(brush*.075+weave*.055,hairs*.17+brush*.05,strand)*paint;
            base *= 1+grain; base *= 1+half3(.035,.005,-.04)*brush*paint; // lights a little warmer, darks a little cooler
            half mask = SAMPLE_TEXTURE2D(_SkinMask,sampler_SkinMask,input.uv).r * _SkinEnabled;
            mask *= lerp(1.0h,WarmSkinMask(base),_AutoSkinMask);
            base = lerp(base,lerp(base,_SkinColor.rgb,_SkinCleanliness) * _SkinBrightness,mask);
            half3 n = normalize(input.normalWS) * IS_FRONT_VFACE(facing,1,-1);
            half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
            float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
            #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                shadowCoord = input.shadowCoord;
            #endif
            Light sun = GetMainLight(shadowCoord,input.positionWS,half4(1,1,1,1));
            half brightness = max(dot(sun.color,half3(.2126h,.7152h,.0722h)),.001h);
            half3 sunTint = sun.color / max(max(sun.color.r,sun.color.g),max(sun.color.b,.001h));
            half3 ambient = max(SampleSH(n),half3(.001h,.001h,.001h));
            half3 fillTint = ambient / max(max(ambient.r,ambient.g),ambient.b);
            half energy = clamp(.45h + brightness * .4h,.45h,1.25h);
            half lit = smoothstep(_ShadeThreshold-_ShadeSoftness,_ShadeThreshold+_ShadeSoftness,dot(n,sun.direction)*.5h+.5h);
            half formStrength = lerp(_ShadeStrength,_SkinShadowStrength,mask);
            half castStrength = lerp(_CastShadowStrength,_SkinShadowStrength,mask);
            // The fringe may not put the face in the dark: seen from above it would be gone.
            half face = _SkinEnabled*smoothstep(.80h,.825h,(half)input.rest.z)*smoothstep(.0h,-.03h,(half)input.rest.y);
            formStrength *= 1-.55h*face; castStrength *= 1-.75h*face;
            half shade = max((1-lit)*formStrength,(1-sun.shadowAttenuation)*castStrength);
            half3 shadeTint = lerp(half3(1,1,1),_ShadowColor.rgb,shade);
            half shadeValue = 1-shade*.48h;
            half3 lightingTint = lerp(sunTint,fillTint,_AmbientInfluence);
            half3 result = base * shadeTint * shadeValue * lightingTint * energy * _Brightness;
            // Restrained additional lights retain indoor lamps without washing out the ramp.
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                #if USE_FORWARD_PLUS
                for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++lightIndex)
                {
                    FORWARD_PLUS_SUBTRACTIVE_LIGHT_CHECK
                    Light light = GetAdditionalLight(lightIndex,input.positionWS,half4(1,1,1,1));
                    result += base * light.color * saturate(dot(n,light.direction)) * light.shadowAttenuation * .35h;
                }
                #endif
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light light = GetAdditionalLight(lightIndex,input.positionWS,half4(1,1,1,1));
                    result += base * light.color * saturate(dot(n,light.direction)) * light.distanceAttenuation * light.shadowAttenuation * .35h;
                LIGHT_LOOP_END
            #endif
            half rim = smoothstep(.65h,.95h,1-saturate(dot(n,view))) * _RimStrength;
            result += base * _RimColor.rgb * rim * energy * lerp(.2h,1.0h,lit*sun.shadowAttenuation);
            return half4(MixFog(result,input.fog),1);
        }
        half4 DepthFrag(Varyings input) : SV_Target { return 0; }
        half4 NormalFrag(Varyings input) : SV_Target { return half4(normalize(input.normalWS),0); }
        ENDHLSL
        Pass
        {
            Name "AnimeForward"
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
