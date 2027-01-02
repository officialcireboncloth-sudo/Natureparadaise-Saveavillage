Shader "Nature Paradise/Terrain Cliff"
{
    Properties
    {
        [MainTexture] _Rock ("Cliff albedo", 2D) = "white" {}
        [Normal] _RockNormal ("Cliff normal", 2D) = "bump" {}
        _RockMask ("Cliff mask", 2D) = "white" {}
        _Grass ("Grass albedo", 2D) = "white" {}
        [Normal] _GrassNormal ("Grass normal", 2D) = "bump" {}
        _GrassMask ("Grass mask", 2D) = "white" {}
        [ToggleUI] _TopGrass ("Grass on ledges", Float) = 1
        _RockSize ("Cliff tile (m)", Float) = 4
        _GrassSize ("Grass tile (m)", Float) = 2
        _IslandA ("Terrain A origin XZ and size XZ", Vector) = (205,131,320,320)
        _IslandB ("Terrain B origin XZ and size XZ", Vector) = (51.03846,445.83077,320,320)
        _IslandC ("Terrain C origin XZ and size XZ", Vector) = (-172.5,721.3,420,420)
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _ZWrite ("Depth write", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "CliffForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex CliffVertex
            #pragma fragment CliffFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Rock); SAMPLER(sampler_Rock);
            TEXTURE2D(_RockNormal);
            TEXTURE2D(_RockMask);
            TEXTURE2D(_Grass); SAMPLER(sampler_Grass);
            TEXTURE2D(_GrassNormal);
            TEXTURE2D(_GrassMask);
            CBUFFER_START(UnityPerMaterial)
                float4 _IslandA, _IslandB, _IslandC;
                float _RockSize, _GrassSize, _TopGrass;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 lightmapUV : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 terrainXZ : TEXCOORD2;
                half4 fogAndLight : TEXCOORD3;
                DECLARE_LIGHTMAP_OR_SH(lightmapUV, vertexSH, 4);
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float TerrainDistance(float2 p, float4 terrain)
            {
                float2 delta = p - clamp(p, terrain.xy, terrain.xy + terrain.zw);
                return dot(delta, delta);
            }

            Varyings CliffVertex(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o = (Varyings)0;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                // TerrainLit starts each island's splat UV at its own lower corner.
                float2 p = pos.positionWS.xz;
                float4 island = TerrainDistance(p, _IslandB) < TerrainDistance(p, _IslandA) ? _IslandB : _IslandA;
                if (TerrainDistance(p, _IslandC) < TerrainDistance(p, island))
                    island = _IslandC;
                o.terrainXZ = p - island.xy;
                o.fogAndLight = half4(ComputeFogFactor(pos.positionCS.z), VertexLighting(pos.positionWS, o.normalWS));
                OUTPUT_LIGHTMAP_UV(v.lightmapUV, unity_LightmapST, o.lightmapUV);
                OUTPUT_SH(o.normalWS, o.vertexSH);
                return o;
            }

            half4 CliffFragment(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n = normalize(i.normalWS);
                float2 uv = i.terrainXZ / _GrassSize;
                float3 tile = float3(i.terrainXZ.x, i.positionWS.y, i.terrainXZ.y) / _RockSize;
                // The same three projections and fourth-power weights as TerrainPulauCRockLit.
                half3 w = n * n;
                w *= w;
                w /= dot(w, half3(1,1,1));
                half3 rock = SAMPLE_TEXTURE2D(_Rock, sampler_Rock, tile.zy).rgb * w.x
                           + SAMPLE_TEXTURE2D(_Rock, sampler_Rock, tile.xz).rgb * w.y
                           + SAMPLE_TEXTURE2D(_Rock, sampler_Rock, tile.xy).rgb * w.z;
                half4 mask = SAMPLE_TEXTURE2D(_RockMask, sampler_Rock, tile.zy) * w.x
                           + SAMPLE_TEXTURE2D(_RockMask, sampler_Rock, tile.xz) * w.y
                           + SAMPLE_TEXTURE2D(_RockMask, sampler_Rock, tile.xy) * w.z;
                half2 dx = UnpackNormal(SAMPLE_TEXTURE2D(_RockNormal, sampler_Rock, tile.zy)).xy;
                half2 dy = UnpackNormal(SAMPLE_TEXTURE2D(_RockNormal, sampler_Rock, tile.xz)).xy;
                half2 dz = UnpackNormal(SAMPLE_TEXTURE2D(_RockNormal, sampler_Rock, tile.xy)).xy;
                half3 rockDetail = half3(0, dx.y, dx.x) * w.x + half3(dy.x, 0, dy.y) * w.y + half3(dz, 0) * w.z;
                half3 grass = SAMPLE_TEXTURE2D(_Grass, sampler_Grass, uv).rgb;
                half4 grassMask = SAMPLE_TEXTURE2D(_GrassMask, sampler_Grass, uv);
                half3 grassNormal = UnpackNormalScale(SAMPLE_TEXTURE2D(_GrassNormal, sampler_Grass, uv), 0.5h);
                half cover = _TopGrass * smoothstep(0.51h, 0.84h, n.y + (grassMask.b - 0.5h) * 0.12h);
                half3 detail = lerp(rockDetail, half3(grassNormal.x, 0, grassNormal.y), cover);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = lerp(rock, grass, cover);
                surface.occlusion = lerp(mask.g, 1.0h, cover);
                surface.metallic = lerp(mask.r, grassMask.r, cover);
                surface.smoothness = lerp(mask.a * 0.6782178h, grassMask.a * 0.3646037h, cover);
                surface.alpha = 1;
                surface.normalTS = half3(0,0,1);

                InputData data = (InputData)0;
                data.positionWS = i.positionWS;
                data.normalWS = normalize(n + detail - n * dot(n, detail));
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    data.shadowCoord = ComputeScreenPos(TransformWorldToHClip(i.positionWS));
                #else
                    data.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                #endif
                data.vertexLighting = i.fogAndLight.yzw;
                data.bakedGI = SAMPLE_GI(i.lightmapUV, i.vertexSH, data.normalWS);
                data.shadowMask = SAMPLE_SHADOWMASK(i.lightmapUV);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                half4 color = UniversalFragmentPBR(data, surface);
                color.rgb = MixFog(color.rgb, i.fogAndLight.x);
                return color;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
