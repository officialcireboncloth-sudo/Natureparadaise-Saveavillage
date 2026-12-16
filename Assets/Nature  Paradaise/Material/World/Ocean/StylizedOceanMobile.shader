Shader "Nature Paradise/World/Stylized Ocean Mobile"
{
    Properties
    {
        [MainColor] _ShallowColor ("Tepi Laut", Color) = (0.32, 0.72, 0.68, 1)
        _ShelfColor ("Laut Dangkal", Color) = (0.14, 0.52, 0.65, 1)
        _DeepColor ("Laut Dalam", Color) = (0.06, 0.25, 0.40, 1)
        _RippleColor ("Kilau Riak", Color) = (0.52, 0.78, 0.83, 1)
        _FoamColor ("Warna Buih", Color) = (0.82, 0.96, 0.91, 1)
        [NoScaleOffset] _WavePattern ("Pola Riak (R) dan Variasi (G)", 2D) = "gray" {}
        _WaveSize ("Ukuran Pola Riak (m)", Range(8, 80)) = 31
        _WaveSpeed ("Laju Riak (m/s)", Range(0, 3)) = 0.72
        _RippleStrength ("Kekuatan Riak", Range(0, 1)) = 0.16
        _FoamWidth ("Lebar Buih Pantai (m)", Range(0.8, 5)) = 2.7
        _FoamStrength ("Kekuatan Buih", Range(0, 1)) = 0.72
        _DeepAt ("Peralihan Laut Dalam (m)", Range(4, 10)) = 8.2
        [Header(Air Bening)]
        _ShoreAlpha ("Kebeningan di Tepi (0 = bening)", Range(0, 1)) = 0.08
        _ClearDepth ("Dasar Terlihat Sampai (m)", Range(0.5, 10)) = 7.0
        [Header(Pola Cahaya di Dasar)]
        _CausticColor ("Warna Pola Cahaya", Color) = (0.92, 1, 0.97, 1)
        _CausticStrength ("Kekuatan Pola Cahaya", Range(0, 1)) = 0.28
        _CausticSize ("Ukuran Pola Cahaya (m)", Range(0.5, 6)) = 1.3
        _CausticSpeed ("Laju Pola Cahaya", Range(0, 3)) = 0.9
        _CausticDepth ("Pola Cahaya Sampai Kedalaman (m)", Range(0.5, 8)) = 2.2
        [Header(Ombak dan Kilau)]
        _WashStrength ("Kekuatan Ombak ke Pantai", Range(0, 1)) = 0.85
        _SkyColor ("Pantulan Langit", Color) = (0.45, 0.74, 0.92, 1)
        _Reflection ("Kekuatan Pantulan", Range(0, 1)) = 0.14
        _Glint ("Kilau Matahari", Range(0, 2)) = 0.9
        _Sparkle ("Kerlip", Range(0, 1)) = 0.55
        _RingStrength ("Riak Pemain", Range(0, 1)) = 0.8
        _FogAmount ("Pengaruh Kabut Cuaca", Range(0, 1)) = 0.3
        [Header(Warna Dasar di Bawah Air)]
        _Absorption ("Serapan Warna per Meter (RGB)", Vector) = (1.5, 0.32, 0.26, 0)
        _AbsorptionStart ("Serapan di Garis Air (m)", Range(0, 1)) = 0.2
        [HideInInspector] _ShoreMap ("Kedalaman (R) dan Jarak Pantai (G)", 2D) = "white" {}
        [HideInInspector] _ShoreMapRect ("Asal XZ dan Skala Peta Pantai", Vector) = (0, 0, 1, 1)
        [HideInInspector] _ShoreMapRange ("Rentang Kedalaman, Jarak, -, Geser Jarak", Vector) = (12, 32, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent-60"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _ShallowColor;
            half4 _ShelfColor;
            half4 _DeepColor;
            half4 _RippleColor;
            half4 _FoamColor;
            float4 _ShoreMapRect;
            float4 _ShoreMapRange;
            float _WaveSize;
            float _WaveSpeed;
            float _FoamWidth;
            half _RippleStrength;
            half _FoamStrength;
            half _DeepAt;
            half4 _CausticColor;
            half4 _SkyColor;
            half _ShoreAlpha;
            half _ClearDepth;
            half _CausticStrength;
            float _CausticSize;
            float _CausticSpeed;
            half _CausticDepth;
            half _WashStrength;
            half _Reflection;
            half _Glint;
            half _Sparkle;
            half _RingStrength;
            half _FogAmount;
            half4 _Absorption;
            half _AbsorptionStart;
        CBUFFER_END

        TEXTURE2D(_ShoreMap);
        SAMPLER(sampler_ShoreMap);

        // x = water depth (m), y = distance to the waterline (m, negative on land).
        float2 OceanShore(float2 uv)
        {
            float2 raw = SAMPLE_TEXTURE2D(_ShoreMap, sampler_ShoreMap, saturate(uv)).rg;
            return raw * _ShoreMapRange.xy - float2(0.0, _ShoreMapRange.w);
        }

        // 1 where a river meets the sea, fading to 0 about 12 m up the river (baked from the river meshes).
        half OceanRiver(float2 uv) { return SAMPLE_TEXTURE2D(_ShoreMap, sampler_ShoreMap, saturate(uv)).b; }

        float OceanDepth(float2 shore)
        {
            // Offshore distance smooths the depth at the edge of each rectangular Terrain tile.
            float away = max(shore.y, 0.0);
            return clamp(shore.x, away * 0.30, 0.38 + away * 0.57);
        }

        TEXTURE2D(_WavePattern);
        SAMPLER(sampler_WavePattern);

        // Metres the visible waterline sits out from where the sea plane meets the sand. Varying it along the
        // coast scallops the edge like the reference instead of following the terrain's smooth contour, and the
        // swash moves it up and back. Between the two lines lies wet sand.
        // Swell cycles since start: one swell reaches the shore per cycle, about every 7 seconds.
        float OceanSwellClock() { return _Time.y * (0.1 + _WaveSpeed * 0.06); }

        float OceanEdge(float3 positionWS)
        {
            float2 coastUV = positionWS.xz / (_WaveSize * 2.6);
            half coast = SAMPLE_TEXTURE2D(_WavePattern, sampler_WavePattern, coastUV + _Time.y * 0.004).g;
            half scallop = SAMPLE_TEXTURE2D(_WavePattern, sampler_WavePattern, positionWS.xz / 9.0 + _Time.y * 0.012).g;
            half lobes = SAMPLE_TEXTURE2D(_WavePattern, sampler_WavePattern, positionWS.zx / 3.7 - _Time.y * 0.02).g;
            // Run-up: each swell that reaches the beach pushes the water quickly up the sand, then it slides
            // back slowly until the next one. Same timing as the swells in the forward pass.
            float arrival = frac(OceanSwellClock() - coast * 0.7);
            half runUp = smoothstep(0.0h, 0.16h, (half)arrival) * (1.0h - smoothstep(0.22h, 0.95h, (half)arrival));
            return 0.25 + scallop * 0.8 + lobes * 0.3 + (1.0 - runUp) * 1.4;
        }

        // Inside a river mouth the sea runs a few metres up the channel instead of stopping short of it, so the
        // river and the sea meet as one body of water.
        float OceanEdge(float3 positionWS, half river)
        {
            return lerp(OceanEdge(positionWS), -4.0, smoothstep(0.25h, 0.7h, river));
        }
        ENDHLSL

        Pass
        {
            // Drawn first: tints the seabed seen through the water. Water soaks up red quickly, so sand in the
            // shallows turns aqua-green, as in the reference, instead of grey under a thin blue layer.
            Name "OceanSeabedTint"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Back
            Blend DstColor Zero
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex TintVertex
            #pragma fragment TintFragment

            struct TintAttributes { float3 positionOS : POSITION; };
            struct TintVaryings { float4 positionCS : SV_POSITION; float2 shoreUV : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            TintVaryings TintVertex(TintAttributes input)
            {
                TintVaryings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.shoreUV = (output.positionWS.xz - _ShoreMapRect.xy) * _ShoreMapRect.zw;
                return output;
            }

            half4 TintFragment(TintVaryings input) : SV_Target
            {
                float2 shore = OceanShore(input.shoreUV);
                float fromEdge = shore.y - OceanEdge(input.positionWS, OceanRiver(input.shoreUV));
                if (fromEdge < 0.0)
                {
                    // Wet sand behind the waterline: darker near the water, fading out where the sea plane
                    // meets the terrain so no line shows there.
                    half wet = smoothstep(0.0h, 0.5h, (half)shore.y) * lerp(0.55h, 1.0h, smoothstep(-1.2h, 0.0h, (half)fromEdge));
                    return half4(lerp(half3(1.0h, 1.0h, 1.0h), half3(0.74h, 0.76h, 0.78h), wet), 1.0h);
                }
                float depth = OceanDepth(shore);
                half3 keep = exp(-_Absorption.rgb * (half)(depth + _AbsorptionStart) * smoothstep(0.0h, 0.4h, (half)fromEdge));
                return half4(keep * lerp(0.82h, 1.0h, smoothstep(0.0h, 0.6h, (half)fromEdge)), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "OceanForward"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Back
            // Shallow water lets the seabed show through; deep water is fully opaque. Premultiplied alpha.
            Blend One OneMinusSrcAlpha
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex OceanVertex
            #pragma fragment OceanFragment
            #pragma multi_compile_fog

            #include "../WaterCommon.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 waveUV : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float2 shoreUV : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings OceanVertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.shoreUV = (output.positionWS.xz - _ShoreMapRect.xy) * _ShoreMapRect.zw;
                output.fog = ComputeFogFactor(output.positionCS.z);

                float2 xz = output.positionWS.xz / _WaveSize;
                float phase = _Time.y * _WaveSpeed / _WaveSize;
                // Different directions, scale and drift keep the two patterns from lining up.
                output.waveUV.xy = float2(dot(xz, float2(0.92, 0.39)), dot(xz, float2(-0.39, 0.92)))
                    + frac(phase * float2(0.27, -1.0));
                output.waveUV.zw = float2(dot(xz, float2(0.33, -1.29)), dot(xz, float2(1.29, 0.33)))
                    + float2(0.37, 0.58) + frac(phase * float2(-0.43, 0.61));
                return output;
            }

            half4 OceanFragment(Varyings input) : SV_Target
            {
                float2 shore = OceanShore(input.shoreUV);
                half2 broad = SAMPLE_TEXTURE2D(_WavePattern, sampler_WavePattern, input.waveUV.xy).rg;
                half2 detail = SAMPLE_TEXTURE2D(_WavePattern, sampler_WavePattern, input.waveUV.zw).rg;

                float depth = OceanDepth(shore);
                // A narrow turquoise band at the beach, then quickly deep blue, as in a cartoon sea.
                half3 water = lerp(_ShallowColor.rgb, _ShelfColor.rgb, smoothstep(0.05, 1.7, depth));
                water = lerp(water, _DeepColor.rgb, smoothstep(1.2, _DeepAt, depth));

                half detailFade = 1.0h - smoothstep(75.0, 235.0, distance(GetCameraPositionWS(), input.positionWS));
                half breakup = broad.g * 0.63h + detail.g * 0.37h;
                water *= lerp(0.92h, 1.07h, breakup);
                // Crisp wave lines, fading at a distance and at low angles where the pattern smears into patches.
                half3 view = SafeNormalize(GetWorldSpaceViewDir(input.positionWS));
                half steep = smoothstep(0.25h, 0.75h, view.y);
                half ripple = (broad.r * 0.48h + detail.r * 0.52h) * lerp(0.31h, 0.96h, broad.g);
                // Thin bright lines along the ridge of the pattern rather than filled patches.
                // Small white curls like the reference: the pattern's thin squiggles (red channel) at about a quarter
                // of the wave size, two drifting layers, shown in patches so they don't tile evenly.
                float2 fineXZ = input.positionWS.xz / (_WaveSize * 0.24);
                float finePhase = _Time.y * _WaveSpeed / (_WaveSize * 0.24);
                half fineA = SAMPLE_TEXTURE2D(_WavePattern, sampler_WavePattern, fineXZ + float2(0.13, -0.31) * finePhase).r;
                half fineB = SAMPLE_TEXTURE2D(_WavePattern, sampler_WavePattern, fineXZ.yx * 0.83 + float2(-0.27, 0.19) * finePhase + 0.41).r;
                half rippleLines = smoothstep(0.5h, 0.8h, max(fineA, fineB * 0.9h))
                    * smoothstep(0.35h, 0.7h, broad.g)
                    * smoothstep(0.8h, 2.2h, (half)depth);
                // Darker troughs between the lines give the deep water its cartoon texture.
                water *= lerp(0.82h, 1.0h, smoothstep(0.15h, 0.45h, ripple));
                water = lerp(water, _RippleColor.rgb, rippleLines * _RippleStrength * detailFade * lerp(0.5h, 1.0h, steep));

                // Sunlight patterns on the sandy bottom of the shallows, added as light on the seabed.
                half shallow = (1.0h - smoothstep(0.2h, _CausticDepth, (half)depth)) * detailFade;
                half caustic = 0.0h;
                [branch] if (shallow > 0.01h)
                    caustic = NPWaterCausticsLayered(input.positionWS.xz, broad.gr, _CausticSize, _Time.y * _CausticSpeed) * shallow;

                // Sky colour at grazing angles.
                half3 normal = NPWaterNormal(broad, detail, 0.55h);
                half4 light = NPWaterLight(normal, input.positionWS);
                water = lerp(water, _SkyColor.rgb, saturate(light.a * _Reflection + 0.06h * _Reflection));

                // Shore foam, as in a breaking wave: a bright line at the waterline, lacy froth behind it
                // that thins into bubbles, a second foam line that runs up the beach and back, and swells that
                // roll in from the sea and break into foam. Slow noise along the coast keeps all of them uneven:
                // waves arrive in sets and break in pieces, never as one straight line.
                float2 coastUV = input.positionWS.xz / (_WaveSize * 2.6);
                half coastA = SAMPLE_TEXTURE2D(_WavePattern, sampler_WavePattern, coastUV + _Time.y * 0.004).g;
                half coastB = SAMPLE_TEXTURE2D(_WavePattern, sampler_WavePattern, coastUV.yx * 1.7 + 0.37 - _Time.y * 0.006).g;
                half coast = coastA * 0.6h + coastB * 0.4h;
                // Everything at the shore is measured from the scalloped waterline, not the terrain contour.
                half river = OceanRiver(input.shoreUV);
                float metres = shore.y - OceanEdge(input.positionWS, river);
                clip(metres + 0.02);
                float surf = metres / _FoamWidth;
                float uneven = surf + (coast - 0.5) * 0.9 + (broad.g - 0.5) * 0.3 + (detail.g - 0.5) * 0.14;
                float2 frothXZ = input.positionWS.xz + (float2(broad.g, detail.g) - 0.5) * 0.6;
                // Foam only in really shallow water: deeper spots far from land are not surf.
                half surfZone = 1.0h - smoothstep(0.5h, 1.2h, (half)depth);
                half patch = smoothstep(0.30h, 0.70h, detail.g * 0.6h + broad.r * 0.4h);

                // Waterline: a thin wet edge whose width changes along the coast.
                half edgeWidth = lerp(0.03h, 0.10h, coast);
                half edgeLine = (1.0h - smoothstep(edgeWidth, edgeWidth + 0.05h, (half)uneven))
                    * smoothstep(-0.22h, -0.08h, (half)uneven);
                half frothFill = (1.0h - smoothstep(0.02, lerp(0.25, 0.6, coast), uneven)) * lerp(0.55h, 1.0h, patch);
                half froth = NPWaterFroth(frothXZ, 0.42, _Time.y * 0.6, frothFill)
                    * smoothstep(0.0h, 0.12h, frothFill) * surfZone;

                // Swash: runs up and back, each stretch of coast in its own rhythm.
                float rhythm = _Time.y * (0.55 + _WaveSpeed * 0.6) + coast * 9.0;
                float swash = 0.5 + 0.5 * sin(rhythm);
                float washAt = 0.08 + 0.5 * swash * swash;
                float behind = uneven - washAt;
                half washFill = (1.0h - smoothstep(0.0, 0.25, behind)) * smoothstep(-0.03, 0.0, behind)
                    * (1.0h - smoothstep(0.55, 1.0, surf)) * (0.5h + 0.5h * swash);
                half wash = NPWaterFroth(frothXZ * 1.07 + 3.1, 0.38, _Time.y * 0.8, washFill * lerp(0.6h, 1.0h, patch))
                    * smoothstep(0.0h, 0.15h, washFill) * _WashStrength * surfZone;

                // Rolling swells: fronts that travel toward the shore, bent by the coast noise, sharp on their
                // shoreward face with foam trailing out to sea. They grow as they near the beach and break into
                // froth in the last metres. Each set breaks only where the slow noise allows.
                float swellPhase = metres / 9.0 - OceanSwellClock() + coast * 0.7 + broad.g * 0.12;
                float swellF = frac(swellPhase);
                half swellSet = smoothstep(0.40h, 0.66h, SAMPLE_TEXTURE2D(_WavePattern, sampler_WavePattern,
                    coastUV * 0.8 + float2(0.21, -0.13) * floor(swellPhase) + _Time.y * 0.01).g);
                half swellZone = smoothstep(22.0h, 10.0h, (half)metres) * smoothstep(0.3h, 1.6h, (half)metres);
                // A solid crest on the shoreward side, then a foam trail that thins out to sea.
                half crestLine = (1.0h - smoothstep(0.03h, lerp(0.14h, 0.30h, 1.0h - swellZone), (half)swellF))
                    * smoothstep(1.0h, 0.975h, (half)swellF);
                half swellFill = crestLine * swellSet * swellZone;
                half swellFoam = NPWaterFroth(frothXZ * 0.93 + 11.7, 0.5, _Time.y * 0.9, saturate(swellFill * 1.05h))
                    * smoothstep(0.03h, 0.2h, swellFill);
                // The wave face is lighter water just ahead of the crest, the trough behind it a little darker.
                // Rising face of the swell (just shoreward of the crest): light comes through the thin water and
                // it turns a brighter, greener turquoise; a dark trough lies ahead of it and a smooth back behind.
                half swellBody = swellZone * lerp(0.45h, 1.0h, swellSet);
                half face = (1.0h - smoothstep(0.0h, 0.32h, (half)(1.0 - swellF))) * smoothstep(1.0h, 0.97h, (half)swellF) * swellBody;
                half ahead = smoothstep(0.55h, 0.68h, (half)swellF) * (1.0h - smoothstep(0.68h, 0.85h, (half)swellF)) * swellBody;
                half backSide = smoothstep(0.03h, 0.12h, (half)swellF) * (1.0h - smoothstep(0.12h, 0.45h, (half)swellF)) * swellBody;
                water = lerp(water, water * half3(1.05h, 1.38h, 1.22h) + half3(0.03h, 0.06h, 0.04h), face * 0.85h);
                water *= 1.0h - ahead * 0.16h + backSide * 0.06h;

                half lip = max(max(edgeLine * surfZone, froth), swellFoam * surfZone + swellFoam * (1.0h - surfZone) * 0.8h);
                half rings = NPWaterRings(input.positionWS.xz, _Time.y) * _RingStrength;
                // River mouths are calmer: the river water pushes the breakers back.
                half foam = saturate(max(lip * _FoamStrength, wash) * (1.0h - smoothstep(0.02h, 0.45h, river) * 0.85h) + rings) * detailFade;

                half3 daylight = NPWaterDaylight(0.42h);
                water = NPWaterSaturate(water, 1.0h) * daylight;
                half sunUp = saturate(_MainLightPosition.y * 4.0h);
                half twinkle = NPWaterSparkle(broad, detail) * _Sparkle * detailFade * sunUp;
                half3 shine = light.rgb * _Glint + _MainLightColor.rgb * twinkle;

                // Premultiplied: the water body covers the seabed by alpha, while caustics and glints add
                // light on top, so very shallow water stays clear instead of turning milky.
                // Clear over a wide band: by depth, and also by distance so steep beaches keep a see-through strip.
                half clear = smoothstep(0.0h, _ClearDepth, (half)depth) * sqrt(smoothstep(0.0h, 20.0h, (half)max(metres, 0.0)));
                half alpha = lerp(_ShoreAlpha, 1.0h, clear * clear * (3.0h - 2.0h * clear));
                alpha = saturate(alpha + light.a * 0.12h + face * 0.35h);
                half3 color = water * alpha + shine
                    + _CausticColor.rgb * daylight * (caustic * _CausticStrength * (1.0h - alpha * 0.6h));
                half3 foamColor = _FoamColor.rgb * daylight;
                color = lerp(color, foamColor, foam);
                alpha = lerp(alpha, 1.0h, foam);

#if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                if (IsFogEnabled())
                {
                    half fogKeep = lerp(1.0h, ComputeFogIntensity(input.fog), _FogAmount);
                    color = color * fogKeep + unity_FogColor.rgb * alpha * (1.0h - fogKeep);
                }
#endif
                return half4(color, alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Back
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment

            float4 DepthVertex(float3 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS);
            }

            float DepthFragment(float4 positionCS : SV_POSITION) : SV_Target
            {
                return positionCS.z;
            }
            ENDHLSL
        }
    }

    Fallback Off
}

