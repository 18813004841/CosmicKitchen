Shader "Sanctuary/BossImpact"
{
 SubShader
 {
  Tags { "Queue"="Transparent+11" "RenderType"="Transparent" }
  Pass
  {
   Cull Off ZWrite Off Blend One OneMinusSrcAlpha
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   struct Out { float4 pos:SV_POSITION; float3 uv:TEXCOORD0; half4 tint:COLOR; };
   Out vert(appdata_full v)
   {
       Out o;
       float3 p=UnityObjectToViewPos(v.vertex);
       p.xy+=v.texcoord1.xy*length(unity_ObjectToWorld._m00_m10_m20);
       o.pos=mul(UNITY_MATRIX_P,float4(p,1));
       o.tint=v.color;
       o.uv=v.texcoord.xyz;
       return o;
   }
   half4 frag(Out i):SV_Target
   {
       half3 c=i.tint.rgb;
       half a=i.tint.a;
       float2 q=i.uv.xy;
       float phase=frac(i.uv.z)*6.283;
       if(i.uv.z>=3 && i.uv.z<4)
       {
           float h=q.y*.5+.5;
           float t=_Time.y*7+phase;
           float bend=sin(7*h-t)*.22+sin(13*h-1.3*t)*.09;
           float w=abs(q.x+bend*(.45+h));
           float v=1-h-w*(1.04+.35*h)+.09*sin(11*q.x+8*h-t);
           float flame=smoothstep(0,.17,v)*smoothstep(0,.22,h);
           half3 heat=lerp(half3(1,.07,.002),half3(1,.75,.028),smoothstep(.12,.62,v));
           return half4(a*(heat*flame+.28*c*saturate(1-length(q))),.46*a*flame);
       }
       if(i.uv.z>=7)
       {
           // Folded rice paper, cinnabar border, seal and linked brush strokes.
           float x=abs(q.x), y=q.y;
           float border=max(x,abs(y-.5)*2);
           float ink=1-smoothstep(.022,.055,abs(border-.86));
           float stamp=max(x,abs(y-.19)*5.6);
           ink=max(ink,1-smoothstep(.056,.1,abs(stamp-.4)));
           ink=max(ink,1-smoothstep(.055,.11,abs(x+abs(y-.19)*5.5-.235)));
           float crossbar=min(abs(y-.36),min(abs(y-.46),abs(y-.72)));
           float rune=min(max(crossbar*5,x-.52),abs(q.x+.23*sin(23*y)));
           rune=min(rune,abs(x-abs(y-.56)*3.2));
           ink=max(ink,(1-smoothstep(.05,.115,rune))*step(.29,y)*step(y,.83));
           half3 paper=lerp(half3(1,.67,.21),half3(1,.86,.43),.5+.35*sin(y*8)+.15*cos(y*25+q.x));
           return half4(lerp(paper,half3(.68,.045,.014),ink)*a,a);
       }
       if(i.uv.z>=6)
       {
           half r=length(q);
           half rim=1-smoothstep(.025,.18,abs(r-.78));
           half gleam=1-smoothstep(.05,.29,length(q-half2(-.32,.39)));
           half inside=1-smoothstep(.6,.92,r);
           return half4(a*(c*(.15*inside+rim*(.48+.29*q.y))+gleam),a*.13*inside);
       }
       if(i.uv.z>=4)
       {
           float t=_Time.y*2.8+phase;
           q.x+=.13*sin(q.y*5-t)+.06*sin(q.y*11-t*1.6);
           float f=length(q)+.11*sin(q.x*6+t)*sin(q.y*8-t)+.065*cos(12*q.x+7*q.y-t);
           float density=(1-smoothstep(.19,1,f))*a;
           if(i.uv.z<5) c+=half3(.18,.034,.26)*smoothstep(.42,.8,f);
           return half4(c*density,density);
       }
       if(i.uv.z>1.5) return half4(c*a,a);
       half d=i.uv.z>.5?length(i.uv.xy):abs(i.uv.y);
       half glow=saturate(1-d);
       half core=1-smoothstep(.03,.22,d);
       return half4(a*(c*glow*glow+lerp(c,half3(1,1,1),.68)*core),0);
   }
   ENDCG
  }
 }
}

