#ifndef NP_WATER_COMMON_INCLUDED
#define NP_WATER_COMMON_INCLUDED

// Shared cartoon-water effects for the ocean, still water (lakes, marsh) and river shaders:
// light caustics in shallow water, sun glints and twinkles, a sky tint at grazing angles,
// and the expanding rings written by WaterRipples.cs.

// xz = world position, z = start time (_Time.y), w = strength. Must match WaterRipples.Count.
#define NP_WATER_RIPPLES 8
float4 _NPWaterRipples[NP_WATER_RIPPLES];

float2 NPWaterHash2(float2 p)
{
    p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
    return frac(sin(p) * 43758.5453);
}

// Bright lines along the borders of slowly drifting cells, like sunlight focused by waves.
half NPWaterCaustics(float2 xz, float size, float time)
{
    float2 p = xz / size;
    float2 cell = floor(p);
    float2 local = frac(p);
    float nearest = 8.0;
    float second = 8.0;
    [unroll] for (int y = -1; y <= 1; y++)
    {
        [unroll] for (int x = -1; x <= 1; x++)
        {
            float2 offset = float2(x, y);
            float2 seed = NPWaterHash2(cell + offset);
            float2 site = offset + 0.5 + 0.40 * sin(time + 6.2831 * seed);
            float2 delta = site - local;
            float d = dot(delta, delta);
            second = d < nearest ? nearest : min(second, d);
            nearest = min(nearest, d);
        }
    }
    float edge = sqrt(second) - sqrt(nearest);
    return (half)(1.0 - smoothstep(0.015, 0.13, edge));
}

// Foam froth: bubbles separated by foam walls. fill 0 = no foam, 1 = solid foam; in between the
// walls thicken until the bubbles close up, like the lacy foam left by a breaking wave.
half NPWaterFroth(float2 xz, float size, float time, half fill)
{
    float2 p = xz / size;
    float2 cell = floor(p);
    float2 local = frac(p);
    float nearest = 8.0;
    float second = 8.0;
    float hole = 0.0;
    [unroll] for (int y = -1; y <= 1; y++)
    {
        [unroll] for (int x = -1; x <= 1; x++)
        {
            float2 offset = float2(x, y);
            float2 seed = NPWaterHash2(cell + offset);
            float2 site = offset + 0.5 + 0.38 * sin(time + 6.2831 * seed);
            float2 delta = site - local;
            float d = dot(delta, delta);
            second = d < nearest ? nearest : min(second, d);
            if (d < nearest) hole = seed.x;
            nearest = min(nearest, d);
        }
    }
    float edge = sqrt(second) - sqrt(nearest);
    // Round holes: the walls stay thick, dense foam closes some holes, and thin foam drops whole
    // bubbles (by each cell's own random value) instead of thinning the walls into cracks.
    float wall = 0.10 + fill * 0.20;
    float foam = (1.0 - smoothstep(wall, wall + 0.08, edge));
    foam = max(foam, step(hole, fill * 0.4 - 0.12));
    foam *= smoothstep(hole * 0.7, hole * 0.7 + 0.15, fill);
    return (half)(foam * step(0.02, fill));
}

// Two overlapping caustic layers, bent by the wave pattern so the lines wobble.
half NPWaterCausticsLayered(float2 xz, half2 warp, float size, float time)
{
    float2 bent = xz + (float2(warp) - 0.5) * size * 0.45;
    half a = NPWaterCaustics(bent, size, time);
    half b = NPWaterCaustics(bent * 1.31 + float2(17.3, 9.1), size, time * 1.23 + 1.7);
    return saturate(max(a, b * 0.8h) + a * b);
}

// A surface normal tilted by the two wave pattern samples.
half3 NPWaterNormal(half2 broad, half2 detail, half tilt)
{
    half2 slope = (half2(broad.r, broad.g) - half2(detail.g, detail.r)) * tilt;
    return normalize(half3(slope.x, 1.0h, slope.y));
}

// rgb: sun glint colour to add. a: fresnel (0 looking straight down, 1 at the horizon).
half4 NPWaterLight(half3 normal, float3 positionWS)
{
    half3 view = SafeNormalize(GetWorldSpaceViewDir(positionWS));
    half3 sun = _MainLightPosition.xyz;
    half3 halfway = SafeNormalize(sun + view);
    half highlight = pow(saturate(dot(normal, halfway)), 220.0h);
    half glint = smoothstep(0.30h, 0.70h, highlight);
    half fresnel = 1.0h - saturate(dot(normal, view));
    fresnel *= fresnel;
    fresnel *= fresnel;
    half sunUp = saturate(sun.y * 4.0h);
    return half4(_MainLightColor.rgb * (glint * sunUp), fresnel);
}

// Dims the water for night and bad weather while keeping its own hue, so rain makes it darker, not grey.
half3 NPWaterDaylight(half floorLevel)
{
    half3 light = saturate(_MainLightColor.rgb);
    half luma = dot(light, half3(0.30h, 0.59h, 0.11h));
    half3 hue = lerp(half3(1.0h, 1.0h, 1.0h), light / max(luma, 0.05h), 0.2h);
    return saturate((floorLevel + (1.0h - floorLevel) * luma) * hue);
}

// Weather fog on the water, scaled by amount (0 = none, 1 = like the land). The camera looks at the sea
// from far away at a low angle, so full fog turns the whole sea grey-lavender in rain.
half3 NPWaterFog(half3 color, half fogFactor, half amount)
{
#if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
    if (IsFogEnabled())
    {
        half intensity = lerp(1.0h, ComputeFogIntensity(fogFactor), amount);
        color = color * intensity + unity_FogColor.rgb * (1.0h - intensity);
    }
#endif
    return color;
}

// Pushes a colour away from grey.
half3 NPWaterSaturate(half3 color, half amount)
{
    half luma = dot(color, half3(0.30h, 0.59h, 0.11h));
    return max(0.0h, lerp(luma.xxx, color, amount));
}

// Small twinkles where the crests of the two wave layers cross; they drift with the waves,
// so they show even from the top-down camera where mirror glints are rare.
half NPWaterSparkle(half2 broad, half2 detail)
{
    half crossing = broad.r * detail.r;
    return smoothstep(0.50h, 0.72h, crossing) * smoothstep(0.35h, 0.65h, broad.g);
}

// Rings spreading from where the player wades, a line is cast or something splashes.
half NPWaterRings(float2 xz, float time)
{
    half rings = 0.0h;
    [unroll] for (int i = 0; i < NP_WATER_RIPPLES; i++)
    {
        float4 ripple = _NPWaterRipples[i];
        float age = time - ripple.z;
        float alive = step(0.0, age) * step(age, 1.8) * step(0.001, ripple.w);
        float life = saturate(1.0 - age / 1.8);
        float d = distance(xz, ripple.xy);
        float radius = 0.12 + age * (0.55 + 0.45 * ripple.w);
        float width = 0.05 + age * 0.05;
        float outer = 1.0 - smoothstep(0.0, width, abs(d - radius));
        float inner = (1.0 - smoothstep(0.0, width * 0.8, abs(d - radius * 0.55))) * step(0.25, age);
        rings += (half)((outer + inner * 0.6) * life * life * ripple.w * alive);
    }
    return saturate(rings);
}

#endif
