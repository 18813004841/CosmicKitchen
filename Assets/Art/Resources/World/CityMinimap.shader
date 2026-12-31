Shader "Sanctuary/CityMinimap"
{
    Properties { _MainTex("Plan",2D)="black"{} }
    SubShader
    {
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Layout,_Player,_CitySize;
            struct Data { float4 pos:SV_POSITION; float2 p:TEXCOORD0; };
            Data vert(float4 v:POSITION)
            {
                Data o;
                o.p=v.xy*2;
                float2 ndc=(_Layout.xy+v.xy*_Layout.z)*2/_ScreenParams.xy-1;
                o.pos=float4(ndc.x,ndc.y*_ProjectionParams.x,0,1);
                return o;
            }
            float aa(float d){return 1-smoothstep(-1/_Layout.z,1/_Layout.z,d);}
            float playerArrow(float2 p)
            {
                float2 f=normalize(_Player.zw);
                float x=abs(dot(p,float2(f.y,-f.x))),y=dot(p,f);
                return max((x*2.32+y-.185)*.4,-x*.51-y-.05);
            }
            fixed4 frag(Data i):SV_Target
            {
                float2 p=i.p;
                float r=length(p);
                clip(1-r);
                float3 ink=float3(.045,.077,.083);
                float3 cyan=float3(.06,.95,.84);
                if(_Layout.w==0)
                {
                    float d=playerArrow(p*.27)/.27;
                    float3 icon=lerp(ink,1,aa(d-.066));
                    return fixed4(lerp(icon,cyan,aa(d+.015)),aa(d-.15));
                }
                float2 uv=.5+(_Player.xy+p*_Layout.w)/_CitySize.xy;
                float3 gold=float3(1,.81,.39);
                float3 col=tex2D(_MainTex,uv).rgb;
                if(any(uv<0)||any(uv>1))col=ink;
                col*=1-.26*smoothstep(.64,.93,r);
                col=lerp(col,ink,aa(.93-r));
                col=lerp(col,float3(.76,.73,.58),aa(abs(r-.953)-.009));
                float2 q=abs(p);
                float tick=max(min(q.x,q.y)-.013,.86-max(q.x,q.y));
                col=lerp(col,float3(.98,.95,.81),aa(tick));
                // North index and a player arrow in the same X/Z coordinates as the plan.
                col=lerp(col,gold,aa(max(q.x*1.42+p.y-.985,.84-p.y)));
                float arrow=playerArrow(p);
                col=lerp(col,ink,aa(arrow-.039));
                col=lerp(col,1,aa(arrow-.016));
                col=lerp(col,cyan,aa(arrow+.005));
                return fixed4(col,aa(r-.988)*.98);
            }
            ENDCG
        }
    }
}
