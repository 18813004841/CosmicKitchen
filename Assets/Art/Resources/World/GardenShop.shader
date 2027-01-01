Shader "Sanctuary/GardenShop"
{
    Properties
    {
        _Open ("Cutaway",Range(0,1))=0
        [HideInInspector] _GardenSun ("Sun height",2D)="black" {}
    }
    SubShader
    {
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "GardenPaint.cginc"
            #include "RoomVisibility.cginc"
            float _Open;
            float4 _Viewer;
            struct Data {float4 pos:SV_POSITION; float3 uv:TEXCOORD0; float cover:TEXCOORD1; float3 local:TEXCOORD2; float3 relative:TEXCOORD3; float3 world:TEXCOORD4; half4 color:COLOR;};
            Data vert(float4 p:POSITION,float3 uv:TEXCOORD0,half4 tint:COLOR)
            {
                Data o;
                o.local=p.xyz;
                o.cover=step(9.5,uv.z);
                uv.z-=o.cover*10;
                p.y-=max(0,p.y-.16)*.78*_Open*(1-o.cover);
                o.pos=UnityObjectToClipPos(p);
                o.relative=UnityObjectToViewPos(p.xyz)-mul(UNITY_MATRIX_V,_Viewer).xyz;
                o.world=mul(unity_ObjectToWorld,p).xyz;
                o.uv=uv;
                o.color=tint;
                return o;
            }
            fixed4 frag(Data i):SV_Target
            {
                float3 normal=visibleNormal(i.world);
                float3 n=abs(normalize(cross(ddx(i.local),ddy(i.local))));
                float2 uv=i.uv.xy;
                float2 grad=max(fwidth(uv),.0001);
                float obstruction=roomOcclusion(i.world,_Open);
                if(i.cover>.5 || obstruction>0)
                {
                    float fade=max(_Open,obstruction);
                    if(_Viewer.w>.5 && i.relative.z>.5 && i.local.y>2.5)
                        fade=max(fade,1-smoothstep(.71,1.42,length(i.relative.xy)));
                    clip(frac(52.982*frac(dot(floor(i.pos.xy),float2(.06711056,.00583715))))-fade);
                }
                float t=i.uv.z;
                float2 st=n.y>.74?i.local.xz:float2(n.x>n.z?i.local.z:i.local.x,i.local.y);
                float grain=seedAt(floor(st*66))-.5;
                half3 albedo=i.color.rgb;
                if(t>7.5 && t<8.5)return fixed4(litPaint(albedo,i.world,normal,grain),1);
                float2 border=min(uv,1-uv)/grad;
                float rim=min(border.x,border.y);
                float flecks=wash(st*8);
                float stroke=strokes(st);
                float weather=wash(st*.89)+.22*wash(st*3.6)+.12*flecks+.115*stroke;
                float house=seedAt(floor(float2(unity_ObjectToWorld._m03,unity_ObjectToWorld._m23)));
                float detail=1.;
                if(t>8.5)
                {
                    float2 tile=i.local.xz*float2(2.56,1.66);
                    tile.y+=.11*seedAt(float2(floor(tile.x),7));
                    float light=seedAt(floor(tile));
                    albedo=house<.43?half3(.349,.596,.59):half3(.878,.405,.242);
                    float f=frac(tile.y);
                    float chip=smoothstep(.96,1.015,weather+.1*light)*(1-smoothstep(.03,.31,f));
                    albedo=lerp(albedo,half3(.975,.692,.416),chip);
                    detail=.83+.207*light+.118*weather-.28*(1-smoothstep(.0,.13,f))+.16*smoothstep(.88,1,f);
                    rim=10;
                }
                else if(t>2.5 && t<4.5 && n.y>.58 && i.cover>.5)
                {
                    float2 tile=uv*float2(10,8);
                    tile.y+=.07*seedAt(float2(floor(tile.x),3));
                    float2 f=frac(tile);
                    float2 d=min(f,1-f);
                    float variation=seedAt(floor(tile));
                    half3 teal=lerp(half3(.298,.54,.54),half3(.46,.625,.605),variation);
                    half3 clay=lerp(half3(.76,.313,.19),half3(.934,.47,.27),variation);
                    albedo=house<.43?teal:clay;
                    float radius=length(max(0,.126-d));
                    float ridge=.82+.21*sin(f.x*3.14159)+.088*cos(f.x*6.28-1.53);
                    detail=ridge*(.74+.26*smoothstep(.01,.24,1-f.y));
                    detail+=.16*(1-smoothstep(.03,.10,f.y));
                    detail*=.56+.44*smoothstep(.005,.076,min(d.x,.15-radius));
                    detail-=.27*step(d.y,.031);
                    detail+=.13*step(.941,weather);
                }
                else if(t>.5 && n.y>.7)
                {
                    float2 f=frac(st*.668+.008*stroke);
                    float2 d=min(f,1-f);
                    float joint=min(d.x,d.y);
                    albedo=lerp(half3(.853,.731,.6),albedo,.32);
                    detail=.91+.074*seedAt(floor(st*.668))+.068*weather;
                    detail-=.19*(1-smoothstep(.003,.018,joint));
                    detail+=.052*step(min(f.x,1-f.y),.04);
                    detail*=.78+.22*smoothstep(.2,23,rim);
                    albedo=lerp(albedo,half3(.47,.5,.168),smoothstep(.74,.96,weather)*(1-smoothstep(.02,.105,joint)));
                }
                else if(t>.5)
                {
                    float2 brick=st*float2(1.38,2.79)+.027*stroke;
                    brick.x+=.5*step(1,frac(floor(brick.y)*.5)*2);
                    float2 f=frac(brick);
                    float2 d=min(f,1-f);
                    float joint=min(d.x*1.7,d.y);
                    float blemish=weather+.21*seedAt(floor(brick))-.069*i.local.y;
                    float expose=smoothstep(.79,.827,blemish);
                    half3 tile=lerp(half3(.614,.286,.185),half3(.866,.442,.285),seedAt(floor(brick)));
                    tile*=.65+.35*smoothstep(.005,.085,joint);
                    tile+=.084*step(.89,f.y);
                    half3 plaster=house<.43?half3(.437,.719,.682):half3(.965,.829,.659);
                    plaster=lerp(plaster,half3(.96,.748,.553),smoothstep(.67,.71,blemish));
                    albedo=lerp(plaster,tile,expose);
                    detail=.94+.12*weather-.18*step(.756,blemish)*(1-expose);
                    detail-=.13*smoothstep(.9,1.0,frac(i.local.y*.365));
                    albedo=lerp(albedo,half3(.409,.457,.146),.68*smoothstep(.73,1,weather)*(1-smoothstep(.14,.77,i.local.y)));
                }
                float bevel=1-smoothstep(.21,1.88,rim);
                detail+=bevel*(step(min(uv.x/grad.x,(1-uv.y)/grad.y),1.92)*.42-.21);
                half3 rgb=litPaint(albedo,i.world,normal,grain)*detail;
                rgb+=.046*(flecks-.5);
                return fixed4(rgb,1);
            }
            ENDCG
        }
    }
}
