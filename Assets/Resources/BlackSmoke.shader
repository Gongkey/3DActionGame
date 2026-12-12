Shader "NeonArcade/BlackSmoke"
{
 Properties { _SmokeTint("Smoke tint",Color)=(0,0,0,1) }
 SubShader
 {
  Tags {"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
  Pass
  {
   Blend SrcAlpha OneMinusSrcAlpha
   ZWrite Off
   Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   float4 _SmokeTint;
   struct A {float4 p:POSITION;float2 uv:TEXCOORD0;float4 c:COLOR;};
   struct V {float4 p:SV_POSITION;float2 uv:TEXCOORD0;float4 c:COLOR;};
   V vert(A a){V v;v.p=TransformObjectToHClip(a.p.xyz);v.uv=a.uv;v.c=a.c;return v;}
   half4 frag(V v):SV_Target
   {
    float2 p=v.uv-.5;
    float wisps=.65+.35*sin(p.x*23+sin(p.y*19+_Time.y*3));
    return half4(_SmokeTint.rgb,(1-smoothstep(.04,.5,length(p)))*wisps*v.c.a);
   }
   ENDHLSL
  }
 }
}
