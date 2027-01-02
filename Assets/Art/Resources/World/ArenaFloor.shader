Shader "Sanctuary/ArenaFloor"
{
    Properties
    {
        _MainTex ("Ground", 2D) = "white" {}
        _Element ("Element", Float) = 0
        _PortalRadius ("Portal radius", Float) = 0
        _ArenaHalf ("Arena half size", Vector) = (13.5,26,0,0)
    }
    SubShader
    {
        Tags {"RenderType"="Opaque"}
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Element, _PortalRadius;
            float2 _ArenaHalf;
            struct Output { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float2 world:TEXCOORD1; };
            Output vert(appdata_base v)
            {
                Output o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.world=mul(unity_ObjectToWorld,v.vertex).xz;
                o.uv=.5+o.world*.5/_ArenaHalf;
                return o;
            }
            half4 frag(Output i):SV_Target
            {
                float2 extent=_ArenaHalf-2.15;
                float corner=saturate((abs(i.world.x)/extent.x-.34)/.66);
                extent.y*=.89-.26*corner;
                float2 beyond=abs(i.world)-extent;
                float border=max(beyond.x,beyond.y);
                float fog=smoothstep(0,6,border);
                float2 uv=1-abs(1-abs(i.uv));
                half3 c=tex2D(_MainTex,uv).rgb;
                float t=_Time.y;
                float2 p=i.uv*float2(22,42);
                float pulse=sin(t*1.6+p.x+sin(p.y*.4+t));
                half light=max(c.r,max(c.g,c.b));
                if(_Element==5)
                    pulse=sin(t*8+p.y)*sin(t*5+p.x)*saturate((c.r-c.b)*4)*2;
                if(_Element==4)
                    pulse=sin(p.y*9+sin(p.x*2+t)+t*3)*saturate((c.b-c.r)*4);
                c*=1+.09*pulse*light;
                c=lerp(c,half3(.045,.072,.092),.88*fog);
                c+=half3(.1,.64,.61)*(.46*exp2(-abs(border)*5)+.42*(1-smoothstep(.015,.07,abs(border))));
                if(_PortalRadius>0 && dot(i.world,i.world)<1.96*_PortalRadius*_PortalRadius)
                {
                    float2 v=i.world/_PortalRadius;
                    float r=length(v);
                    float a=atan2(v.y,v.x+.00001);
                    float ring=abs(r-1);
                    float glow=exp2(-ring*10);
                    float glyph=abs(r-.82)+abs(frac((a+t*.23)*1.90986)-.5)*.32;
                    float marks=1-smoothstep(.014,.034,abs(glyph-.105));
                    float inner=abs(r-.58)-.032*cos(6*a-t*1.8);
                    float ink=1-smoothstep(.015,.036,min(ring,abs(inner)));
                    float arc=step(.1,cos(a*4+t*2))*(1-smoothstep(.012,.03,abs(r-1.1)));
                    float sweep=frac(r-t*.48);
                    c=lerp(c,half3(.02,.16,.21),.66*(1-smoothstep(.97,1.06,r)));
                    c+=half3(.02,.68,.64)*(.8*glow+.32*sweep*sweep*saturate(1-r));
                    c=lerp(c,half3(.72,1,.97),saturate(marks+ink+arc));
                }
                return half4(c,1);
            }
            ENDCG
        }
    }
}
