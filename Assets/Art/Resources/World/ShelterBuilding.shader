Shader "Sanctuary/ShelterPortal"
{
    Properties
    {
        _Charge ("Extraction", Float) = 0
        _Fade ("Visible", Float) = 1
        _Slope ("Door skew", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Charge,_Fade,_Slope,_Clock;
            struct v2f {float4 pos:SV_POSITION;float2 q:TEXCOORD0;};
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.q=(v.texcoord.xy-.5)*3.6;
                o.q.y+=o.q.x*_Slope;
                return o;
            }
            half4 frag(v2f i):SV_Target
            {
                float2 q=i.q;
                float edge=max(max(abs(q.x),abs(q.y)),(abs(q.x)+q.y-1.68)*.7071+1);
                float d=edge-1;
                float mask=1-smoothstep(-.025,.025,d);
                float t=_Clock*1.85+_Charge*8;
                float3 aqua=float3(.09,1,.78);
                float halo=exp2(-abs(d)*6)*(.5+.09*sin(t)+_Charge*.28);
                float beam=1-smoothstep(.016,.061,abs(d));
                float3 rgb=aqua*halo+float3(.55,1,.86)*beam;
                if(mask>0)
                {
                    float r=length(q);
                    float a=atan2(q.y,q.x+.0001);
                    float spiral=5*a+15*r+t*2+sin(a*3-t+r*6);
                    float streak=pow(saturate(.5+.5*sin(spiral)),7);
                    float filaments=pow(saturate(.5+.5*sin(2*spiral+13*r)),16);
                    float wave=.48+.38*cos(r*28+t*4+a*2);
                    float core=exp2(-r*8);
                    float glow=streak*wave*.73+filaments*.27+core*1.6;
                    rgb+=mask*(float3(.008,.08,.16)+aqua*(glow+.08+.1*r*r+_Charge*.22)+core*1.25);
                }
                return half4(rgb,mask)*_Fade;
            }
            ENDCG
        }
    }
}
