Shader "NeonArcade/DestroyBlocksCorridor"
{
    Properties
    {
        _GridStrength("Interior grid", Range(0,1)) = 1
        _PointMark("Point tile marking", Float) = 0
        _Panel("Panel", Color) = (0.009, 0.019, 0.039, 1)
        _Trim("Trim", Color) = (0.05, 0.25, 0.39, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Panel, _Trim; float _PointMark, _GridStrength;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 facePos : TEXCOORD0;
                float2 localFace : TEXCOORD1;
                float2 halfSize : TEXCOORD2; float worldZ:TEXCOORD3;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                output.worldZ=world.z;
                float3 size = float3(length(TransformObjectToWorldDir(float3(1,0,0), false)),
                                     length(TransformObjectToWorldDir(float3(0,1,0), false)),
                                     length(TransformObjectToWorldDir(float3(0,0,1), false)));
                float3 offset = size * input.positionOS.xyz;
                float2 faceSize;
                if (abs(input.normalOS.y) > .5)
                {
                    output.facePos = world.xz;
                    output.localFace = offset.xz;
                    faceSize = size.xz;
                }
                else if (abs(input.normalOS.x) > .5)
                {
                    output.facePos = world.zy;
                    output.localFace = offset.zy;
                    faceSize = size.zy;
                }
                else
                {
                    output.facePos = world.xy;
                    output.localFace = offset.xy;
                    faceSize = size.xy;
                }
                output.positionCS = TransformWorldToHClip(world);
                output.halfSize = faceSize * .5;
                return output;
            }
            float _RunnerSpikeGlow,_RunnerSpikeZ;
            half4 Frag(Varyings input) : SV_Target
            {
                float2 grid = abs(frac(input.facePos / 2 + .5) - .5) * 2;
                float2 aa = max(fwidth(input.facePos), .001);
                float2 lines = 1 - smoothstep(.006, .006 + aa, grid);
                float seam = max(lines.x, lines.y);
                float2 edges = input.halfSize - abs(input.localFace);
                float2 edgeLines = 1 - smoothstep(.018, .018 + aa, edges);
                float rim = max(edgeLines.x, edgeLines.y);
                float2 p=input.localFace;
                float plus=max(step(abs(p.x+.085),.018)*step(abs(p.y),.09),step(abs(p.x+.085),.09)*step(abs(p.y),.018));
                float one=step(abs(p.x-.09),.02)*step(abs(p.y),.12);
                return half4(float3(.30,.008,.01)*_RunnerSpikeGlow*saturate(1-abs(input.worldZ-_RunnerSpikeZ)/20)+_PointMark*max(plus,one)+_Panel.rgb + _Trim.rgb * (seam * _GridStrength * .42 + rim * 2.8), 1);
            }
            ENDHLSL
        }
    }
}
