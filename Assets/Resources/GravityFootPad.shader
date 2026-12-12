Shader "NeonArcade/GravityFootPad"
{
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent"}
  Pass
  {
   Blend SrcAlpha One
   ZWrite Off
   Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct A{float4 p:POSITION;float2 uv:TEXCOORD0;};
   struct V{float4 p:SV_POSITION;float2 uv:TEXCOORD0;};
   V vert(A a){V v;v.p=TransformObjectToHClip(a.p.xyz);v.uv=a.uv;return v;}
   half4 frag(V v):SV_Target
   {
    float r=length(v.uv-.5);
    float ring=exp(-abs(r-.36)*90)+.35*exp(-abs(r-.3)*100);
    float disc=(1-smoothstep(.2,.4,r))*.14;
    return half4(.02,2.4,.25,saturate(ring*.55+disc)*(.85+.15*sin(_Time.y*5)));
   }
   ENDHLSL
  }
 }
}
