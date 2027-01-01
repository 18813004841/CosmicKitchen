Shader "Sanctuary/S1Cabin"
{
    Properties
    {
        _Open ("Cutaway",Range(0,1))=0
    }
    SubShader
    {
        Pass
        {
            Cull Off
            ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "RoomVisibility.cginc"
            float _Open;
            float4 _Viewer;
            struct Data {float4 pos:SV_POSITION; float3 uv:TEXCOORD0; float cover:TEXCOORD1; float3 local:TEXCOORD2; float3 relative:TEXCOORD3; fixed4 color:COLOR;};
            Data vert(float4 p:POSITION, float3 uv:TEXCOORD0, fixed4 tint:COLOR)
            {
                Data o;
                o.local=p.xyz;
                o.cover=step(9.5,uv.z);
                uv.z-=o.cover*10;
                p.y-=max(0,p.y-.16)*.78*_Open*(1-o.cover);
                o.pos=UnityObjectToClipPos(p);
                o.relative=UnityObjectToViewPos(p.xyz)-mul(UNITY_MATRIX_V,_Viewer).xyz;
                o.uv=uv;
                o.color=tint;
                return o;
            }
            fixed4 frag(Data i):SV_Target
            {
                float obstruction=roomOcclusion(mul(unity_ObjectToWorld,float4(i.local,1)).xyz,_Open);
                if(i.cover>.5 || obstruction>0)
                {
                    float fade=max(_Open,obstruction);
                    if(_Viewer.w>.5 && i.relative.z>.5 && i.local.y>2.5)
                        fade=max(fade,1-smoothstep(1.05,2.65,length(i.relative.xy)));
                    clip(frac(52.982*frac(dot(floor(i.pos.xy),float2(.06711056,.00583715))))-fade);
                }
                float t=i.uv.z;
                float2 uv=i.uv.xy;
                float3 face=abs(normalize(cross(ddx(i.local),ddy(i.local))));
                float2 st=float2(face.x>face.z?i.local.z:i.local.x,i.local.y);
                if(face.y>.72)st=i.local.xz;
                float2 grad=max(fwidth(uv),.0001);
                float2 border=min(uv,1-uv)/grad;
                float rim=min(border.x,border.y);
                half3 ink=half3(.125,.122,.18);
                half3 rgb=i.color.rgb;
                float luma=dot(rgb,half3(.3,.56,.14));
                rgb=lerp(half3(luma,luma,luma),rgb,1.44);
                rgb=rgb*.91+half3(.012,.024,.066);
                float2 chip=st*float2(2.1,3.3);
                float3 rnd=frac(floor(chip).xyx*float3(.1031,.103,.0973));
                rnd+=dot(rnd,rnd.yzx+33.33);
                float2 seed=frac((rnd.xx+rnd.yz)*rnd.zy);
                float2 flake=abs(frac(chip)-.18-.62*seed);
                float mark=step(flake.x+1.8*flake.y,.13+.15*seed.y)*step(.84,seed.x);
                if(t>2.5 && t<4.5)
                {
                    // Corrugated steel and staggered roof tiles, with chipped enamel.
                    half3 cool=lerp(half3(.22,.45,.51),half3(.295,.40,.53),step(3.5,t));
                    half3 enamel=lerp(cool,half3(.79,.32,.19),smoothstep(-.01,.092,rgb.r-rgb.b));
                    rgb=enamel*(.66+.65*luma);
                    float2 tile=uv*float2(8,7);
                    if(t>3.5)tile.x+=.5*fmod(floor(tile.y),2.);
                    float2 f=frac(tile);
                    float2 seam=min(f,1-f);
                    rgb*=.9+.15*frac(52.98*frac(dot(floor(tile),float2(.06711,.005837))));
                    rgb+=.12*step(f.x,.16)+.08*step(.865,f.y);
                    if(t<3.5)rgb-=.112*step(.79,f.x);
                    rgb=lerp(rgb,ink,.65*max(step(seam.x,.036),step(seam.y,t>3.5?.054:.013)));
                    rgb=lerp(rgb,half3(.48,.23,.19),mark*.7);
                }
                else if(t>.5)
                {
                    if(face.y>.72)
                    {
                        // Large slabs on rooftops, lighter tiles on exposed ground floors.
                        float2 f=frac(st*(i.cover>.5?.46:.73));
                        float2 d=min(f,1-f);
                        rgb=lerp(rgb,half3(.78,.69,.54),.39);
                        if(i.cover>.5)rgb=lerp(rgb,half3(.49,.54,.60),.48);
                        rgb*=.92+.08*step(.36,frac(dot(floor(st*(i.cover>.5?.46:.73)),float2(.31,.53))));
                        rgb-=.14*step(min(d.x,d.y),.012);
                        rgb+=.061*step(min(f.x,1-f.y),.031)-mark*.092;
                        float lip=min(border.x, border.y);
                        if(t<6.5)rgb*=.86+.14*smoothstep(0.,19.,lip);
                    }
                    else
                    {
                        float2 brick=st*float2(1.28,2.8);
                        brick.x+=.5*fmod(floor(brick.y),2.);
                        float2 f=frac(brick);
                        float wear=sin(st.x*1.95)+cos(st.y*3.9+st.x*.94)+.41*sin(st.x*8-st.y*6);
                        float worn=step(i.local.y*.37+wear*.53,.63);
                        half3 clay=lerp(half3(.59,.245,.19),half3(.77,.38,.225),frac(dot(floor(brick),float2(.21,.43))));
                        clay-=.18*max(step(f.x,.052),step(f.y,.115));
                        rgb=lerp(rgb*half3(1,.95,.79),clay,worn*.90);
                        rgb-=mark*.1;
                    }
                }
                float sun=step(min(uv.x/grad.x,(1-uv.y)/grad.y),2.2);
                rgb+=.094*sun*smoothstep(.13,.55,luma);
                float inkStrength=smoothstep(3,11,min(1/grad.x,1/grad.y));
                rgb=lerp(rgb,ink,lerp(.28,.94,inkStrength)*(1-smoothstep(.65,1.52,rim)));
                return fixed4(max(rgb,ink*.78),1);
            }
            ENDCG
        }
    }
}
