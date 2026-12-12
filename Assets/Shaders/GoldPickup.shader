Shader "NeonArcade/GoldPickup"
{
    Properties
    {
        _BaseColor("Gold", Color) = (1,.65,.07,1)
        [HDR] _EmissionColor("Shimmer", Color) = (1.5,.84,.05,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 p:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0; };
            struct V { float4 p:SV_POSITION; float3 world:TEXCOORD0; float3 n:TEXCOORD1; float2 uv:TEXCOORD2; };
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _EmissionColor;
            CBUFFER_END
            V Vert(A a)
            {
                V v; v.world=TransformObjectToWorld(a.p.xyz); v.p=TransformWorldToHClip(v.world);
                v.n=TransformObjectToWorldNormal(a.n); v.uv=a.uv; return v;
            }
            half4 Frag(V v):SV_Target
            {
                float3 n=normalize(v.n), eye=normalize(GetWorldSpaceViewDir(v.world));
                float rim=pow(1-saturate(abs(dot(n,eye))),3);
                float sheen=pow(saturate(dot(reflect(-eye,n),normalize(float3(.4,.7,-.3)))),32);
                float2 edge=min(v.uv,1-v.uv);
                float border=1-smoothstep(.012,.02,min(edge.x,edge.y));
                // 회전하는 금색 면 위에 작고 밝은 십자형 반짝임을 추가한다.
                float2 d=abs(v.uv-float2(.5+.22*sin(_Time.y*1.9),.5+.22*cos(_Time.y*1.4)));
                float star=pow(saturate(1-d.x*90),2)*pow(saturate(1-d.y*9),3)
                          +pow(saturate(1-d.y*90),2)*pow(saturate(1-d.x*9),3);
                float3 gold=_BaseColor.rgb*(.32+.35*saturate(dot(n,normalize(float3(.3,.8,.4))))) + _EmissionColor.rgb*.45;
                gold+=_BaseColor.rgb*(rim*.8+border*1.2) + lerp(_BaseColor.rgb,float3(1,1,1),.5)*(sheen*2+star*4);
                return half4(gold,1);
            }
            ENDHLSL
        }
    }
}
