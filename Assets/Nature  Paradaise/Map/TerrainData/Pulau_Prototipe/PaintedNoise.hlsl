#ifndef NP_PAINTED_NOISE
#define NP_PAINTED_NOISE
// _Paint: R = patches, each of one tone; G = brush strokes; B = soft waves; A = small dabs. Repeats without a seam.
// The same tones on the ground and on the blades that stand on it.
half2 NP_Broad(float2 xz)
{
#if defined(NP_PAINT_IN_VERTEX)
    half4 a = SAMPLE_TEXTURE2D_LOD(_Paint, sampler_Paint, xz * .037, 0), b = SAMPLE_TEXTURE2D_LOD(_Paint, sampler_Paint, float2(xz.y, -xz.x) * .0137 + .31, 0);
#else
    half4 a = SAMPLE_TEXTURE2D(_Paint, sampler_Paint, xz * .037), b = SAMPLE_TEXTURE2D(_Paint, sampler_Paint, float2(xz.y, -xz.x) * .0137 + .31);
#endif
    return half2(a.r * .5h + b.b * .5h, a.b);
}
half NP_Step(half tone, half rough) { return smoothstep(.4h, .6h, tone + (rough - .5h) * .22h); }
half3 NP_LawnTone(half2 broad)
{
    half light = smoothstep(.38h, .62h, broad.x);
    return lerp(half3(.86h, .93h, .92h), half3(1.09h, 1.05h, .92h), light);
}
#endif
