Shader "NeonArcade/GravityArrow"
{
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
            float4 vert(float4 p:POSITION):SV_POSITION {return TransformObjectToHClip(p.xyz);}
            half4 frag():SV_Target {return half4(.15,3,1.6,.45);}
            ENDHLSL
        }
    }
}

