Shader "NeonArcade/JumpRing"
{
    Properties {_Fade("Fade",Float)=1}
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent"}
        Pass
        {
            Blend SrcAlpha One
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A{float4 p:POSITION;float2 uv:TEXCOORD0;};struct V{float4 p:SV_POSITION;float2 uv:TEXCOORD0;};
            CBUFFER_START(UnityPerMaterial)
            float _Fade;
            CBUFFER_END
            V vert(A a){V v;v.p=TransformObjectToHClip(a.p.xyz);v.uv=a.uv;return v;}
            half4 frag(V v):SV_Target
            {
                float2 p=v.uv-.5;float r=length(p),a=atan2(p.y,p.x);
                float ring=exp(-abs(r-.32)*170)+exp(-abs(r-.37-.01*sin(a*5+_Time.y*5))*160)*.6;
                float sparks=pow(saturate(sin(a*61+sin(r*140)*3+_Time.y*12)),35)*exp(-abs(r-.36)*25);
                float3 tint=lerp(float3(.02,2,5),float3(3,.05,5),.5+.5*sin(a*3+_Time.y*4));
                return half4(tint+ring*2,saturate(ring+sparks)*_Fade);
            }
            ENDHLSL
        }
    }
}
