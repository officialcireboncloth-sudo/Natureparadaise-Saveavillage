Shader "Nature Paradise/World/Tambang Barat" {
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
 Pass {
 Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 struct Input {float4 pos:POSITION; half4 col:COLOR;};
 struct Output {float4 pos:SV_POSITION; float3 w:TEXCOORD0; half4 col:COLOR; half fog:TEXCOORD1;};
 Output vert(Input v){
 Output o; o.w=TransformObjectToWorld(v.pos.xyz);o.pos=TransformWorldToHClip(o.w);o.col=v.col;o.fog=ComputeFogFactor(o.pos.z);return o;
 }
 half4 frag(Output i):SV_Target{
 float3 n=normalize(cross(ddy(i.w),ddx(i.w)));
 n*=sign(dot(n,GetWorldSpaceViewDir(i.w)));
 Light l=GetMainLight(TransformWorldToShadowCoord(i.w));
 half3 light=.24+SampleSH(n)*.69+l.color*(.18+.74*saturate(dot(n,l.direction)))*l.shadowAttenuation;
 half3 rgb=i.col.rgb*lerp(half3(2.7,2.7,2.7),light,i.col.a);
 float3 obj=TransformWorldToObject(i.w);
 float mottling=sin(dot(i.w,float3(2.3,3.1,1.4))+sin(i.w.z*5.4))*sin(i.w.x*4.3+i.w.z*2.);
 rgb*=1+.055*mottling;
 if(abs(obj.x)<1.62 && obj.y<3.3 && obj.z<1.1)rgb*=lerp(.12,1.,smoothstep(-.3,1.1,obj.z));
 return half4(MixFog(rgb,i.fog),1);
 }
 ENDHLSL
 }
 UsePass "Universal Render Pipeline/Lit/ShadowCaster"
 }
}
