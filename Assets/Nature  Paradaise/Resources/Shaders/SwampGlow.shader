Shader "Nature Paradise/World/Swamp Glow"
{
    // Eyes in the dark and will-o'-the-wisps of the swamp (see SwampFright). Drawn from the UV, no textures.
    // uv.z: 0 = wisp, 1 = eye. uv.w: how far the eye is open.
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off ZWrite Off Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            struct Attributes { float4 positionOS:POSITION; half4 color:COLOR; float4 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; half4 color:COLOR; float4 uv:TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.color = half4(SRGBToLinear(input.color.rgb), input.color.a);
                o.uv = input.uv;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float2 p = i.uv.xy * 2 - 1;
                float d = length(p);
                float halo = saturate(1 - d);
                half glow;
                if (i.uv.z < .5) glow = halo * halo * halo * 1.1 + smoothstep(.2, .02, d) * 1.6;
                else
                {
                    // An almond with a slit, in a faint halo.
                    float2 e = p / float2(.52, .4 * max(i.uv.w, .03));
                    float shape = smoothstep(1, .72, length(e)) * step(.02, i.uv.w);
                    float slit = smoothstep(.05, .13, abs(p.x) + abs(p.y) * .12);
                    glow = shape * (.25 + slit * 2.1) + halo * halo * .16 * i.uv.w;
                }
                return half4(i.color.rgb * glow * i.color.a * 3.2, 0);
            }
            ENDHLSL
        }
    }
}
