// Things of wood (and what is made with them): the colour from the picture, brushed grain along every board, a tone of its own
// for each board and a few knots. Second coordinates: x = metres along the grain, y = across, z = how much wood, w = own tone.
Shader "Nature Paradise/World/Painted Wood"
{
    Properties
    {
        [MainTexture] _BaseMap("Picture", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [NoScaleOffset] _Grain("Grain: strokes, dark cracks, knots", 2D) = "gray" {}
        _Strength("Strength", Range(0,2)) = 1
        _Sway("Leaves of a palm sway (m)", Range(0,.3)) = 0
        _Flutter("Cloth flutters (m)", Range(0,.4)) = 0
        [HideInInspector] _NP_Veil("See-through while it hides the player (TreeVeil)", Range(0,1)) = 1
        [HideInInspector] _NPSrc("", Float) = 1
        [HideInInspector] _NPDst("", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; half4 _BaseColor; half _Strength, _Sway, _Flutter, _NP_Veil;
        CBUFFER_END
        TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            float4 wood : TEXCOORD1;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            float2 uv : TEXCOORD2;
            float4 wood : TEXCOORD3;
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
            float3 at = input.positionOS.xyz;
            // Palms: z of the second coordinates below zero = how far out on a leaf; the tips move most.
            half out_ = saturate(-input.wood.z) * _Sway; float3 foot = GetObjectToWorldMatrix()._m03_m13_m23;
            float t = _Time.y * 1.5 + dot(foot.xz,float2(.7,1.1)) + input.wood.w * 6.3;
            at += float3(sin(t * .7) * .6,sin(t) + .4 * sin(t * 2.3),cos(t * .8) * .6) * out_;
            // Flags: waves run down the cloth, a gust lifts it now and then.
            half loose = saturate(-input.wood.z) * _Flutter; float gust = .65 + .35 * sin(_Time.y * .8 + dot(foot.xz,float2(.3,.2))), wave = _Time.y * 5.2 - input.wood.y * 5.5 - input.wood.x * 2.6 + dot(foot.xz,float2(1.3,.7));
            at += float3(.35 * sin(wave * .5) + .75 * gust,.35 * gust * gust,-sin(wave) * .8 - .5 * gust) * loose;
            VertexPositionInputs p = GetVertexPositionInputs(at);
            o.positionCS = p.positionCS; o.positionWS = p.positionWS;
            o.normalWS = TransformObjectToWorldNormal(input.normalOS);
            o.uv = TRANSFORM_TEX(input.uv,_BaseMap); o.wood = input.wood;
            o.fog = ComputeFogFactor(p.positionCS.z);
            return o;
        }
        half4 Frag(Varyings input) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            half3 n = normalize(input.normalWS);
            half3 base = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv).rgb * _BaseColor.rgb;
            half cloth = step(1.5,input.wood.z) * step(input.wood.z,2.5), stone = step(2.5,input.wood.z) * step(input.wood.z,5.5), plank = step(5.5,input.wood.z) * step(input.wood.z,6.5), clay = step(6.5,input.wood.z); // canvas instead of wood; w = how open it lies
            half leaf = step(input.wood.z,-.0005) * step(.001h,_Sway);
            half much = saturate(input.wood.z) * _Strength * (1.0h - cloth) * (1.0h - stone) * (1.0h - plank) * (1.0h - clay), own = input.wood.w;
            half3 grain = SAMPLE_TEXTURE2D(_Grain,sampler_Grain,input.wood.xy * float2(.42,1.5) + own * float2(3.7,5.3)).rgb;
            // Light and dark strokes, thin cracks, a knot here and there; dark strokes turn redder, light ones yellower.
            half stroke = (grain.r - .5h) * 2.0h * much;
            base *= 1.0h + stroke * half3(.27h,.32h,.38h);
            base *= 1.0h - grain.g * much * half3(.34h,.42h,.46h);
            base = lerp(base,base * half3(.62h,.5h,.44h),grain.b * much * .8h);
            base *= lerp(half3(1,1,1),lerp(half3(.86h,.85h,.88h),half3(1.12h,1.07h,1.0h),own),much);

            // Palm leaves: deep green in the heart, sunny at the tips, leaflets side by side, a few dry ends.
            float along = input.wood.x, across = input.wood.y;
            half3 dab = SAMPLE_TEXTURE2D(_Grain,sampler_Grain,input.positionWS.xz * .31 + input.positionWS.y * .17).rgb;
            half rows = abs(frac(along * 17.0 - across * 1.9 + own * 3.0) - .5h) * 2.0h, fineness = saturate(1.0h - fwidth(along * 17.0) * 1.4h);
            half3 frond = base * lerp(half3(.40h,.52h,.50h),half3(1.22h,1.14h,.92h),smoothstep(.02h,.72h,along + (dab.r - .5h) * .25h)) * (1.0h + (dab.r - .5h) * .22h);
            frond *= 1.0h - smoothstep(.55h,1.0h,rows) * .24h * fineness * smoothstep(.06h,.3h,across); frond *= 1.0h + (1.0h - smoothstep(0.0h,.45h,rows)) * .08h * fineness;
            frond = lerp(frond,frond * half3(1.28h,1.1h,.72h),smoothstep(.72h,1.0h,across) * .45h); frond = lerp(frond,half3(.62h,.44h,.17h),smoothstep(.93h,1.0h,along) * step(.55h,own) * .6h);
            frond *= lerp(.9h,1.1h,own); base = lerp(base,frond,leaf);

            // Canvas: broad brush marks along the length, a fine weave, darker in the seams and bleached where the sun lies on it.
            half3 brush = SAMPLE_TEXTURE2D(_Grain,sampler_Grain,input.wood.yx * float2(.23,.31)).rgb, thread = SAMPLE_TEXTURE2D(_Grain,sampler_Grain,input.wood.xy * float2(1.7,2.9)).rgb;
            half mark = (brush.r - .5h) * .34h + (thread.r - .5h) * .2h - brush.g * .1h;
            half3 canvas = base * (1.0h + mark) * lerp(half3(.60h,.57h,.62h),half3(1.06h,1.04h,1.0h),saturate(own * 1.5h)); canvas = lerp(canvas,dot(canvas,half3(.3h,.59h,.11h)) * half3(1.08h,1.02h,.92h),.10h + .14h * own);
            base = lerp(base,canvas,cloth);

            // Stone (3) and raked sand (4): blotches, brush marks across each other, fine cracks, pale lichen, moss towards the rim (w = 0).
            float2 rock = input.wood.xy;
            half3 broad = SAMPLE_TEXTURE2D(_Grain,sampler_Grain,mul(float2x2(.64,-.77,.77,.64),rock) * float2(.29,.41)).rgb, fine = SAMPLE_TEXTURE2D(_Grain,sampler_Grain,mul(float2x2(.8,.6,-.6,.8),rock) * float2(.9,1.1) + .37).rgb, dots = SAMPLE_TEXTURE2D(_Grain,sampler_Grain,mul(float2x2(.34,-.94,.94,.34),rock) * float2(1.3,2.2) + .71).rgb;
            half sand = step(3.5,input.wood.z), blotch = broad.r - .5h, stipple = (fine.r - .5h) * .5h + (dots.r - .5h) * .22h;
            half3 mineral = base * (1.0h + blotch * half3(.52h,.48h,.40h) + stipple * .8h) * (1.0h - fine.g * .30h) * lerp(.80h,1.04h,smoothstep(0.0h,.5h,own));
            mineral = lerp(mineral,half3(.80h,.79h,.70h),smoothstep(.12h,.3h,blotch + stipple * .6h) * .32h);
            mineral = lerp(mineral,half3(.40h,.47h,.19h) * (1.0h + stipple),smoothstep(.62h,.95h,1.0h - own + blotch * .9h + stipple * .5h) * .75h);
            half furrow = sin(length(rock) * 34.0) * .5h + .5h;
            half3 raked = base * (1.0h + stipple * .28h + blotch * .12h) * lerp(.83h,1.05h,furrow);
            base = lerp(base,lerp(mineral,raked,sand),stone);

            // Floor boards (6): calm and dull, broad soft streaks along the board, hardly any knots, each board a tone of its own.
            half3 soft = SAMPLE_TEXTURE2D_BIAS(_Grain,sampler_Grain,input.wood.xy * float2(.17,.95) + own * float2(3.1,7.7),1.2).rgb, hair = SAMPLE_TEXTURE2D(_Grain,sampler_Grain,input.wood.xy * float2(.5,2.3) + own * float2(5.3,1.9)).rgb;
            half3 floorTone = base * (1.0h + (soft.r - .5h) * half3(.42h,.44h,.46h) + (hair.r - .5h) * .13h) * (1.0h - soft.g * .12h) * lerp(half3(.90h,.885h,.88h),half3(1.07h,1.075h,1.08h),own);
            base = lerp(base,floorTone,plank);

            // Clay tiles (7): every tile fired a little differently, broad weathering over the whole roof, a little moss.
            half batch = frac(own * 7.31h);
            half3 wide_ = SAMPLE_TEXTURE2D_BIAS(_Grain,sampler_Grain,input.positionWS.xz * float2(.035,.06) + input.positionWS.y * .03,2.0).rgb, pore = SAMPLE_TEXTURE2D(_Grain,sampler_Grain,mul(float2x2(.8,.6,-.6,.8),input.wood.xy) * float2(1.5,1.9) + own * 9.0).rgb, drip = SAMPLE_TEXTURE2D(_Grain,sampler_Grain,input.wood.yx * float2(.5,1.3) + own * 3.0).rgb;
            half3 tile = base * lerp(.84h,1.12h,batch); tile = lerp(tile,base * half3(1.34h,1.12h,.95h),smoothstep(.86h,1.0h,own) * .5h); tile = lerp(tile,base * half3(.72h,.84h,.98h),smoothstep(.22h,0.0h,own) * .6h);
            tile *= 1.0h + (wide_.r - .5h) * .30h + (pore.r - .5h) * .07h + (drip.r - .5h) * .05h;
            half damp = smoothstep(.5h,.3h,wide_.r); tile = lerp(tile,tile * half3(.72h,.86h,.58h),damp * .5h);
            base = lerp(base,tile,clay);

            Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS),input.positionWS,half4(1,1,1,1));
            half facing = dot(n,sun.direction), lit = lerp(saturate(facing) * sun.shadowAttenuation,saturate(facing * .62h + .34h) * lerp(.55h,1.0h,sun.shadowAttenuation) + saturate(-facing) * .22h,max(cloth,leaf)); // light shines through cloth
            base = lerp(base,base * half3(1.12h,1.16h,.66h),leaf * saturate(-facing * 1.4h) * sun.shadowAttenuation);
            half3 light = sun.color * lit + SampleSH(n);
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
            return half4(MixFog(base * light,input.fog),_NP_Veil);
        }
        half4 DepthFrag(Varyings input) : SV_Target { return 0; }
        half4 NormalFrag(Varyings input) : SV_Target { return half4(normalize(input.normalWS),0); }
        ENDHLSL
        Pass
        {
            Name "PaintedWoodForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend [_NPSrc] [_NPDst], One OneMinusSrcAlpha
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
