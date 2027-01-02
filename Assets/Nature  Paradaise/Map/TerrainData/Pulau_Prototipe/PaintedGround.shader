// The ground of Pulau C as if painted by hand: noise (NoiseLukis, made by PulauPrototipe.Paint.cs) gives patches of colour, brush marks and wavy path edges.
Shader "Nature Paradise/World/Painted Ground"
{
    Properties
    {
        [HideInInspector] [ToggleUI] _EnableHeightBlend("EnableHeightBlend", Float) = 0.0
        _HeightTransition("Height Transition", Range(0, 1.0)) = 0.0
        // Layer count is passed down to guide height-blend enable/disable, due
        // to the fact that heigh-based blend will be broken with multipass.
        [HideInInspector] [PerRendererData] _NumLayersCount ("Total Layer Count", Float) = 1.0

        // set by terrain engine
        [HideInInspector] _Control("Control (RGBA)", 2D) = "red" {}
        [HideInInspector] _Splat3("Layer 3 (A)", 2D) = "grey" {}
        [HideInInspector] _Splat2("Layer 2 (B)", 2D) = "grey" {}
        [HideInInspector] _Splat1("Layer 1 (G)", 2D) = "grey" {}
        [HideInInspector] _Splat0("Layer 0 (R)", 2D) = "grey" {}
        [HideInInspector] _Normal3("Normal 3 (A)", 2D) = "bump" {}
        [HideInInspector] _Normal2("Normal 2 (B)", 2D) = "bump" {}
        [HideInInspector] _Normal1("Normal 1 (G)", 2D) = "bump" {}
        [HideInInspector] _Normal0("Normal 0 (R)", 2D) = "bump" {}
        [HideInInspector] _Mask3("Mask 3 (A)", 2D) = "grey" {}
        [HideInInspector] _Mask2("Mask 2 (B)", 2D) = "grey" {}
        [HideInInspector] _Mask1("Mask 1 (G)", 2D) = "grey" {}
        [HideInInspector] _Mask0("Mask 0 (R)", 2D) = "grey" {}
        [HideInInspector][Gamma] _Metallic0("Metallic 0", Range(0.0, 1.0)) = 0.0
        [HideInInspector][Gamma] _Metallic1("Metallic 1", Range(0.0, 1.0)) = 0.0
        [HideInInspector][Gamma] _Metallic2("Metallic 2", Range(0.0, 1.0)) = 0.0
        [HideInInspector][Gamma] _Metallic3("Metallic 3", Range(0.0, 1.0)) = 0.0
        [HideInInspector] _Smoothness0("Smoothness 0", Range(0.0, 1.0)) = 0.5
        [HideInInspector] _Smoothness1("Smoothness 1", Range(0.0, 1.0)) = 0.5
        [HideInInspector] _Smoothness2("Smoothness 2", Range(0.0, 1.0)) = 0.5
        [HideInInspector] _Smoothness3("Smoothness 3", Range(0.0, 1.0)) = 0.5

        // used in fallback on old cards & base map
        [HideInInspector] _MainTex("BaseMap (RGB)", 2D) = "grey" {}
        [HideInInspector] _BaseColor("Main Color", Color) = (1,1,1,1)

        [HideInInspector] _TerrainHolesTexture("Holes Map (RGB)", 2D) = "white" {}

        [NoScaleOffset] _Paint("Painted Noise", 2D) = "gray" {}
        _Flat("Flatness of Textures", Range(0,1)) = .6
        [ToggleUI] _EnableInstancedPerPixelNormal("Enable Instanced per-pixel normal", Float) = 1.0
    }

    HLSLINCLUDE

    #pragma multi_compile_fragment __ _ALPHATEST_ON

    ENDHLSL

    SubShader
    {
        Tags { "Queue" = "Geometry-100" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "False" "TerrainCompatible" = "True"}

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0

            #pragma vertex SplatmapVert
            #pragma fragment CliffTerrainFragment

            #define _METALLICSPECGLOSSMAP 1
            #define _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A 1

            // -------------------------------------
            // Universal Pipeline keywords
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            // -------------------------------------
            // Unity defined keywords
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #pragma multi_compile _ DYNAMICLIGHTMAP_ON
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ DEBUG_DISPLAY
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap

            #pragma shader_feature_local_fragment _TERRAIN_BLEND_HEIGHT
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _MASKMAP
            // Sample normal in pixel shader when doing instancing
            #pragma shader_feature_local _TERRAIN_INSTANCED_PERPIXEL_NORMAL

            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitPasses.hlsl"

            SAMPLER(sampler_Splat3);
            TEXTURE2D(_Paint); SAMPLER(sampler_Paint);
            half _Flat;
            #include "PaintedNoise.hlsl"

            // A layer gets a clear, wavy edge instead of a blurred one.
            half Crisp(half amount, half wave, half soft) { half e = amount + (wave - .5h) * 2.6h * amount * (1.0h - amount); return smoothstep(.5h - soft, .5h + soft, e); }

            half3 CliffProjectionDelta(Varyings input, half3 normalWS, half rockWeight)
            {
                half3 blend = abs(normalWS);
                blend *= blend;
                blend *= blend;
                blend /= max(dot(blend, 1.0h), 0.001h);

                // Match the vertical repeat to the painted rock layer's horizontal repeat in metres.
                float rockRepeatY = 0.25;
            #if defined(UNITY_INSTANCING_ENABLED)
                rockRepeatY = _Splat3_ST.y * _TerrainHeightmapRecipSize.w / _TerrainHeightmapScale.z;
            #endif
                float3 tile = float3(input.uvSplat23.z, input.positionWS.y * rockRepeatY, input.uvSplat23.w);
                float3 dx = ddx(tile);
                float3 dy = ddy(tile);
                half3 delta = 0.0h;
                UNITY_BRANCH
                if (rockWeight > 0.015h && blend.y < 0.985h)
                {
                    half3 top = SAMPLE_TEXTURE2D_GRAD(_Splat3, sampler_Splat0, tile.xz, dx.xz, dy.xz).rgb;
                    half3 sideX = SAMPLE_TEXTURE2D_GRAD(_Splat3, sampler_Splat3, tile.zy, dx.zy, dy.zy).rgb;
                    half3 sideZ = SAMPLE_TEXTURE2D_GRAD(_Splat3, sampler_Splat3, tile.xy, dx.xy, dy.xy).rgb;
                    delta = (sideX - top) * blend.x + (sideZ - top) * blend.z;
                    delta *= smoothstep(0.015h, 0.07h, rockWeight);
                }
                return delta * rockWeight * _DiffuseRemapScale3.rgb;
            }

            void CliffTerrainFragment(
                Varyings input,
                out half4 outColor : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out float4 outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            #ifdef _ALPHATEST_ON
                ClipHoles(input.uvMainAndLM.xy);
            #endif

                half4 hasMask = half4(_LayerHasMask0, _LayerHasMask1, _LayerHasMask2, _LayerHasMask3);
                half4 masks[4];
                ComputeMasks(masks, hasMask, input);
                float2 splatUV = (input.uvMainAndLM.xy * (_Control_TexelSize.zw - 1.0) + 0.5) * _Control_TexelSize.xy;
                half4 control = SAMPLE_TEXTURE2D(_Control, sampler_Control, splatUV);
                half alpha = dot(control, 1.0h);
                half4 near = SAMPLE_TEXTURE2D(_Paint, sampler_Paint, input.positionWS.xz * .23);
                half2 land = NP_Broad(input.positionWS.xz);
                half wave = near.b * .65h + land.y * .35h, before = control.g;
                // The road fades into the lawn in brush marks; no hard line.
                half brushed = control.g + ((near.g - .5h) * .5h + (wave - .5h) * .55h + near.a * .22h) * saturate(control.g * 5.0h) * saturate((1.0h - control.g) * 3.0h);
                half path = smoothstep(.2h, .8h, brushed), others = (1.0h - path) / max(1.0h - control.g, .001h);
                control.rba *= others; control.g = path;
                half beach = control.b / max(control.r + control.b, .001h), shore = Crisp(beach, wave, .2h), both = control.r + control.b;
                control.r = both * (1.0h - shore); control.b = both * shore;
            #ifdef _TERRAIN_BLEND_HEIGHT
                if (_NumLayersCount <= 4)
                    HeightBasedSplatModify(control, masks);
            #endif

                half3 normalTS = half3(0, 0, 1);
                half weight;
                half4 diffuse;
                half4 smoothness;
                SplatmapMix(input.uvMainAndLM, input.uvSplat01, input.uvSplat23,
                            control, weight, diffuse, smoothness, normalTS);

                // Less picture, more paint.
                half3 calm = control.r * SAMPLE_TEXTURE2D_LOD(_Splat0, sampler_Splat0, input.uvSplat01.xy, 7).rgb * _DiffuseRemapScale0.rgb
                           + control.g * SAMPLE_TEXTURE2D_LOD(_Splat1, sampler_Splat0, input.uvSplat01.zw, 7).rgb * _DiffuseRemapScale1.rgb
                           + control.b * SAMPLE_TEXTURE2D_LOD(_Splat2, sampler_Splat0, input.uvSplat23.xy, 7).rgb * _DiffuseRemapScale2.rgb;
                half3 rock = control.a * SAMPLE_TEXTURE2D(_Splat3, sampler_Splat0, input.uvSplat23.zw).rgb * _DiffuseRemapScale3.rgb;
                diffuse.rgb = lerp(diffuse.rgb, calm + rock, _Flat);
                half rim = path * (1.0h - path), fringe = smoothstep(.02h, .4h, before) * (1.0h - path);
                half3 lawn = NP_LawnTone(land) * (1.0h + (near.a - .25h) * .1h);
                half3 dirt = lerp(half3(.91h, .87h, .83h), half3(1.1h, 1.1h, 1.07h), NP_Step(land.x, near.g)) * lerp(half3(1,1,1), half3(.93h, .86h, .74h), rim * 4.0h);
                dirt *= 1.0h + (near.r - .5h) * .13h;
                half3 beachTone = lerp(half3(.95h, .94h, .93h), half3(1.05h, 1.04h, 1.0h), NP_Step(land.x, near.g));
                diffuse.rgb *= control.r * lawn * lerp(half3(1,1,1), half3(1.1h, 1.06h, .86h), fringe) + control.g * dirt + control.b * beachTone + control.a * (.86h + .2h * near.g);

                InputData surface;
                InitializeInputData(input, normalTS, surface);
                SetupTerrainDebugTextureData(surface, input.uvMainAndLM.xy);

                half3 albedo = diffuse.rgb + CliffProjectionDelta(input, surface.normalWS, control.a);
                half4 metallic = lerp(half4(_Metallic0, _Metallic1, _Metallic2, _Metallic3),
                                      half4(masks[0].r, masks[1].r, masks[2].r, masks[3].r), hasMask);
                smoothness = lerp(smoothness, half4(masks[0].a, masks[1].a, masks[2].a, masks[3].a), hasMask);
                half4 occlusion = half4(_MaskMapRemapScale0.g + _MaskMapRemapOffset0.g,
                                        _MaskMapRemapScale1.g + _MaskMapRemapOffset1.g,
                                        _MaskMapRemapScale2.g + _MaskMapRemapOffset2.g,
                                        _MaskMapRemapScale3.g + _MaskMapRemapOffset3.g);
                occlusion = lerp(occlusion, half4(masks[0].g, masks[1].g, masks[2].g, masks[3].g), hasMask);

                half surfaceMetallic = dot(control, metallic);
                half surfaceSmoothness = dot(control, smoothness);
                half surfaceOcclusion = dot(control, occlusion);
            #if defined(_DBUFFER)
                half3 specular = 0.0h;
                ApplyDecal(input.clipPos, albedo, specular, surface.normalWS,
                           surfaceMetallic, surfaceOcclusion, surfaceSmoothness);
            #endif
                InitializeBakedGIData(input, surface);
                half4 color = UniversalFragmentPBR(surface, albedo, surfaceMetallic, half3(0, 0, 0),
                                                   surfaceSmoothness, surfaceOcclusion, half3(0, 0, 0), alpha);
                SplatmapFinalColor(color, surface.fogCoord);
                outColor = half4(color.rgb, 1.0h);
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = float4(EncodeMeshRenderingLayer(GetMeshRenderingLayer()), 0, 0, 0);
            #endif
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Terrain/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Terrain/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Terrain/Lit/DepthNormals"
        UsePass "Universal Render Pipeline/Terrain/Lit/SceneSelectionPass"
        UsePass "Universal Render Pipeline/Terrain/Lit/Meta"
        UsePass "Hidden/Nature/Terrain/Utilities/PICKING"
    }
    Dependency "AddPassShader" = "Hidden/Universal Render Pipeline/Terrain/Lit (Add Pass)"
    Dependency "BaseMapShader" = "Hidden/Universal Render Pipeline/Terrain/Lit (Base Pass)"
    Dependency "BaseMapGenShader" = "Hidden/Universal Render Pipeline/Terrain/Lit (Basemap Gen)"

    CustomEditor "UnityEditor.Rendering.Universal.TerrainLitShaderGUI"

    Fallback "Hidden/Universal Render Pipeline/FallbackError"
}
