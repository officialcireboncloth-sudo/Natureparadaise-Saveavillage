Shader "Nature Paradise/World/Sawah"
{
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
 Pass {
 Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 struct V { float4 p:POSITION; half4 c:COLOR; };
 struct F { float4 p:SV_POSITION; float3 w:TEXCOORD0; half4 c:COLOR; half fog:TEXCOORD1; };
 F vert(V i) {
   F o;
   o.w=TransformObjectToWorld(i.p.xyz);
   o.w.x += max(0,i.c.a-.55)*.12*sin(dot(o.w.xz,float2(.88,.52))+_Time.y*2);
   o.p=TransformWorldToHClip(o.w);
   o.fog=ComputeFogFactor(o.p.z);
   o.c=i.c;
   return o;
 }
 half4 frag(F i):SV_Target {
   float2 q=i.w.xz;
   half3 c=i.c.rgb;
   if(i.c.a<.3) {
     float t=_Time.y;
     float r=sin(q.y*13+q.x*5+t*1.4+2*sin(q.x*4+t))+sin(q.y*8-q.x*4-t*.7+sin(q.y*5)+sin(q.x*7));
     c+=.006*r + .09*smoothstep(1.88,2.,r);
   }
   Light sun=GetMainLight(TransformWorldToShadowCoord(i.w));
   half3 lit=SampleSH(half3(0,1,0))*.65+sun.color*(.35+.5*saturate(sun.direction.y))*lerp(.47,1.,sun.shadowAttenuation);
   return half4(MixFog(c*lit,i.fog),1);
 }
 ENDHLSL
 }
 }
}
