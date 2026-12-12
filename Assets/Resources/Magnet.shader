Shader "NeonArcade/Magnet"
{
    Properties { _Tint ("Tint", Color) = (1,1,1,1) _Outline ("Silhouette", Float) = 0 _Opacity ("Opacity", Range(0,1)) = 1 _Cull ("Cull", Float) = 0 _RimGlow ("Edge glow", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull [_Cull]
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Tint;
            float _Outline, _Opacity, _RimGlow;
            struct App { float4 position:POSITION; float3 normal:NORMAL; };
            struct Vary { float4 pos:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; };
            Vary Vert(App v) {
                Vary o; o.world=TransformObjectToWorld(v.position.xyz); o.pos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(v.normal); return o;
            }
            half4 Frag(Vary i):SV_Target {
                float facing=abs(dot(normalize(i.normal),GetWorldSpaceNormalizeViewDir(i.world)));
                float alpha=1-smoothstep(.08,.35,facing);
                return _Outline>.5 ? half4(3,3,3,alpha*_Opacity) : half4(_Tint.rgb*(.72+.4*facing+_RimGlow*pow(1-facing,4)),_Opacity);
            }
            ENDHLSL
        }
    }
}
