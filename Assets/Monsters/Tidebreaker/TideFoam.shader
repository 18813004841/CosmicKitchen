Shader "Tide/Foam" {
SubShader { Tags {"Queue"="Transparent"} Pass { Cull Off ZWrite Off Blend SrcAlpha One
CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
struct V{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float4 col:COLOR;};
float mode;
V vert(appdata_full a){V o;o.pos=UnityObjectToClipPos(a.vertex);o.uv=a.texcoord.xy;o.col=a.color;return o;}
float4 frag(V i):SV_Target{
 float2 p=i.uv*2-1; float d=length(p);
 float a=saturate(1-d);
 if(mode<.5)a=a*a*.5+smoothstep(.42,.73,a)+.36*exp(-abs(d-.57)*28);
 else if(mode<1.5)a=pow(a,3);
 else {float v=i.uv.y;float q=sin(i.uv.x*120+v*12)*.03; a=(.4*pow(v,2)+.78*exp(-abs(v-.84-q)*17)+.35*exp(-abs(v-.51+q)*40))*smoothstep(0,.12,1-v);}
 return float4(i.col.rgb,i.col.a*a);
}
ENDCG
}}}
