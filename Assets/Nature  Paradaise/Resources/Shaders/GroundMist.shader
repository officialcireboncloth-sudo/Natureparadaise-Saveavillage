Shader "Nature Paradise/Weather/Ground Mist"
{
    // Thin mist lying on the swamp (see SpookyMood): a low mesh that follows the ground and the water, so trees, reeds
    // and people stand in it instead of behind it. The wisps are fixed in the world and creep very slowly. No depth
    // texture (phones do not have one). Vertex colour: a = how much mist belongs here, r = layer.
    Properties
    {
        [NoScaleOffset] _NoiseTex("Tiling noise", 2D) = "gray" {}
        _Color("Mist", Color) = (0.6, 0.7, 0.72, 1)
        _Density("Density", Range(0, 1)) = 0
        _Player("Player feet (world)", Vector) = (0, 0, 0, 0)
        _Fade("Fade out from, to (m)", Vector) = (24, 31, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+40" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Player, _Fade;
                half _Density;
            CBUFFER_END
            // Set by Flashlight: the still water does not react to lamps, so the beam shows in the mist above it.
            float4 _FlashlightBeam;    // position, w = brightness (0 = off)
            float4 _FlashlightForward; // direction, w = cosine of the cone edge
            struct Attributes { float4 positionOS:POSITION; half4 color:COLOR; };
            struct Varyings { float4 positionCS:SV_POSITION; float4 uv:TEXCOORD0; float3 world:TEXCOORD1; half amount:TEXCOORD2; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                o.world = world;
                float2 wind = _Time.y * float2(0.0035, 0.0015) * lerp(1.0, -1.4, input.color.r);
                o.uv.xy = world.xz * 0.043 + input.color.r * 0.37 + frac(wind);
                o.uv.zw = world.xz * 0.127 + input.color.r * 0.61 + frac(wind * 2.3);
                o.amount = input.color.a;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                half large = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, i.uv.xy).r;
                half small = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, i.uv.zw).r;
                // Separate wisps with clear ground between them, not a blanket.
                half wisps = smoothstep(0.34h, 0.82h, large * 0.68h + small * 0.32h);
                half fade = 1.0h - smoothstep(_Fade.x, _Fade.y, distance(i.world.xz, _Player.xz));
                half alpha = _Density * i.amount * fade * wisps;
                half3 color = _Color.rgb;
                float3 ray = i.world - _FlashlightBeam.xyz;
                float reach = max(length(ray), 0.01);
                half cone = smoothstep(_FlashlightForward.w, lerp(_FlashlightForward.w, 1.0, 0.6), dot(ray / reach, _FlashlightForward.xyz));
                half lit = _FlashlightBeam.w * cone * saturate(1.0 - reach / 13.0);
                color += half3(0.95, 0.86, 0.62) * lit;
                float grain = frac(52.9829189 * frac(dot(i.positionCS.xy, float2(0.06711056, 0.00583715))));
                alpha = saturate(alpha * (1.0h + 0.35h * lit) + ((half)grain - 0.5h) * 0.01h * alpha);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
