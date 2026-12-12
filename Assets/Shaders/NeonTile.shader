Shader "NeonArcade/NeonTile"
{
    Properties
    {
        _Defeat("Demon floor", Float) = 0
        _IncomingRimColor("Incoming rim color", Color) = (0,0,0,1)
        _RimTransition("Rim transition", Range(0,1)) = 0
        _BaseColor("Tile Color", Color) = (0,0.4,1,1)
        _EdgeBrightness("Transition Brightness",Float)=1
        _Glow("Edge Emission", Range(1,12)) = 5
        _EdgeWidth("Edge Width", Range(0.002,0.05)) = 0.009
        _FaceBrightness("Dark Glass Tint", Range(0,0.4)) = 0.055
        _GlassTint("Glass Interior (linear RGB)", Vector) = (0,0,0,0)
        _RimCore("Bright inner edge", Range(0,4)) = 0
        _NumberOverload("Red inscription flash", Range(0,1)) = 0
        _StepGlow("Stepped Highlight", Range(0,1)) = 0
        _JumpGlow("Jump Interior Pulse",Float)=0
        _FireBurst("Stepped Red Fire",Float)=0
        _YellowFace("Yellow Face",Float)=0
        _JumpStarted("Jump Animation Start",Float)=-100
        _Neutral("Neutral Tile",Float)=0
        _GravityPreview("Upcoming floor preview",Float)=0
        _Consumed("Consumed Green", Float) = 0
        _SpeedIcon("Rotating Speed Icon", Float) = 0
        _SpeedSpinStarted("Speed Spin Start", Float) = -100
        _RedFace("Red Face", Float) = 0
        _OrangeLabel("Red Damage Label", Float) = 0
        _LabelOpacity("Inscription Opacity", Range(0,1)) = 1
        _LabelCellSize("Inscription spacing in world units",Float)=2.5
        _TrackForward("Track forward",Float)=0
        _LabelTex("Inscription", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Neon"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float3 positionWS:TEXCOORD1; float3 normalWS:TEXCOORD2; float2 labelUV:TEXCOORD3; float2 faceUV:TEXCOORD4; float2 faceSize:TEXCOORD5; float2 labelRight:TEXCOORD6; };
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _GlassTint, _IncomingRimColor;
            float _RimTransition, _Defeat;
            float _Glow, _EdgeWidth, _FaceBrightness, _StepGlow, _LabelOpacity, _Consumed, _SpeedIcon, _SpeedSpinStarted, _RedFace, _OrangeLabel, _EdgeBrightness,_JumpGlow,_FireBurst,_YellowFace,_JumpStarted,_Neutral,_GravityPreview,_LabelCellSize;
            float _RimCore, _NumberOverload;
            CBUFFER_END
            TEXTURE2D(_DemonTileIcon); SAMPLER(sampler_DemonTileIcon);
            float _TrackForward;
            TEXTURE2D(_LabelTex); SAMPLER(sampler_LabelTex);
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                float3 p=input.positionOS.xyz;
                if(abs(input.normalOS.y)>.5) output.labelUV=float2(p.x,p.z*sign(input.normalOS.y))+.5;
                else if(abs(input.normalOS.z)>.5) output.labelUV=float2(-p.x*sign(input.normalOS.z),p.y)+.5;
                else output.labelUV=float2(p.z*sign(input.normalOS.x),p.y)+.5;
                output.faceUV=output.labelUV;
                float3 axisU,axisV;
                if(abs(input.normalOS.y)>.5){axisU=float3(1,0,0);axisV=float3(0,0,sign(input.normalOS.y));}
                else if(abs(input.normalOS.z)>.5){axisU=float3(-sign(input.normalOS.z),0,0);axisV=float3(0,1,0);}
                else{axisU=float3(0,0,sign(input.normalOS.x));axisV=float3(0,1,0);}
                float3 worldU=mul((float3x3)unity_ObjectToWorld,axisU),worldV=mul((float3x3)unity_ObjectToWorld,axisV);
                output.faceSize=float2(length(worldU),length(worldV));
                float3 rightWS=UNITY_MATRIX_I_V._m00_m10_m20;
                if(_TrackForward>.5)rightWS=cross(output.normalWS,float3(0,0,1));
                float2 screenRight=float2(dot(rightWS,normalize(worldU)),dot(rightWS,normalize(worldV)));
                output.labelRight=dot(screenRight,screenRight)>.0001?normalize(screenRight):float2(1,0);
                // Rotate only inscription coordinates on the surface; no per-tile CPU updates.
                float spinAge=_Time.y-_SpeedSpinStarted;
                if(!(_SpeedIcon>.5 && spinAge>=0 && spinAge<1))
                {
                    float3 n=normalize(input.normalOS);
                    float3 cameraRight=TransformWorldToObjectDir(UNITY_MATRIX_I_V._m00_m10_m20);
                    float3 r=cameraRight-n*dot(cameraRight,n);
                    if(dot(r,r)<.0001)
                    {
                        float3 cameraUp=TransformWorldToObjectDir(UNITY_MATRIX_I_V._m01_m11_m21);
                        r=cross(n,cameraUp);
                    }
                    r=normalize(r);
                    float3 u=normalize(cross(r,n));
                    output.labelUV=float2(dot(p,r),dot(p,u))+.5;
                }
                return output;
            }
            float bar(float2 p,float2 a,float2 b)
            {
                float2 d=b-a;float t=saturate(dot(p-a,d)/dot(d,d));
                return 1-smoothstep(.045,.065,length(p-a-t*d));
            }
            float three(float2 p)
            {
                return max(max(bar(p,float2(.15,.9),float2(.75,.9)),bar(p,float2(.15,.5),float2(.75,.5))),max(bar(p,float2(.15,.1),float2(.75,.1)),bar(p,float2(.75,.1),float2(.75,.9))));
            }
            float penaltyLabel(float2 uv)
            {
                float2 p=(uv-float2(.30,.40))/float2(.40,.20);
                if(any(p<0)||any(p>1))return 0;
                return p.x<.45?bar(float2(p.x*2,p.y),float2(.1,.5),float2(.7,.5)):three(float2((p.x-.5)*2,p.y));
            }
            float damageLabel(float2 uv)
            {
                float2 p=(uv-float2(.24,.40))/float2(.52,.20);
                if(any(p<0)||any(p>1))return 0;
                if(p.x<.30){
                    float2 q=float2(p.x/.30,p.y);
                    return max(bar(q,float2(.1,.5),float2(.9,.5)),bar(q,float2(.5,.15),float2(.5,.85)));
                }
                if(p.x<.55)return bar(float2((p.x-.30)/.25,p.y),float2(.6,.1),float2(.6,.9));
                float2 q=float2((p.x-.55)/.45,p.y);
                return max(max(bar(q,float2(.2,.1),float2(.8,.1)),bar(q,float2(.2,.9),float2(.8,.9))),
                    max(bar(q,float2(.2,.1),float2(.2,.9)),bar(q,float2(.8,.1),float2(.8,.9))));
            }

            float hash21(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
            float noise21(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(hash21(i),hash21(i+float2(1,0)),f.x),lerp(hash21(i+float2(0,1)),hash21(i+1),f.x),f.y);}
            float fireNoise(float2 p){return noise21(p)*.58+noise21(p*2.07+3.1)*.28+noise21(p*4.13-2.4)*.14;}
            float _RunnerSpikeGlow,_RunnerSpikeZ;
            half4 Frag(Varyings input):SV_Target
            {
                float2 edge = min(input.uv, 1-input.uv);
                float d = min(edge.x, edge.y);
                float aa = max(fwidth(d), 0.0008);
                if (_Defeat>.5)
                {
                    float2 uv=(input.labelUV-.5)*1.32+.5;
                    float mark=SAMPLE_TEXTURE2D(_LabelTex,sampler_LabelTex,saturate(uv)).a;
                    float defeatEdge=1-smoothstep(.009-aa,.009+aa,d);
                    return half4(float3(.32,.003,.012)+float3(1,.016,.028)*(defeatEdge*2.5+mark*1.4),1);
                }
                // 큐브의 각 면 UV 가장자리만 HDR 발광시켜 중앙은 어두운 유리처럼 보이게 한다.
                float rim = 1-smoothstep(_EdgeWidth-aa, _EdgeWidth+aa, d);
                float halo = exp(-d*30)*0.3;
                float3 n = normalize(input.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                float fresnel = pow(1-saturate(abs(dot(n,v))), 4);
                float shine = pow(saturate(dot(reflect(-v,n), normalize(float3(.3,.8,.5)))), 48);
                float alive=lerp(1,.025,_Consumed);
                float t = _RimTransition;
                float blend = smoothstep(0, 1, saturate(t + 2*t*(1-t)*exp(-d*45)));
                float3 rimColor = lerp(_BaseColor.rgb, _IncomingRimColor.rgb, blend);
                float3 color=rimColor*(.003+(halo+rim*(_Glow+_StepGlow*1.5))*_EdgeBrightness)*alive;
                color+=_GlassTint.rgb*(.78+.16*saturate(n.y)+.22*shine);
                float innerGlow = exp(-d * 23);
                float brightEdge = 1 - smoothstep(0, _EdgeWidth * .4 + aa, d);
                color += _RimCore * (innerGlow * rimColor + brightEdge * lerp(rimColor, 1, .32));
                if (t > 0)
                {
                    float band = (d - lerp(_EdgeWidth, .095, t)) / .037;
                    color += _BaseColor.rgb * (4*t*(1-t)) * exp(-band*band) * 2;
                    color += (_IncomingRimColor.rgb - _BaseColor.rgb) * .013 * t * (.78+.16*saturate(n.y)+.22*shine);
                }
                color+=lerp(float3(.52,.055,.04),float3(1.4,.005,0),_FireBurst)*_RedFace*(.8+shine*.25);
                color+=float3(.20,.065,.015)*_OrangeLabel*smoothstep(.01,.08,d);
                float jumpAge=_Time.y-_JumpStarted;
                float jumping=step(0,jumpAge)*(1-step(1,jumpAge));
                float pulse=.5+.5*cos(jumpAge*25.13274);
                color+=_YellowFace*float3(.65,.45,.005)*lerp(1,.2+.8*pulse,jumping)*smoothstep(.015,.12,d);
                if(_RedFace>.01 || _OrangeLabel>.5)
                {
                    float2 flow=input.labelUV*7;
                    flow+=float2(fireNoise(flow+_Time.y*.4),-_Time.y*1.8);
                    float heat=fireNoise(flow);
                    float veins=pow(saturate(1-abs(heat-.52)*4),3);
                    float3 fireTint=_RedFace>.5?lerp(float3(.6,0,0),float3(3,.12,.005),veins):lerp(float3(.4,.09,.005),float3(3,1.6,.04),veins);
                    float centerMask=smoothstep(.08,.2,abs(input.labelUV.y-.5));
                    color+=fireTint*(.05+_FireBurst*.8)*smoothstep(.015,.08,d)*lerp(.25,1,centerMask);
                }
                // Divide an elongated face into evenly spaced cells, preserving world-space glyph size.
                float2 count=max(1,floor(input.faceSize/_LabelCellSize+.0001));
                float2 cell=min(floor(saturate(input.faceUV)*count),count-1);
                float2 center=(cell+.5)/count;
                float2 local=(input.faceUV-center)*input.faceSize/_LabelCellSize;
                float spinAge=_Time.y-_SpeedSpinStarted;
                float2 r=(_SpeedIcon>.5 && spinAge>=0 && spinAge<1)?float2(1,0):normalize(input.labelRight);
                float2 labelUV=float2(dot(local,r),dot(local,float2(-r.y,r.x)))+.5;
                float2 textUV=labelUV;
                if(_YellowFace>.5)textUV=(textUV-.5)/(2*lerp(1,.7+.3*pulse,jumping))+.5;
                float label=SAMPLE_TEXTURE2D(_LabelTex,sampler_LabelTex,saturate(textUV)).r*step(0,textUV.x)*step(textUV.x,1)*step(0,textUV.y)*step(textUV.y,1);
                if(_OrangeLabel>.5) label=penaltyLabel(labelUV);
                if(_RedFace>.5) label=SAMPLE_TEXTURE2D(_DemonTileIcon,sampler_DemonTileIcon,saturate((labelUV-.5)*1.7+.5)).a;
                if(_SpeedIcon>.5)
                {
                    float age=clamp(_Time.y-_SpeedSpinStarted,0,1);
                    float angle=age*18.8495559;
                    float2 p=labelUV-.5;
                    p=mul(float2x2(cos(angle),-sin(angle),sin(angle),cos(angle)),p);
                    float left=abs(p.x+.12+abs(p.y)*.7);
                    float right=abs(p.x-.12+abs(p.y)*.7);
                    label=(1-smoothstep(.018,.03,min(left,right)))*(1-smoothstep(.18,.21,abs(p.y)));
                }
                float3 ink=lerp(float3(1,1,1),_BaseColor.rgb,.35)*1.6;
                if(_SpeedIcon>.5) ink=float3(0,2.5,4);
                if(_RedFace>.5 || _OrangeLabel>.5) ink=float3(1.6,1.6,1.6);
                if(_RedFace>.5) color*=lerp(1,.17,_Consumed);
                color+=label*_LabelOpacity*lerp(ink,float3(6,0,0),_NumberOverload);
                if (_GravityPreview > .5)
                {
                    float pulse = .15 + .85 * pow(.5 + .5*sin(_Time.y*12.56637),2);
                    float3 warning = lerp(float3(.28,.005,.55),saturate(_BaseColor.rgb),.20);
                    return half4(warning*pulse*smoothstep(.015,.08,d) + label*ink,1);
                }
                float border = .065 * (1-smoothstep(.006-aa,.006+aa,d));
                return half4(lerp(color,float3(border,border,border),_Neutral)+float3(.32,.006,.01)*_RunnerSpikeGlow*saturate(1-abs(input.positionWS.z-_RunnerSpikeZ)/20),1);
            }
            ENDHLSL
        }
    }
}
