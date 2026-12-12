Shader "NeonArcade/PlayerAura"
{
    Properties { _Opacity("Opacity",Range(0,1))=1 _DepthWrite("Depth write",Float)=1 _BeamTint("Beam Rim",Color)=(0,0,0,0) _RedFlash("Damage Flash",Float)=0 _SquashCenter("Center",Vector)=(0,0,0,0) _SquashDirection("Direction",Vector)=(0,0,0,0) _SquashAmount("Compression",Float)=0}
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite [_DepthWrite]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A{float4 p:POSITION;float3 n:NORMAL;};
            struct V{float4 p:SV_POSITION;float3 w:TEXCOORD0;float3 n:TEXCOORD1;};
            CBUFFER_START(UnityPerMaterial)
            float4 _BeamTint;float4 _SquashCenter,_SquashDirection;float _SquashAmount,_RedFlash,_Opacity;
            CBUFFER_END
            V vert(A a)
            {
                V v;v.w=TransformObjectToWorld(a.p.xyz);
                v.w-=_SquashDirection.xyz*dot(v.w-_SquashCenter.xyz,_SquashDirection.xyz)*_SquashAmount;
                v.p=TransformWorldToHClip(v.w);v.n=TransformObjectToWorldNormal(a.n);
                v.n+=_SquashDirection.xyz*dot(v.n,_SquashDirection.xyz)*(1/max(.1,1-_SquashAmount)-1);return v;
            }
            half4 frag(V v):SV_Target
            {
                float rim=pow(1-saturate(abs(dot(normalize(v.n),normalize(GetWorldSpaceViewDir(v.w))))),5);
                float wave=.5+.5*sin(v.w.y*14+v.w.x*8-_Time.y*5);
                float sparkle=pow(saturate(sin(v.w.y*130+v.w.z*95+_Time.y*14)),24);
                float3 tint=lerp(float3(.02,1.6,4),float3(2.5,.1,4),wave);
                tint=lerp(tint,_BeamTint.rgb*3,_BeamTint.a);
                return half4(float3(.002,.002,.003)+rim*lerp(tint*1.8+sparkle*5,float3(5,0,0),_RedFlash),_Opacity);
            }
            ENDHLSL
        }
    }
}
