Shader "Sanctuary/SkillLight"
{
    Properties
    {
        _MainTex("Hero projectiles",2D)="white"{}
        _EnemyTex("Enemy skills",2D)="white"{}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _EnemyTex;
            struct Varying { float4 pos:SV_POSITION; float3 uv:TEXCOORD0; half4 color:COLOR; };
            Varying vert(float4 pos:POSITION,float3 uv:TEXCOORD0,half4 color:COLOR)
            {
                Varying o;
                o.pos=UnityObjectToClipPos(pos);
                o.uv=uv;
                o.color=color;
                return o;
            }
            float fuelHash(float2 cell)
            {
                float3 p=frac(cell.xyx*float3(.1031,.1030,.0973));
                p+=dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }
            float fuelNoise(float2 p)
            {
                float2 cell=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(fuelHash(cell),fuelHash(cell+float2(1,0)),f.x),
                            lerp(fuelHash(cell+float2(0,1)),fuelHash(cell+1),f.x),f.y);
            }
            // R offsets repeated patches, G advances with the combat clock, B is the ignition front.
            half4 burningFuel(float2 q,float4 data)
            {
                float t=data.g*5;
                float2 p=q*3.6+data.r*23;
                float broad=fuelNoise(p);
                float fine=fuelNoise(p*3.3+float2(0,-t*.22));
                float grain=fuelNoise(p*8.1+float2(t*.42,-t*.78));
                float r=length(q);
                float edge=r+.24*(broad-.5)+.13*(fine-.5)+.048*(grain-.5);
                float dim=saturate((1-data.g)*6);
                float front=data.b*.9;
                float mask=(1-smoothstep(front-.06,front+.04,edge))*(1-smoothstep(.93,1.,r));
                float trail=.55*broad+.32*fine+.13*grain;
                float pool=smoothstep(.32,.55,trail);
                float seam=1-smoothstep(.005,.045,abs(trail-.51));
                float lip=1-smoothstep(.005,.085,abs(edge-front+.04));
                float glow=smoothstep(.54,.77,trail);
                half3 c=lerp(half3(.095,.032,.026),half3(.46,.079,.012),pool*dim);
                c+=half3(1,.36,.024)*dim*(seam*.65+lip*.9+glow*.9);
                float a=data.a*mask*(.39+.38*pool);
                float rim=saturate(1-abs(r-.985)*92)*smoothstep(.26,.69,fine)*data.a;
                return half4(c*a+half3(1,.48,.09)*rim*.7,a);
            }
            half4 flameFront(float2 uv,float4 data)
            {
                float y=uv.y,x=uv.x*2-1;
                float2 p=float2(x*3+data.r*47,y*2-data.g*17);
                float flow=fuelNoise(p*.71);
                p.x+=1.6*(flow-.5)*y;
                float tongues=fuelNoise(p);
                float detail=fuelNoise(p*2.65+float2(0,-data.g*9));
                float flicker=fuelNoise(p*5.8);
                float side=smoothstep(.32,1.,abs(x));
                float heat=.84*tongues+.46*detail+.19*flicker-.99*y-.56*side-.24;
                float rootMask=smoothstep(.0,.16+.17*detail,y-.08*side-.065*flicker)*(1-smoothstep(.78,1.,abs(x)));
                float a=rootMask*data.a*(1-smoothstep(.85,1.,y));
                float fire=smoothstep(-.06,.035,heat);
                float haze=smoothstep(-.38,.04,heat);
                half3 col=lerp(half3(1,.135,.008),half3(1,.56,.019),smoothstep(.0,.22,heat));
                col=lerp(col,half3(1,1,.53),smoothstep(.25,.48,heat));
                return half4((col*fire+half3(.32,.045,.003)*haze)*a,fire*a*.84);
            }
            half4 iceField(float2 q,float4 data)
            {
                float r=length(q);
                float2 p=q*4.8+data.g*23;
                float frost=fuelNoise(p*4.2);
                p+=.09*(frost-.5);
                float2 id=floor(p),local=frac(p);
                float nearD=10, nextD=10, facet=0;
                // The two closest ice cells share a bright fracture.
                [unroll] for(int j=-1;j<=1;j++)
                [unroll] for(int k=-1;k<=1;k++)
                {
                    float2 cell=float2(j,k);
                    float seed=fuelHash(id+cell);
                    float2 d=cell+.14+.72*float2(seed,frac(seed*17))-local;
                    float dist=dot(d,d);
                    facet=dist<nearD?seed:facet;
                    nextD=min(nextD,max(dist,nearD));
                    nearD=min(nearD,dist);
                }
                float edge=r+.09*(frost-.5);
                float front=data.r-edge;
                float a=smoothstep(-.015,.036,front)*data.a*(1-smoothstep(.96,1.,r));
                float crack=1-smoothstep(.006,.058,nextD-nearD);
                float rim=1-smoothstep(.012,.14,abs(front-.048));
                half3 col=lerp(half3(.075,.19,.54),half3(.32,.78,1),facet*.58+frost*.42);
                col+=half3(.64,.93,1)*(crack*(.4+.6*frost)+rim*.94+.24*nearD);
                float opacity=a*(.62+.25*rim+.13*crack);
                return half4(col*opacity,opacity);
            }
            half4 iceShard(float2 uv,half4 tint)
            {
                float x=uv.x*2-1,y=uv.y;
                float side=x<0?.63:.78;
                float width=min(.56+.44*y/side,(1-y)/(1-side));
                float edge=width-abs(x);
                float a=smoothstep(-.085,.06,edge)*tint.a*smoothstep(0,.13,y);
                float ridge=x+.24*(1-y);
                half3 c=lerp(half3(.36,.83,1),half3(.055,.29,.87),smoothstep(-.04,.04,ridge));
                c=lerp(c,half3(.8,1,1),smoothstep(.68,.72,y+.16*x));
                c+=half3(.52,.84,1)*(1-smoothstep(.02,.17,min(abs(ridge),abs(edge))));
                c+=.28*smoothstep(.46,.51,y-.21*x);
                return half4(c*a,a*.88);
            }
            half4 supply(float2 p,float profile,half4 data)
            {
                float r=length(p);
                float2 q=abs(p);
                half a=data.a;
                if(profile>15.5)
                {
                    float t=data.r;
                    float2 grid=abs(frac(p*9+.5)-.5);
                    float mesh=1-smoothstep(.0,.042,min(grid.x,grid.y));
                    if(profile>16.5)
                    {
                        float d=1.35*t-r+.072*(fuelNoise(p*7)-.5);
                        float edge=1-smoothstep(.01,.055,abs(d));
                        float fill=smoothstep(0,.04,d)*(1-smoothstep(.0,.5,d));
                        half3 map=half3(.16,.88,1)*fill*(.12+.44*mesh)+half3(1,.64,.12)*edge;
                        return half4(map*a*(1-smoothstep(.91,1.,r)),0);
                    }
                    float sweep=frac(atan2(p.y,p.x)/6.283185+t);
                    float ring=1-smoothstep(.0,.029,abs(frac(r*4+.5)-.5));
                    float power=pow(1-sweep,6)*(.44+mesh*.52)+ring*.54+1-smoothstep(.001,.006,sweep);
                    return half4(half3(.09,1,.87)*power*a*(1-smoothstep(.95,1.,r)),0);
                }
                if(profile>14.5)
                {
                    float2 h=p-float2(.32,.44);
                    float loop=abs(length(h)-.44)-.095;
                    float shackle=max(loop,min(-h.y,h.x));
                    float body=max(q.x-.64,abs(p.y+.36)-.48);
                    float hole=min(length(p+float2(0,.27))-.17,max(q.x-.076,abs(p.y+.48)-.19));
                    float d=min(shackle,max(body,-hole));
                    a*=1-smoothstep(-.04,.035,d);
                    return half4(half3(1,.53,.025)*a+.55*a*smoothstep(-.09,0.,d),a);
                }
                if(profile>13.5)
                {
                    float d=max(max(q.x-.84,p.y-.84+.38*q.x),-p.y-.9+.74*q.x);
                    a*=1-smoothstep(-.08,.04,d);
                    float crossShape=min(max(q.x-.09,q.y-.57),max(q.x-.41,abs(p.y-.15)-.08));
                    half3 ink=lerp(half3(.04,.28,.72),half3(1,.7,.12),max(step(-.16,d),step(crossShape,0.)));
                    return half4(ink*a,a);
                }
                if(profile>12.5)
                {
                    a*=1-smoothstep(.24,.37,min(q.x,q.y));
                    return half4(data.rgb*a,a);
                }
                float2 cell=float2(1,1.732);
                float2 uv=p*(3.2+1.2*r*r);
                float2 h1=frac(uv/cell+.5)*cell-.5*cell;
                float2 h2=frac(uv/cell)*cell-.5*cell;
                float2 h=abs(dot(h1,h1)<dot(h2,h2)?h1:h2);
                float net=smoothstep(.43,.5,max(h.x,dot(h,float2(.5,.866))));
                float rim=smoothstep(.7,.98,r);
                a*=1-smoothstep(.94,1.,r);
                return half4((data.rgb*(.11+rim*.73+net*(.14+.42*r))+.35*rim)*a,(.13+.5*rim)*a);
            }
            // Atlas silhouettes are premultiplied. Light primitives only add radiance.
            half4 frag(Varying i):SV_Target
            {
                if(i.uv.z>10.5)return supply(i.uv.xy*2-1,i.uv.z,i.color);
                if(i.uv.z>9.5)return iceShard(i.uv.xy,i.color);
                if(i.uv.z>8.5)return iceField(i.uv.xy*2-1,i.color);
                if(i.uv.z>7.5)return burningFuel(i.uv.xy*2-1,i.color);
                if(i.uv.z>6.5)return flameFront(i.uv.xy,i.color);
                if(i.uv.z>5.5)
                {
                    half edge=abs(i.uv.y*2-1);
                    half3 cloth=lerp(half3(.65,.37,.14),half3(1,.87,.62),1-edge);
                    cloth+=.34*smoothstep(.63,.83,edge);
                    half alpha=i.color.a*(1-smoothstep(.86,1.,edge));
                    return half4(cloth*alpha,alpha);
                }
                if(i.uv.z>4.5)
                {
                    half4 art=tex2D(_EnemyTex,i.uv.xy)*i.color;
                    float2 cell=abs(frac(i.uv.xy*3)-.5);
                    art.a*=1-smoothstep(.415,.49,max(cell.x,cell.y));
                    return half4(art.rgb*art.a,art.a);
                }
                if(i.uv.z>3.5)
                {
                    half4 art=tex2D(_MainTex,i.uv.xy)*i.color;
                    return half4(art.rgb*art.a,art.a);
                }
                float2 p=i.uv.xy*2-1;
                float r=dot(p,p);
                float light;
                if(i.uv.z<.5) light=pow(saturate(1-r),3);
                else if(i.uv.z<1.5) light=saturate(1-abs(p.y));
                else if(i.uv.z<2.5)
                {
                    float edge=abs(r-.72);
                    light=saturate(1-edge*17)+.32*saturate(1-edge*4);
                }
                else light=saturate((1-abs(p.x)-abs(p.y))*4);
                return half4(i.color.rgb*(light*i.color.a),0);
            }
            ENDCG
        }
    }
}
