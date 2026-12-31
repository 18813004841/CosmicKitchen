Shader "Sanctuary/ZombiePaint" {
 Properties {
   _Wear("Weathering",2D)="gray"{}
   [HideInInspector] _Kind("Model",Float)=1
   [HideInInspector] _ModularHead("Head",Float)=0
   [HideInInspector] _Tint("Tint",Color)=(1,1,1,1)
 }
 SubShader { Pass {
 CGPROGRAM
 #pragma target 3.0
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 sampler2D _Wear;
 half4 _Tint;
 float _Kind,_ModularHead;
 struct Out {float4 pos:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;float4 mask:COLOR;};
 Out vert(float4 v:POSITION,float3 n:NORMAL,float4 c:COLOR,float3 bind:TEXCOORD1){
  Out o;o.pos=UnityObjectToClipPos(v);o.n=mul((float3x3)UNITY_MATRIX_IT_MV,n);
  o.mask=c;o.p=_ModularHead>.5?v.xyz:bind;return o;
 }
 float spot(float2 p,float2 center,float radius){return 1-smoothstep(radius-.0016,radius+.0016,length(p-center));}
 float strokeMask(float2 p,float2 a,float2 b,float w){
  float2 q=p-a,x=b-a;return 1-smoothstep(w-.0015,w+.0015,length(q-x*saturate(dot(q,x)/dot(x,x))));
 }
 // Worn yellow clay. Locations are in the undeformed model, including the arm seams.
 float3 clay(float3 p, float2 uv, float g, float4 mask, bool head){
   float x=p.x,y=p.y;
   float shade=tex2D(_Wear,uv*.78+float2(.14,.34)).g;
   float flakes=shade+.27*(g-.5);
   float3 ochre=lerp(float3(.69,.405,.154),float3(.938,.704,.319),.25+.65*shade);
   ochre*=.89+.18*g;
   ochre=lerp(ochre,float3(.57,.356,.153),.65*smoothstep(.57,.594,flakes));
   ochre=lerp(ochre,float3(.995,.805,.447),.61*smoothstep(.68,.694,flakes));
   float3 umber=float3(.254,.108,.041);
   float2 q=p.xy;
   float crack=0;
   if(head){
     float2 d=float2(abs(x)-.083,y-.009);
     d.y-=.37*d.x;
     ochre*=1-.36*saturate(1-length(d*float2(9,17)));
     if(p.z>.03){
       float2 a=float2(-.096,.104), b=float2(-.058,.127);
       crack=strokeMask(q,a,b,.003)+strokeMask(q,b,float2(-.019,.115),.002)
           +strokeMask(q,b,float2(-.054,.161),.0018);
       float chip=length((q-float2(-.141,.128))*float2(1,1.28))+.048*(g-.5);
       ochre=lerp(float3(.64,.314,.119),ochre,smoothstep(.079,.085,chip));
       ochre+=.14*(1-smoothstep(.001,.005,abs(chip-.086)));
     }

   }else{
     bool arm=abs(x)>.236;
     ochre=lerp(float3(.49,.246,.118),ochre,smoothstep(.012,.23,arm?y-.89:y));
     float2 shoulder=q-float2(.122,1.426);
     float2 shin=q-float2(-.126,.365);
     float chip=min(length(shoulder),length(shin))+.05*(g-.5);
     ochre=lerp(float3(.69,.396,.166),ochre,smoothstep(.066,.075,chip));
     ochre+=.14*(1-smoothstep(.001,.007,abs(chip-.075)));
     float2 s=abs(shoulder.y)<.15 ? shoulder : shin;
     crack=strokeMask(s,float2(-.05,.074),float2(.004,.02),.005)
          +strokeMask(s,float2(.004,.02),float2(-.012,-.018),.004)
          +strokeMask(s,float2(-.012,-.018),float2(.026,-.051),.003)
          +strokeMask(s,float2(.004,.02),float2(.05,.022),.002);
     float2 cut=arm?q-float2(-.406,1.133):shin-float2(0,.096);
     cut.y+=.9*cut.x;
     crack+=saturate(1-abs(cut.x)*31-min(abs(cut.y),abs(cut.y-.033))*114)*2;
   }
   float3 surface=lerp(ochre,umber,saturate(crack));
   if(head && mask.a>.4) surface=mask.a>.94 ? float3(.186,.065,.022) : umber;
   return surface;
 }
 float4 frag(Out i):SV_Target{
   float3 n=normalize(i.n),p=i.p;
   float x=p.x,y=p.y,z=p.z,ax=abs(x);
   float2 uv=float2(x-.27*z,y+.12*z);
   float2 q=p.xy;
   float k=_Kind;
   float4 m=i.mask;
   // Fang's inset eyes use a reserved vertex alpha on the original-only mesh.
   if(k==3 && _ModularHead>.5 && m.a>.8){
     float2 d=float2((ax-.123)/.171,(y+.012)/.151);
     float rad=length(d*float2(1.35,.72));
     float pupil=.68*exp(-rad*6)+1.3*(1-smoothstep(.157,.188,rad));
     return float4(float3(.052,.028,.054)*_Tint.rgb+float3(1,.28,.035)*pupil,1);
   }
   float3 dark=float3(.058,.055,.095),ivory=float3(.99,.881,.643);
   float3 green=float3(.56,.73,.305),jade=float3(.22,.61,.50);
   float3 pigment=k<1.5?green:k<2.5?float3(.57,.79,.795):k<3.5?float3(.96,.787,.56):k<4.5?jade:k<5.5?float3(.81,.57,.23):float3(.92,.819,.645);
   float3 accent=k<1.5?float3(1,.86,.19):k<2.5?float3(.16,.98,1):k<3.5?float3(1,.31,.065):k<4.5?float3(.859,1,.35):k<5.5?float3(1,.237,.034):float3(.158,.97,1);
   float3 emit=0;
   float g=tex2D(_Wear,uv).r;
   float worn=smoothstep(.56,.605,g);
   float3 dye=pigment;
   float2 f=float2(ax,y);
   if(k==5){
    dye=clay(p,uv,g,m,_ModularHead>.5);
   }else if(_ModularHead>.5){
    dye*=.92+.12*y+.075*g;
    if(k<1.5){
     dye*=1-.19*worn;
     if(m.r>m.g+.2){
      dye=lerp(float3(.5,.15,.26),float3(.952,.44,.479),.32+.68*smoothstep(.08,.24,y));
      dye*=1-.23*smoothstep(.51,.58,g);
     }
     if(m.a>.18){
      dye=y<-.075?ivory:y>.079?float3(.142,.201,.092):float3(.995,.726,.069);
      if(y<.08 && y>-.07)emit=accent*.49;
     }
     if(z>.15 && y<.078 && m.a<.18){
      dye=lerp(dye,float3(.175,.288,.095),spot(q,float2(.164,-.057),.017)+spot(q,float2(.132,-.074),.008));
     }
    }else if(k<3.5){
     bool cold=k<2.5;
     float2 eye=cold?float2(.123,-.059):float2(.119,-.001);
     float2 d=f-eye;
     if(!cold)d.y-=d.x*.32;
     float dist=length(d*(cold?float2(1,1.09):float2(1,1.46)));
     float cavity=(1-smoothstep(.078,.109,dist))*step(.001,z);
     if(!cold)cavity=(1-smoothstep(.057,.095,dist))*step(-.24,z);
     dye*=1-.145*worn;
     dye=lerp(dye,dark,cavity);
     if(z>-.24){
      float pupil=cold?length(d):length(d*float2(1.04,.78));
      emit+=accent*(.68*exp(-pupil*38)+1.2*(1-smoothstep(.012,.017,pupil)))*cavity;
      float nose=step(.001,z)*(1-smoothstep(.013,.025,abs(x)+abs(y+(cold?.148:.106))*.75));
      dye=lerp(dye,dark,nose);
      float2 a=float2(.065,.223),b=float2(.084,.151),c=float2(.053,.132);
      float scar=strokeMask(q,a,b,.004)+strokeMask(q,b,c,.004)+strokeMask(q,c,float2(.073,.077),.002)+strokeMask(q,b,float2(.141,.134),.002);
      dye=lerp(dye,dark,saturate(scar)*.81);
      if(!cold && y<-.158)dye=ivory;
     }
    }else if(k<4.5){
     dye=lerp(jade,float3(.149,.412,.35),.72*worn);
     if(z>.08){
      float seamEdge=strokeMask(q,float2(-.186,-.01),float2(-.045,-.204),.005);
      dye=lerp(dye,float3(.128,.36,.33),smoothstep(.187,.19,-x-y));
      dye=lerp(dye,dark,seamEdge);
      float seam=abs(x+y+.197);
      if(x<-.036 && y<-.015 && seam<.018 && abs(frac((x-y)*13)-.5)<.079)dye=ivory;
      dye*=1-.28*(spot(q,float2(.151,-.046),.013)+spot(q,float2(.176,-.024),.007));
     }
     if(m.a>.4)dye=m.r>.5?ivory:dark;
     if(m.a>.94){dye=accent;emit=.63*accent;}
    }else{
     dye=m.r>.73?ivory:float3(.77,.607,.411);
     dye*=.89+.14*g-.08*worn;
     if(m.a>.2)dye=dark;
     if(m.b>.77)emit=accent*1.32;
    }
   }else{
    float h=y+.36*x+.011*sin(x*28+y*14);
    float H=(ax>.238 ? y+.105*x+.005*sin(x*28+y*14) : h)*14;
    float tape=frac(H);
    float bandEdge=step(.075,tape);
    float3 wrap=lerp(float3(.51,.394,.30),ivory,.54+.31*sin(floor(H)*17)+.1*g);
    bool arm=ax>.238;
    bool foot=y<.139;
    bool chest=y>1.05 && ax<.20;
    float3 shadow=pigment*.32+dark*.58;
    dye=lerp(shadow,pigment*.88,smoothstep(.13,.49,y))*(1-.19*worn);
    if(k<1.5 || (k>3.5 && k<4.5)){
      if((arm && x>.24 && h<1.44) || (!arm && y>.16 && y<.385 && x<0)) dye=wrap*(.53+.47*bandEdge);
      if(!arm && y>.82 && y<1.16)dye=shadow;
      if(chest && h>1.28 && h<1.39)dye=k<1.5?float3(.5,.19,.18):float3(.139,.286,.25);
      if(h>.4 && abs(frac(h*5)-.5)<.024)dye*=.42;
    }else if(k<3.5){
      dye=dark*1.38;
      if(!foot && (arm || y<1.035)){
       float cut=abs(frac(y*2.16+.19)-.5);
       if(cut<.415)dye=pigment*(.86+.15*g);
       if(cut>.445)emit=accent*.86;
      }
      if(chest){
       float rib=frac((y+ax*.48)*14);
       if(rib>.32 && ax<.088)dye=pigment;
       if(ax<.012)emit=accent*.76;
      }
    }else{
      dye=lerp(dark,wrap,bandEdge);
      if((h>.46 && h<.526) || h>1.39 && h<1.45){dye=dark;emit=.74*accent;}
    }
    if(foot){dye=lerp(dark,shadow,smoothstep(.02,.115,y));if(y>.074 && y<.084)emit+=accent*.48;}
   }
   float key=saturate(dot(n,float3(-.57,.77,.33)));
   float rim=pow(1-saturate(n.z),3);
   float3 color=dye*_Tint.rgb*(float3(.52,.51,.61)+key*float3(.72,.68,.57));
   if(k==5)color=dye*_Tint.rgb*(float3(.72,.71,.70)+key*float3(.45,.42,.36));
   color+=rim*float3(.22,.28,.37)+pow(key,24)*.092+emit;
   if(k==5 && _ModularHead>.5 && m.a>.4)color=dye*_Tint.rgb;
   return float4(color,1);
 }
 ENDCG
 }}
}