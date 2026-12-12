Shader "NeonArcade/TileFireColumn"
{
 Properties {_Tint("Tint",Color)=(1,0,0,1) _Intensity("Intensity",Float)=1}
 SubShader
 {
  Tags {"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
  Pass
  {
   Blend SrcAlpha One
   Cull Off
   ZWrite Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct A {float4 p:POSITION;float2 uv:TEXCOORD0;};
   struct V {float4 p:SV_POSITION;float2 uv:TEXCOORD0;};
   CBUFFER_START(UnityPerMaterial)
   float4 _Tint;float _Intensity;
   CBUFFER_END
   V vert(A a){V v;v.p=TransformObjectToHClip(a.p.xyz);v.uv=a.uv;return v;}

            float hash21(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
            float noise21(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(hash21(i),hash21(i+float2(1,0)),f.x),lerp(hash21(i+float2(0,1)),hash21(i+1),f.x),f.y);}
            float fireNoise(float2 p){return noise21(p)*.58+noise21(p*2.07+3.1)*.28+noise21(p*4.13-2.4)*.14;}

   half4 frag(V v):SV_Target
   {
    float2 uv=float2(frac(v.uv.x),v.uv.y);float seed=floor(v.uv.x)*3.7;
    float n=fireNoise(float2(uv.x*4+seed,uv.y*5-_Time.y*2.4));
    float sway=(fireNoise(float2(seed,uv.y*3-_Time.y*1.7))-.5)*.5*uv.y;
    float width=lerp(.53,.025,uv.y);
    float body=saturate(1-abs(uv.x-.5+sway)/width);
    float tongues=smoothstep(uv.y*.65,uv.y*.65+.22,n);
    float alpha=body*tongues*(1-smoothstep(.86,1,uv.y))*_Intensity*.8;
    float core=pow(body,3)*(1-uv.y)*n;
    return half4(_Tint.rgb*(1.5+core*4),alpha);
   }
   ENDHLSL
  }
 }
}
