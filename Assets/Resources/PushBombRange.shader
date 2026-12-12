Shader "NeonArcade/PushBombRange"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Overlay" "RenderType"="Transparent" }
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 vert(float4 position:POSITION):SV_POSITION { return TransformObjectToHClip(position.xyz); }
            half4 frag():SV_Target { return half4(1.6,1.6,1.6,1); }
            ENDHLSL
        }
    }
}
