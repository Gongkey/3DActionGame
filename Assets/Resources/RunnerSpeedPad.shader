Shader "NeonArcade/RunnerSpeedPad" {
 SubShader { Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
 Pass { ZWrite On
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct A { float4 p:POSITION; float3 n:NORMAL; };
 struct V { float4 p:SV_POSITION; float3 local:TEXCOORD0; float3 n:TEXCOORD1; };
 V vert(A a){V o;o.p=TransformObjectToHClip(a.p.xyz);o.local=a.p.xyz;o.n=a.n;return o;}
 half4 frag(V i):SV_Target {
 float2 p=i.local.xz;
 float edge=.5-max(abs(p.x),abs(p.y));
 float chevronDistance=min(abs(p.y+.13+abs(p.x)*.85),abs(p.y-.13+abs(p.x)*.85));
 float ink=(1-smoothstep(.018,.032,chevronDistance))*(1-smoothstep(.21,.23,abs(p.x)))*step(.5,i.n.y);
 return half4(float3(.015,.075,.25)+float3(.12,1.6,3.2)*(ink+exp(-max(0,edge)*90)),1);
 }
 ENDHLSL
 } }
}
