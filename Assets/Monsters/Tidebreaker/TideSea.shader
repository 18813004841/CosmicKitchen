Shader "Tide/Sea" {
SubShader {Pass {Cull Off
CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
struct V{float4 pos:SV_POSITION;float3 p:TEXCOORD0;};
float clockT,power,wave;
V vert(appdata_full a){V o;o.pos=UnityObjectToClipPos(a.vertex);o.p=mul(unity_ObjectToWorld,a.vertex).xyz;return o;}
float4 frag(V i):SV_Target{
 float2 p=i.p.xz;float r=length(p);float t=clockT*1.04719755;
 float2 u=p*2.1;
 for(int k=0;k<4;k++)u+=.48*sin(u.yx*1.4+float2(t,-t)+k*1.7);
 float c=abs(sin(u.x)+cos(u.y));
 float3 b=float3(.018,.05,.118)+float3(.014,.19,.27)*exp(-.024*r*r);
 b+=float3(.01,.22,.26)*(.08+.38*exp(-c*6)+.10*sin(u.x*2))*exp(-r*.16);
 float d=r+.033*sin(7*p.x+sin(t))+.05*sin(6*p.y+t);
 float f=.5+.5*cos(d*9-t*5);
 b+=float3(.04,.64,.84)*(pow(f,14)*.4+.12)*exp(-abs(r-1.8)*.85)*(.57+power);
 float w=d-wave*6;
 if(wave>=0)b+=float3(.12,.82,1)*(exp(-abs(w)*6)+.28*exp(-abs(w+.36)*14))*(1-smoothstep(.63,1.25,wave));
 b*=1-.79*exp(-dot(p*float2(.64,1.4),p*float2(.64,1.4)));
 return float4(b,1);
}
ENDCG
}}}
