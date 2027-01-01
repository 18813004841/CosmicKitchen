Shader "Sanctuary/CityBarrier"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Data { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            Data vert(float4 p:POSITION,float2 uv:TEXCOORD0)
            {
                Data o;
                o.pos=UnityObjectToClipPos(p);
                o.uv=uv;
                return o;
            }
            float hash(float2 p){return frac(52.982*frac(dot(p,float2(.06711056,.00583715))));}
            fixed4 frag(Data i):SV_Target
            {
                float x=i.uv.x, d=i.uv.y, t=_Time.y;
                float pulse=.5+.5*sin(x*1.65-t*2.4);
                float aa=max(.008,fwidth(d)*.6);
                float core=1-smoothstep(.024-aa,.024+aa,abs(d));
                float halo=exp2(-abs(d)*5.5);
                float veil=smoothstep(-.04,.1,d)*(1-smoothstep(.28,2.75,d));
                float2 p=i.uv/.72;
                float2 span=float2(1,1.73205);
                float2 a=(frac(p/span+.5)-.5)*span;
                float2 b=(frac(p/span)-.5)*span;
                float2 cell=dot(a,a)<dot(b,b)?a:b;
                float seed=hash(floor((p-cell)*2+.25));
                float2 q=abs(cell);
                float dist=.5-max(q.x,dot(q,float2(.5,.866025)));
                float hexEdge=1-smoothstep(.003,.013+fwidth(dist),dist);
                float wave=exp2(-6*abs(d-2.7*frac(.31*t+.09*sin(x*1.1))));
                float spark=pow(saturate(sin(seed*43-t*2.1)),8);
                float2 drift=float2(x*3.2,d*1.3-t*.62);
                float2 mote=frac(drift)-.5;
                float dust=exp2(-dot(mote,mote)*108)*step(.66,hash(floor(drift)));
                float3 aqua=float3(.09,.85,1);
                float3 col=float3(.66,1,1)*core+halo*aqua*(.48+.24*pulse);
                col+=veil*(float3(.012,.16,.32)*(.9+.6*seed)+aqua*(hexEdge*(.28+.42*spark+.25*wave)+.20*wave+.10*spark));
                col+=veil*dust*float3(.64,1,1);
                return fixed4(col,saturate(.82*core+.25*halo+veil*(.39+hexEdge*.14)));
            }
            ENDCG
        }
    }
}
