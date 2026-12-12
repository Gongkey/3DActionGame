Shader "NeonArcade/DestroyBlocksBombMarker"
{
    Properties
    {
        _Wave("Shockwave progress", Float) = -1
        _FloorBounds("Floor bounds (left, right, near, far)", Vector) = (-8,8,-4,56)
    }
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
                float4 _FloorBounds;
                float _Wave;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 floorPos : TEXCOORD1; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(world);
                output.floorPos = world.xz;
                output.uv = input.uv;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 pos = input.floorPos;
                clip(min(min(pos.x - _FloorBounds.x, _FloorBounds.y - pos.x),
                         min(pos.y - _FloorBounds.z, _FloorBounds.w - pos.y)));
                float2 p = input.uv * 2 - 1;
                float radius = length(p);
                clip(1 - radius);
                float aa = max(fwidth(radius), .002);
                float core, halo;
                if (_Wave >= 0)
                {
                    float front = .04 + .94 * (1 - pow(1 - saturate(_Wave), 2));
                    float distance = abs(radius - front);
                    core = (1 - smoothstep(.01, .03 + aa, distance)) * (1 - _Wave);
                    float white = lerp(1.35, .25, saturate(_Wave)) + core + exp(-distance * 18) * .5;
                    return half4(white,white,white,1);
                }
                else
                {
                    float2 axis = abs(p);
                    float along = max(axis.x, axis.y), across = min(axis.x, axis.y);
                    float edge = abs(radius - .963);
                    float tick = max(across - .012, max(.77 - along, along - .97));
                    float crosshair = max(across - .012, along - .14);
                    float stroke = min(edge - .009, min(tick, crosshair));
                    core = 1 - smoothstep(0, aa, stroke);
                    halo = .30 * exp(-max(stroke, 0) * 39) + .018 * (1 - radius);
                }
                return half4(float3(2.4, .99, .075) * halo + float3(2.8, 1.85, .36) * core, 1);
            }
            ENDHLSL
        }
    }
}
