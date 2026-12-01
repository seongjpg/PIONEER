Shader "PIONEER/Function Review/Drawn Smoke r32"
{
    Properties
    {
        [NoScaleOffset] _Eddies ("Volume density atlas", 2D)="white"{}
        _Density ("Optical density", Range(.2,4))=2.35
        _CornerRadius ("Corner radius (local units)", Range(.076,.30)) = .22
        [HideInInspector] _ReviewTime ("Time override", Float)=-1
    }
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Pass
        {
            Cull Back ZWrite Off ZTest LEqual Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _Eddies;
            float _Density,_CornerRadius,_ReviewTime;
            struct Varyings {float4 pos:SV_POSITION;float3 local:TEXCOORD0;};
            Varyings vert(appdata_base v){Varyings o;o.pos=UnityObjectToClipPos(v.vertex);o.local=v.vertex.xyz;return o;}
            float2 address(float layer,float2 xy)
            {
                return (float2(fmod(layer,8),floor(layer*.125))*34+1.5+xy*32)/float2(272,136);
            }
            float3 weather(float3 uvw)
            {
                uvw=frac(uvw);float slice=uvw.z*32;float k=floor(slice);
                float3 a=tex2Dlod(_Eddies,float4(address(k,uvw.xy),0,0)).rgb;
                float3 b=tex2Dlod(_Eddies,float4(address(fmod(k+1,32),uvw.xy),0,0)).rgb;
                return lerp(a,b,frac(slice));
            }
            float field(float3 p,float phase,out float light)
            {
                float3 outside=abs(p)-(.5-_CornerRadius);
                float box=length(max(outside,0))+min(max(outside.x,max(outside.y,outside.z)),0)-_CornerRadius;
                float edge=smoothstep(.004,.096,-box);
                float s=saturate(p.x+.5);
                float pull=smoothstep(.29,1,s);
                float width=lerp(1.06,.29,pull);
                float turn=.70*s+.19*sin(6.283185*(phase-s*.39));
                float2 centre=.055*float2(sin(6.283185*(phase-s*.57)),cos(6.283185*(phase+s*.41)))*(1-.63*pull);
                float2 q=p.yz-centre;
                float2 twisted=float2(q.x*cos(turn)-q.y*sin(turn),q.x*sin(turn)+q.y*cos(turn))/width;
                // Axial features move faster towards the exit. Their two transverse
                // coordinates contract together, producing converging three-dimensional billows.
                float axial=.80*s-.30*s*s-phase;
                float3 n=weather(float3(axial+.06*twisted.y,.80*twisted.x+.38,.80*twisted.y+.16));
                float billow=smoothstep(.19,.78,.65*n.r+.20*n.g+.15*n.b);
                float roll=1-smoothstep(.025,.21,abs(n.r-.52+.12*(n.g-.5)));
                float fold=smoothstep(.29,.87,.5+.5*cos(6.283185*(2*axial+.27*(n.g-.5)+.25*dot(twisted,twisted))));
                float intake=exp2(-5.4*dot(q,q)/max(width*width,.075));
                float mass=.285+.58*billow+.15*roll+.30*fold;
                float feed=lerp(1,.29+1.36*intake,pull);
                light=saturate(.10+.29*n.b+.32*billow+.17*roll+.30*fold+.41*p.y-.16*pull);
                return edge*mass*feed;
            }
            half4 frag(Varyings i):SV_Target
            {
                float3 cam=mul(unity_WorldToObject,float4(_WorldSpaceCameraPos,1)).xyz;
                float3 ray=normalize(unity_OrthoParams.w>.5?mul((float3x3)unity_WorldToObject,-UNITY_MATRIX_V[2].xyz):i.local-cam);
                float3 denom=lerp(-max(abs(ray),.0001),max(abs(ray),.0001),step(0,ray));
                float3 exits=max((-.5-i.local)/denom,(.5-i.local)/denom);
                float len=max(0,min(exits.x,min(exits.y,exits.z)));const int count=18;
                float stepLen=len/count,trans=1;float3 p=i.local+ray*stepLen*.5,col=0;
                float phase=frac((_ReviewTime>=0?_ReviewTime:_Time.y)/4.8);
                [loop] for(int n=0;n<count;n++)
                {
                    float l;float density=field(p,phase,l);
                    float a=1-exp(-density*_Density*stepLen);
                    float3 tint=lerp(float3(.080,.103,.127),float3(.73,.75,.74),l);
                    col+=trans*a*tint;trans*=1-a;p+=ray*stepLen;
                }
                return half4(col*.84,(1-trans)*.84);
            }
            ENDCG
        }
    }
}
