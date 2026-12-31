Shader "Sanctuary/RadioBuddy"
{
    Properties
    {
        [PerRendererData] _MainTex ("Workshop",2D)="white" {}
        _Pose ("Yaw, nod, blink, gaze",Vector)=(0.27,0,1,0)
        _Pulse ("Beat",Float)=0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off Lighting Off
        ZTest [unity_GUIZTestMode]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Pose;
            float _Pulse;
            struct V {float4 pos:SV_POSITION; float2 uv:TEXCOORD0;};
            V vert(appdata_base v)
            {
                V o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord;
                return o;
            }
            float edge(float dist){return 1-smoothstep(-.7,.7,dist);}
            float oval(float2 p,float2 radius){return edge((length(p/radius)-1)*min(radius.x,radius.y));}
            float segment(float2 p,float2 a,float2 b)
            {
                float2 d=b-a;
                return length(p-a-d*saturate(dot(p-a,d)/dot(d,d)));
            }
            float3 metal(float v)
            {
                return float3(.022,.48,.56)*(.71-.54*v)
                    +float3(.67,.95,1)*exp2(-70*(v+.66)*(v+.66));
            }
            float3 ear(float3 base,float2 p,float side,float yaw)
            {
                float facing=saturate(.20-side*yaw*1.42);
                float2 q=p-float2(side*51*cos(yaw),6);
                float2 radius=float2(14+5*facing,26);
                float3 c=lerp(base,float3(.016,.021,.03),oval(q,radius+2));
                float v=q.y/26;
                c=lerp(c,metal(v)*.8,oval(q,radius));
                q.x-=side*4;
                c=lerp(c,float3(.028,.06,.076),oval(q,radius-2));
                c=lerp(c,metal(v),oval(q,radius-4));
                q.x-=side*2;
                float2 r=float2(4+10*facing,18);
                c=lerp(c,float3(.018,.13,.15),oval(q,r+1.6));
                c=lerp(c,float3(.05,.96,1),oval(q,r));
                c=lerp(c,float3(.028,.075,.093)-v*.045,oval(q,r-1.5));
                float2 w=q/float2(r.x,17);
                w.y/=1+_Pulse*.29;
                float traceDist=min(segment(w,float2(-.89,0),float2(-.36,0)),segment(w,float2(.32,0),float2(.89,0)));
                traceDist=min(traceDist,segment(w,float2(-.36,0),float2(-.19,-.43)));
                traceDist=min(traceDist,segment(w,float2(-.19,-.43),float2(.04,.43)));
                traceDist=min(traceDist,segment(w,float2(.04,.43),float2(.20,-.21)));
                traceDist=min(traceDist,segment(w,float2(.20,-.21),float2(.32,0)));
                return c+float3(.12,.81,.9)*exp2(-traceDist*traceDist*102)*smoothstep(.05,.32,facing);
            }

            float4 frag(V i):SV_Target
            {
                float2 xy=float2(i.uv.x,1-i.uv.y)*float2(941,1672);
                float2 p=xy-float2(466,362);
                float3 room=tex2D(_MainTex,i.uv).rgb;
                // Reuse adjacent sill and timber in the narrow area behind the head.
                float2 backUV=float2((599+p.x*.66)/941.,i.uv.y);
                float3 wood=tex2D(_MainTex,backUV).rgb;
                wood+=float3(.16,.076,.015)*saturate(-p.x/65)*smoothstep(316,357,xy.y);
                float patch=smoothstep(298,303,xy.y)*(1-smoothstep(68,76,abs(p.x)))*(1-smoothstep(410,414,xy.y));
                float3 c=lerp(room,wood,patch);
                c=lerp(c,float3(.025,.033,.044),oval(p-float2(0,54),float2(36,31))*edge(xy.y-413));
                float yaw=_Pose.x, nod=_Pose.y;
                float roll=.045*sin(yaw*4)+.024*nod;
                p-=float2(yaw*7,1+nod*4.2);
                p=mul(float2x2(cos(roll),sin(roll),-sin(roll),cos(roll)),p);
                float2 band=(p+float2(0,2))/float2(57,56);
                float d=length(band);
                float top=edge(p.y);
                c=lerp(c,float3(.012,.027,.04),top*edge((abs(d-.958)-.083)*56));
                c=lerp(c,metal(band.y*.57)*.91,top*edge((abs(d-1)-.031)*56));
                float3 leftCup=ear(c,p,-1,yaw);
                float3 rightCup=ear(c,p,1,yaw);
                c=p.x<0 ? leftCup : rightCup;
                // Front hemisphere with fixed amber desk light and cool window rim.
                float2 uv=p/47;
                float3 n=float3(uv,sqrt(saturate(1-dot(uv,uv))));
                float3 head=float3(.025,.03,.044)+float3(.12,.135,.16)*saturate(.22-n.y);
                head+=float3(.29,.16,.073)*pow(saturate(dot(n,float3(-.84,-.48,.25))),5);
                head+=float3(.13,.17,.21)*pow(saturate(dot(n,float3(.28,-.86,.43))),8);
                head+=float3(.47,.63,.78)*pow(1-n.z,3)*saturate(.2-n.y);
                float angle=yaw+_Pose.w;
                float x=n.x*cos(angle)-n.z*sin(angle);
                float z=n.z*cos(angle)+n.x*sin(angle);
                float pitch=nod*.114+.025;
                float2 e=float2(abs(x)-.336,n.y*cos(pitch)-z*sin(pitch));
                float open=_Pose.z;
                e.y+=(1-open)*(.05-2.1*e.x*e.x);
                float2 eyeSize=float2(.15,.024+.246*open);
                float eye=oval(e*47,eyeSize*47)*step(.4,z);
                head+=float3(.16,.14,.105)*exp2(-dot(e,e)*22)*open*step(.4,z);
                head=lerp(head,float3(1,.972,.91),eye);
                c=lerp(c,head,edge(length(p)-47));
                c=ear(c,p,-sign(yaw),yaw);
                // The original fingers stay planted on the near edge of the desk.
                float2 hand=xy-float2(463,413);
                float h=max(oval(hand+float2(65,1),float2(23,14)),oval(hand-float2(65,-2),float2(23,14)));
                c=lerp(c,room,max(h,smoothstep(412,414,xy.y)));
                return float4(c,1);
            }
            ENDCG
        }
    }
}
