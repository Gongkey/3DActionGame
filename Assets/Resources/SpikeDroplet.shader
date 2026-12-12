Shader "NeonArcade/SpikeDroplet"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input { float4 pos:POSITION; float2 uv:TEXCOORD0; };
            struct Output { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            Output vert(Input v){ Output o; o.pos=TransformObjectToHClip(v.pos.xyz); o.uv=v.uv; return o; }
            half4 frag(Output i):SV_Target
            {
                float2 p=i.uv*2-1;
                p.x/=lerp(.42,.95,i.uv.y);
                float r=length(p);
                float halo=1-smoothstep(.30,1,r);
                float core=1-smoothstep(.12,.48,r);
                return half4(1.6+core,.035+.12*core,.025,halo*.47);
            }
            ENDHLSL
        }
    }
}
