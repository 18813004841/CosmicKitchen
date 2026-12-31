Shader "Sanctuary/ElementFX"
{
    Properties
    {
        _Element("Element", Float) = 2
        [HideInInspector] _Head("Head", Vector) = (0,1.772,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha One
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Element;
            float _FireOffset;
            float3 _Head;
            struct Output
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 tint : COLOR;
                float id : TEXCOORD1;
            };

            // Each quad has a constant index in uv.z. Zero is the ground,
            // one is the head halo and remaining quads are drifting particles.
            // xy is the fixed major axis, z the radius, w the aspect ratio.
            float4 orbitShape(bool upper)
            {
                return upper ? float4(.89,.456,.75,1.96) : float4(.93,.37,.734,4);
            }

            Output celestialVertex(float3 uv)
            {
                Output o;
                float id=uv.z;
                float t=_Time.y;
                o.uv=uv.xy;
                o.id=id;
                bool abyss=_Element<1.5;
                float s=frac(id*.618034);
                float3 p=float3(uv.x*.62,.012,uv.y*.62);
                o.tint=1;
                float depth=0;
                float2 orbitOffset=0;
                if(id>.5){
                    float3 center=_Head;
                    float size=abyss?.492:.74;
                    if(abyss && id>1.5){
                        center=float3(.46*sin(id*42)+.07*sin(t+id),.14+2.03*s,.25*cos(id*8));
                        size=.035+.032*s;
                        o.tint.a=.6+.4*sin(t*2+id);
                    }else if(!abyss){
                        // Quads 4 and 5 share the floating centres and axes of rings 1 and 3.
                        if(id<5.5 && abs(id-2)>.5){
                            bool upper=id<1.5 || abs(id-4)<.5;
                            float4 shape=orbitShape(upper);
                            float2 major=normalize(shape.xy);
                            float2 minor=float2(-major.y,major.x);
                            center.y+=upper ? .021*sin(2*t) : -.73+.033*sin(2*t+1.8);
                            size=upper ? .74 : .72;
                            float radius=size*shape.z;
                            if(id>3.5){
                                float sn,cs;
                                sincos(upper ? 2*t+.36 : .66-t,sn,cs);
                                orbitOffset=radius*(major*cs+minor*(sn/shape.w));
                                depth=-radius*sn;
                                size=.104-.013*sn;
                            }else{
                                // Tilt the depth plane too, so the far arc passes behind the model.
                                depth=-dot(uv.xy,minor)*shape.w*size;
                            }
                        }else if(id<2.5){
                            size=.57;
                            depth=-.37;
                        }else{
                            center=float3((.33+.26*frac(id*.37))*sign(sin(id*4.2)),.14+1.92*s,.15*cos(id));
                            size=.024+.045*frac(id*.41);
                            float pulse=sin(id*13+t);
                            o.tint.a=.34+.66*pulse*pulse;
                        }
                    }
                    float3 right=UNITY_MATRIX_V[0].xyz;
                    float3 up=UNITY_MATRIX_V[1].xyz;
                    float3 offset=right*uv.x*size+up*uv.y*size;
                    if(abyss && id<1.5)depth=-.37;
                    offset+=right*orbitOffset.x+up*orbitOffset.y+depth*UNITY_MATRIX_V[2].xyz;
                    p=center+mul((float3x3)unity_WorldToObject,offset)*length(unity_ObjectToWorld._m00_m10_m20);
                }
                o.pos=UnityObjectToClipPos(p);
                return o;
            }

            half4 celestialParticle(Output i)
            {
                float2 u=i.uv;
                float r=length(u);
                float k=0;
                float3 c=float3(.24,.93,1);
                if(_Element<1.5){
                    float a=atan2(u.y,u.x);
                    float t=_Time.y;
                    c=float3(.62,.21,1);
                    if(i.id<.5){
                        k=.43*saturate(1-r)+.58*exp(-abs(r-.71)*63)+.4*exp(-abs(r-.8)*120);
                        k+=.6*exp(-abs(r-.61-.06*sin(3*a+t))*40);
                    }else if(i.id<1.5){
                        float d=abs(r-.62-.027*sin(3*a+t)-.016*cos(5*a-t));
                        k=.48*exp(-abs(r-.5)*7)+exp(-d*88)*(.5+.5*sin(2*a+t));
                        k+=exp(-abs(r-.69)*134)*saturate(sin(3*a-1.4*t));
                        c=lerp(float3(.39,.048,1),float3(.82,.59,1),saturate(1-d*39));
                    }else k=saturate(1-(abs(u.x)+abs(u.y)*.54)*2.1)+.4*saturate(1-r);
                }else if(i.id<.5){
                    k=.56*pow(saturate(1-r),2)+.5*exp(-abs(r-.63)*68)+.18*exp(-abs(r-.75)*120);
                }else if(abs(i.id-2)<.5){
                    k=.74*exp(-abs(r-.426)*6);
                    c=lerp(c,float3(.8,.27,1),.5-.5*u.x);
                }else if(i.id<3.5){
                    bool upper=i.id<1.5;
                    float4 shape=orbitShape(upper);
                    float2 axis=normalize(shape.xy);
                    float2 q=float2(dot(axis,u),dot(float2(-axis.y,axis.x),u)*shape.w);
                    float d=abs(length(q)-shape.z);
                    k=upper ? exp(-d*109)+.48*exp(-d*18) : .75*exp(-d*65)+.26*exp(-d*15);
                    k*=lerp(.48,1,smoothstep(.29,.5,r));
                    c=lerp(float3(.95,.29,1),c,.5+(upper ? .5 : -.5)*u.x);
                }else if(i.id<5.5){
                    half3 hue=i.id<4.5 ? half3(.09,.85,1) : half3(.84,.24,1);
                    half core=1-smoothstep(.24,.34,r);
                    half glint=1-smoothstep(.04,.17,length(u-float2(-.09,.09)));
                    half3 orb=lerp(hue,half3(1,1,1),.46+.4*u.y+glint)*core;
                    return half4(orb+hue*(.92*exp(-4*r*r)+.48*exp(-13*r)),1);
                }else k=(saturate(1-abs(u.x*u.y)*33)+.22)*saturate(1-r);
                k*=saturate((1-max(abs(u.x),abs(u.y)))*10);
                return half4(c*k*i.tint.a,1);
            }

            // One flame layer behind the head, one at the feet, and rising embers.
            // Reuse the existing 20 quads, independent of the animated head rotation.
            Output fireVertex(float3 uv)
            {
                Output o;
                float id=uv.z;
                o.id=id;
                o.uv=uv.xy;
                o.tint=1;
                float3 p=float3(uv.x*.59,.012,uv.y*.59);
                if(id>.5){
                    float3 center=_Head;
                    float2 size=float2(.384,.415);
                    float depth=-.28;
                    float t=(_Time.y+_FireOffset)*3.14159265;
                    float seed=frac(id*.618034);
                    if(id<1.5){
                        center.y+=.115;
                    }else if(id<2.5){
                        center=float3(0,.115,0);
                        size=float2(.48,.155);
                        depth=-.14;
                    }else{
                        float phase=frac((_Time.y+_FireOffset)*.5*(1+step(.48,seed))+seed*3.7);
                        float side=sign(sin(id*4.2));
                        float drift=sin(t*2+id*8+phase*6);
                        center=float3(side*(.19+.27*seed)+.064*drift,phase*2.31,.16*cos(id));
                        depth=-.13;
                        size=float2(.009,.026)*(.55+seed);
                        uv.x+=uv.y*.62*cos(t*2+id);
                        o.tint.a=saturate(phase*9)*saturate((1-phase)*5);
                    }
                    float3 offset=UNITY_MATRIX_V[0].xyz*uv.x*size.x+UNITY_MATRIX_V[1].xyz*uv.y*size.y
                        +UNITY_MATRIX_V[2].xyz*depth;
                    p=center+mul((float3x3)unity_WorldToObject,offset)*length(unity_ObjectToWorld._m00_m10_m20);
                }
                o.pos=UnityObjectToClipPos(p);
                return o;
            }

            half4 fireParticle(Output i)
            {
                float2 u=i.uv;
                float t=(_Time.y+_FireOffset)*3.14159265;
                float r=length(u);
                if(i.id<.5){
                    float d=abs(r-.68-.022*sin(19*u.x+t*2)*cos(23*u.y-t));
                    half energy=.92*saturate(1-r)+.68*exp(-d*56)+.21*exp(-abs(r-.8)*110);
                    return half4(1,.24,.018,energy);
                }
                if(i.id>2.5){
                    half spark=saturate(1-abs(u.x)-u.y*u.y);
                    return half4(1,.32+.56*spark,.074,saturate(2*spark)*i.tint.a);
                }
                bool crown=i.id<1.5;
                float h=.5+.5*u.y;
                float x=u.x;
                float y=h*9-t*3;
                x+=h*(.095*sin(y)+.044*sin(1.7*h*9-t*4+u.x*6));
                float streak=x*(crown ? 17 : 24)+.65*sin(y+x*9);
                float noise=.14*sin(streak+t)+.082*sin(streak*1.8-y)+.047*cos(streak*3+t);
                float height=(crown ? .76 : .45)-x*x*(crown ? .89 : .59)+noise;
                float fuel=height-h;
                half outer=smoothstep(-.024,.041,fuel);
                half inner=smoothstep(.08,.29,fuel);
                half core=smoothstep(.24,.46,fuel);
                half fade=smoothstep(.04,.29,h)*saturate((1-abs(u.x))*8)*saturate((1-h)*12);
                half3 fire=half3(1,.092,.004)*outer+half3(.3,.48,.018)*inner+half3(0,.38,.315)*core;
                if(crown){
                    // Round the base around the head, leaving no flat edge under the flames.
                    float bottom=length(float2(u.x,(u.y+.18)*.84));
                    float skirt=1-smoothstep(.56,.92,bottom);
                    fade*=lerp(skirt,1,smoothstep(.43,.73,h))*smoothstep(.05,.4,h);
                }
                half halo=saturate(1-r);
                fire+=half3(1,.104,.004)*(halo*halo*1.7+.32*saturate(fuel*4+1));
                return half4(fire,fade);
            }

            Output vert(float4 v : POSITION, float3 uv : TEXCOORD0)
            {
                if (_Element < 1.5 || (_Element > 2.5 && _Element < 3.5)) return celestialVertex(uv);
                if (_Element > 5.5 && _Element < 6.5) return fireVertex(uv);
                Output o;
                float t = _Time.y;
                float id = uv.z;
                o.uv = uv.xy;
                o.id = id;
                bool water = _Element < 2.5;
                o.tint = water ? half4(.12,.87,1,1) : half4(.57,1,.12,1);
                if (_Element > 6.5) o.tint = half4(.79,.51,.26,1);

                else if (_Element > 4.5) o.tint = half4(1,.84,.35,1);
                float3 p = float3(uv.x*.62,.012,uv.y*.62);
                if (id > .5)
                {
                    float seed = frac(id*.618034);
                    float phase = frac(t*(.22+seed*.15)+seed*7);
                    float size = .009+.015*seed;
                    float3 center = float3(.46*sin(id*42)+.07*sin(t+id),phase*2.22,.25*cos(id*8));
                    o.tint.a = sin(phase*3.14159);
                    if (id < 1.5)
                    {
                        center = _Head;
                        size = 0;
                        o.tint.a = .54+.1*sin(t*2.4);
                    }
                    else if (water)
                    {
                        center.y = .18*4*phase*(1-phase);
                        center.xz *= .65+phase*.54;
                        size *= .72;
                    }
                    else if (_Element > 6.5)
                    {
                        center.y = .04+(.18+.55*seed)*4*phase*(1-phase);
                        center.xz *= .68+phase*.54;
                        size = .018+.027*seed;
                        float a = id+t*(1+seed);
                        o.uv = float2(uv.x*cos(a)-uv.y*sin(a),uv.x*sin(a)+uv.y*cos(a));
                    }
                    else if (_Element > 4.5)
                    {
                        center.y = .16+1.95*seed+.045*sin(t*2+id);
                        size = .048+.03*seed;
                        o.tint.a = pow(saturate(sin(t*3+id*13)),3);
                    }

                    else if (id < 6)
                    {
                        center.y = (1-phase)*2.22;
                        size = .057;
                        float a = t*1.8+id;
                        o.uv = float2(uv.x*cos(a)-uv.y*sin(a),uv.x*sin(a)+uv.y*cos(a));
                    }
                    float3 right = UNITY_MATRIX_V[0].xyz;
                    float3 up = UNITY_MATRIX_V[1].xyz;
                    p = center + size*mul((float3x3)unity_WorldToObject,right*uv.x+up*uv.y)
                        *length(unity_ObjectToWorld._m00_m10_m20);
                }
                o.pos = UnityObjectToClipPos(p);
                return o;
            }

            half4 frag(Output i) : SV_Target
            {
                if (_Element < 1.5 || (_Element > 2.5 && _Element < 3.5)) return celestialParticle(i);
                if (_Element > 5.5 && _Element < 6.5) return fireParticle(i);
                half r = length(i.uv);
                half alpha = saturate(1-r);
                if (i.id < .5)
                {
                    if (_Element < 2.5)
                    {
                        half wave = frac(r*3-_Time.y*.8);
                        alpha *= .22+1.6*saturate(1-abs(wave-.5)*15);
                    }
                    else if (_Element > 6.5) alpha *= .47*saturate(1-abs(r-.58)*5);

                    else if (_Element > 4.5) alpha *= .2+1.7*saturate(1-abs(r-.67)*48);
                    else alpha *= alpha*.68;
                }
                else if (i.id < 1.5) alpha = saturate(2-2*r)*saturate(2-2*r);
                else if (_Element > 6.5) alpha = .72*saturate((.67-max(abs(i.uv.x),abs(i.uv.y)))*14);

                else if (_Element > 4.5) alpha *= saturate(1-abs(i.uv.x*i.uv.y)*36);
                else if (_Element > 3.5 && i.id < 6)
                    alpha = saturate((.43*(1-i.uv.y*i.uv.y)-abs(i.uv.x))*12);
                return half4(i.tint.rgb,i.tint.a*alpha);
            }
            ENDCG
        }
    }
}