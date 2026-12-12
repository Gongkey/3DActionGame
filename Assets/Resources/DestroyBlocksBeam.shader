Shader "NeonArcade/DestroyBlocksBeam"
{
    Properties { _BeamColor("Beam Color", Color) = (1, .035, .09, 1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BeamColor;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float distanceToAxis = abs(input.uv.y * 2 - 1);
                float halo = pow(saturate(1 - distanceToAxis), 1.8);
                float core = 1 - smoothstep(.055, .23, distanceToAxis);
                float pulse = .95 + .05 * sin(input.uv.x * 40 - _Time.y * 22);
                return half4((_BeamColor.rgb * (3.2 * halo + core) + core * .85) * pulse, 1);
            }
            ENDHLSL
        }
    }
}
