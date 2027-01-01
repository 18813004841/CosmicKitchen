Shader "Sanctuary/Vitals"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite",2D)="white"{}
        _Vitals ("Health, loss trail, shield, ally",Vector)=(1,1,0,0)
        [PerRendererData] _HideLevel ("Hide level badge",Float)=0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            V vert(float4 p:POSITION,float2 uv:TEXCOORD0)
            {
                V o;
                o.pos=UnityObjectToClipPos(p);
                o.uv=uv;
                return o;
            }
            half4 _Vitals;
            half _HideLevel;
            half4 frag(V i):SV_Target
            {
                float2 p=i.uv*float2(128,48)-float2(0,24);
                // Center the health segment alone for rescued civilians.
                p.x+=_HideLevel*15.5;
                float2 q=abs(p-float2(22,0));
                float badge=max(max(q.x,q.y),q.x+q.y-11);
                if(_HideLevel>.5)badge=128;
                float end=p.x-.32*p.y;
                float rail=max(abs(p.y)-11,max(end-122,_HideLevel>.5?37-end:22-p.x));
                float aa=max(1,fwidth(p.x));
                float shield=max(abs(p.y+14)-4,max(end-119,39-end));
                half3 dark=half3(.035,.058,.10);
                half3 team=lerp(half3(1,.22,.16),half3(.08,.91,.65),_Vitals.w);
                half3 rim=lerp(team,half3(1,1,1),.35);
                half3 c=dark;
                if(rail < -3)
                {
                    float ratio=saturate((end-40)/79);
                    c=half3(.19,.22,.27);
                    if(ratio<_Vitals.y)c=half3(1,.79,.48);
                    if(ratio<_Vitals.x)
                    {
                        c=team*(.90+p.y*.021)+step(4,p.y)*.21;
                        float mark=abs(frac(ratio*4+.5)-.5);
                        if(ratio>.1 && ratio<.9)c*=.68+.32*smoothstep(.012,.065,mark);
                    }
                }
                float edge=min(badge-21,rail);
                if(_Vitals.z>0)
                {
                    edge=min(edge,shield);
                    if(shield< -1.5 && end<40+79*_Vitals.z)c=half3(.19,.70,1);
                }
                c=lerp(c,dark,saturate(.5+(22-badge)/aa));
                c=lerp(c,rim,saturate(.5+(19-badge)/aa));
                c=lerp(c,dark+team*(.08+.003*p.y),saturate(.5+(16-badge)/aa));
                return half4(c,saturate(.5-edge/aa));
            }
            ENDCG
        }
    }
}
