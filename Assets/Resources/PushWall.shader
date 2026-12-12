Shader "NeonArcade/PushWall" {
 Properties { _DepthBias("Depth bias",Float)=0  _GravityUp("Tunnel up",Vector)=(0,1,0,0) _DemonHP("Demon health",Float)=30  _LaserGlow("Laser edge illumination",Range(0,1))=0  _BeamContact("Beam contact",Float)=0  _Opacity("Opacity",Range(0,1))=1 _DepthWrite("Depth write",Float)=1  _Icon("Icon",2D)="black"{} _Spikes("Demon wall",Float)=0 _Contact("Contact pulse",Float)=0 }
 SubShader { Tags {"RenderPipeline"="UniversalPipeline"} Pass { Blend SrcAlpha OneMinusSrcAlpha ZWrite [_DepthWrite]
 Offset 0, [_DepthBias]
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct A {float4 p:POSITION;float2 uv:TEXCOORD0;float3 normal:NORMAL;};
 struct V {float4 p:SV_POSITION;float2 uv:TEXCOORD0;float2 face:TEXCOORD1;};
 TEXTURE2D(_Icon); SAMPLER(sampler_Icon); float4 _GravityUp; float _DemonHP,_Spikes,_Contact,_Opacity,_BeamContact,_LaserGlow;
 V vert(A a){V o;o.p=TransformObjectToHClip(a.p.xyz);o.uv=a.uv;
 // Orient contact artwork toward screen-up even on the top or bottom face.
 float3 n=normalize(a.normal);
 float3 up=TransformWorldToObjectDir(UNITY_MATRIX_I_V._m01_m11_m21,false);
 if(_Spikes>.5 && _Spikes<1.5)up=TransformWorldToObjectDir(_GravityUp.xyz,false);
 up-=n*dot(up,n);
 if(dot(up,up)<.00001){float3 axis=abs(n.z)<.8?float3(0,0,1):float3(0,1,0);up=axis-n*dot(axis,n);}
 up=normalize(up);o.face=float2(dot(a.p.xyz,cross(up,n)),dot(a.p.xyz,up));
 return o;}
 float fissure(float2 uv){
     float2 cell=floor(uv), f=frac(uv);
     float nearest=8,second=8;
     for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++){
         float2 offset=float2(x,y),id=cell+offset;
         float2 jitter=frac(sin(float2(dot(id,float2(127,311)),dot(id,float2(269,183))))*43758.545);
         float2 v=offset+.15+.7*jitter-f;
         float dist=dot(v,v);second=min(second,max(nearest,dist));nearest=min(nearest,dist);
     }
     return 1-smoothstep(.012,.07,second-nearest);
 }
 half4 frag(V i):SV_Target {
 float2 p=i.uv-.5;float edge=.5-max(abs(p.x),abs(p.y));
 float3 rim=.55+.45*cos(atan2(p.y,p.x)+float3(0,2.094,4.189));
 float3 base=float3(.013,.008,.028);
 if(_Spikes<.5){
     base+=.16*saturate(_Contact)*smoothstep(.025,.12,edge);
     base+=lerp(rim,float3(1,1,1),.65)*2.2*_LaserGlow*pow(saturate(1-2*edge),3);
 }
 if(_Spikes>.5){
     rim=float3(1,.03,.06);
     if(_Spikes>1.5){
         rim*=2.2;
         if(_DemonHP<=20){
             base=_DemonHP<=10?float3(.68,.43,.25):float3(.29,.13,.056);
             rim=_DemonHP<=10?float3(1.6,1.05,.60):float3(.93,.46,.19);
         }
         if(_BeamContact>.5){
             float crack=fissure(i.uv*4.3);
             base=lerp(base*1.15,base*.15,crack);
         }
         float diagonal=abs(abs(p.x)-abs(p.y));
         base+=lerp(float3(1,.46,.19),float3(8,5,2.2),saturate(_Contact))*(1-smoothstep(.019,.035,diagonal))*smoothstep(.065,.11,edge);
     }
     if(_Spikes<1.5){
         float2 uv=i.face+.5;
         float4 icon=SAMPLE_TEXTURE2D(_Icon,sampler_Icon,saturate(uv));
         base=lerp(base,icon.rgb,icon.a*(all(uv>=0)&&all(uv<=1)));
     }
 }
 return half4(base+rim*(3*exp(-abs(edge-.025)*250)+.4*exp(-edge*18)),_Opacity);
 }
 ENDHLSL
 } }
}
