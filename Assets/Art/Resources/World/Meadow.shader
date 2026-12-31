Shader "Sanctuary/Meadow"
{
    Properties
    {
        _MainTex ("Grass", 2D) = "white" {}
        _WorldLevel ("World level", Float) = 1
        _HalfSize ("Playable half extents", Vector) = (54,48,0,0)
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

            sampler2D _MainTex;
            float _WorldLevel;
            float4 _HalfSize;
            struct Data { float4 pos : SV_POSITION; float2 ground : TEXCOORD0; };
            Data vert(float4 vertex : POSITION)
            {
                Data o;
                o.pos = UnityObjectToClipPos(vertex);
                o.ground = mul(unity_ObjectToWorld, vertex).xz;
                return o;
            }

            float hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float fieldNoise(float2 p)
            {
                float2 a = floor(p);
                float2 f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(hash(a),hash(a+float2(1,0)),f.x),
                            lerp(hash(a+float2(0,1)),hash(a+1),f.x),f.y);
            }

            // Finite curved sections, each with its own heading, radius and extent.
            float tracks(float2 p, float2 heading, float bend, float extent, float wear)
            {
                float along = dot(p,heading);
                float across = dot(p,float2(heading.y,-heading.x)) - bend*along*along;
                float d = abs(abs(across) - .83);
                float tread = smoothstep(.25,.48,frac(along*5.5+d*3));
                float fade = 1-smoothstep(.42,1,abs(along)/extent+.22*wear);
                return fade*(1-smoothstep(.08,.17,d+.05*wear))*(.45+.55*tread);
            }

            float3 region(float2 p,float2 q,float variation,float grain,float wear)
            {
                float2 axis=float2(.83*p.x-.56*p.y,.56*p.x+.83*p.y);
                float detail=grain-.55;
                if (_WorldLevel==2)
                {
                    float3 soil=lerp(float3(.54,.34,.15),float3(.87,.66,.32),variation)+detail*.86;
                    // Wind-blown leaves gather in bands, with no repeated tile boundary.
                    float drift=fieldNoise(float2(axis.x*.46,axis.y*.091)+q*.026);
                    float2 leafUV=p*3.25;
                    float2 id=floor(leafUV);
                    float seed=hash(id);
                    float2 f=frac(leafUV)-.5;
                    f+=.15*(float2(hash(id+17),hash(id+6))-.5);
                    f.x+=f.y*(hash(id+21)-.5);
                    float leaf=1-smoothstep(.29,.46,abs(f.x)*1.45+abs(f.y));
                    float3 tint=lerp(float3(.62,.205,.08),float3(1,.76,.21),hash(id+8));
                    return lerp(soil,tint,leaf*step(1.29,drift+.72*seed)*.9);
                }
                if (_WorldLevel==4)
                {
                    float wind=fieldNoise(float2(axis.x*.42,axis.y*.058)+q*.04);
                    float3 snow=lerp(float3(.53,.63,.77),float3(.91,.96,1),wind*.64+variation*.36)+detail*.56;
                    float path=p.x+4.8+1.8*sin(p.y*.23)+p.y*.12;
                    float along=p.y/.78;
                    float stride=floor(along);
                    float2 boot=float2(path-.29*(2*frac(stride*.5)-.5),
                                       (frac(along)-.5)*.78+.19*(hash(stride.xx)-.5));
                    boot.x-=boot.y*(.414*cos(p.y*.23)+.12);
                    float printD=length(boot*float2(1.85,1));
                    float fade=smoothstep(.38,.76,fieldNoise(float2(stride*.24,17)));
                    snow+=fade*(.085*(1-smoothstep(.16,.21,printD))-.23*(1-smoothstep(.105,.16,printD)));
                    return snow+step(.998,wear+.5)*.18;
                }
                float2 rockUV=q+(_WorldLevel==5 ? float2(14,-7) : float2(0,0));
                float fissure=abs(fieldNoise(rockUV*.41+3)+.18*fieldNoise(p*2.2)-.585);
                float strength=smoothstep(.48,.8,fieldNoise(rockUV*.18+9))*smoothstep(3.1,4.6,length(p));
                float crack=(1-smoothstep(.003,.019,fissure))*strength;
                if (_WorldLevel==3)
                {
                    float3 road=lerp(float3(.29,.34,.395),float3(.49,.53,.58),variation)+detail*.62+wear*.024;
                    float2 parking=float2(.91*p.x+.414*p.y,-.414*p.x+.91*p.y);
                    float2 bay=abs(frac(parking/float2(3.65,25)+.5)-.5)*float2(3.65,25);
                    float lines=(1-smoothstep(.042,.087,bay.x))*step(6,bay.y);
                    float edge=1-smoothstep(.055,.105,abs(bay.y-6));
                    float distress=smoothstep(-.48,.1,wear+variation*.38);
                    road=lerp(road,float3(.86,.84,.73),max(lines,edge)*distress*.72);
                    float2 a=parking-float2(4,-2);
                    float arrow=max(step(abs(a.x),.15)*step(abs(a.y),1.04),
                        step(abs(abs(a.x)+a.y-1.45),.23)*step(.57,a.y));
                    road=lerp(road,float3(.94,.71,.3),arrow*distress*.85);
                    return road*(1-.52*crack);
                }
                float3 ash=lerp(float3(.29,.25,.32),float3(.53,.45,.49),variation)+detail*.6;
                float hot=smoothstep(.55,.76,strength+wear*.15);
                ash*=1-.42*crack;
                ash+=float3(.23,.052,.008)*hot*(1-smoothstep(.01,.081,fissure));
                return lerp(ash,float3(1,.44,.14),hot*crack)+float3(.57,.22,.04)*step(.9987,wear+.5);
            }

            fixed4 frag(Data i) : SV_Target
            {
                float2 p = i.ground;
                // Vary the sampling scale and direction smoothly without tile boundaries.
                float2 warp = float2(fieldNoise(p*.076+7),fieldNoise(p*.063-28))-.5;
                float2 qGround = p + 5*warp;
                float2 uv = float2(.96*qGround.x-.28*qGround.y,.28*qGround.x+.96*qGround.y)/14+.47;
                float2 uv2 = float2(.6*p.x+.8*p.y,.6*p.y-.8*p.x)/18.7 - warp*.25;
                float blendNoise = fieldNoise(qGround*.125+12);
                float3 c = lerp(tex2D(_MainTex,uv).rgb,tex2D(_MainTex,uv2).rgb,
                                smoothstep(.32,.68,blendNoise))*float3(.95,1.04,1.15);
                float moisture = fieldNoise(qGround*.032+3.6)*.68 + blendNoise*.32;
                float wear = hash(floor(p*17))-.5;
                if (_WorldLevel>1)
                    c=region(p,qGround,moisture,c.g,wear);
                else
                {
                c *= lerp(float3(1.19,1.02,.86),float3(.75,.96,1.07),smoothstep(.23,.75,moisture));
                float marks = tracks(p-float2(4.8,4),float2(.38,.925),.012,13,wear)
                            + tracks(p-float2(-31,21),float2(.92,-.392),-.022,10,wear)
                            + tracks(p-float2(34,-27),float2(.72,.694),.009,17,wear)
                            + tracks(p-float2(-18,-35),float2(-.26,.966),-.032,6,wear);
                c = lerp(c,float3(.27,.22,.15),.4*marks);

                // Scatter faded stains and groups of small impact marks away from spawn.
                float2 cell = floor((p+4)/9);
                float2 local = p+4-9*cell-2-5*float2(hash(cell+13),hash(cell+27));
                if (dot(local,local)<1.5 && dot(p,p)>12 && hash(cell+81)>.56)
                {
                    float angle = 6.283*hash(cell-7);
                    float2 axis = float2(cos(angle),sin(angle));
                    local = float2(dot(local,axis),dot(local,float2(-axis.y,axis.x)))*(1+.6*hash(cell+39));
                    float2 q = local*float2(1,1.45);
                    float stain = length(q)+wear*.24+.06*sin(q.x*21);
                    float drops = length(q-float2(.48,.32))+wear*.14;
                    float mask = 1-smoothstep(.22,.39,min(stain,drops*3));
                    c = lerp(c,float3(.34,.15,.10),mask*.58*step(.55,hash(cell+5)));
                    float d = min(length(local+float2(.57,.23)),length(local+float2(.75,-.19)));
                    d = min(d,length(local+float2(.91,.08)));
                    c *= .55+.45*smoothstep(.032,.095,d+wear*.03);
                }

                }
                // Slow cloud shadows, independent of camera motion.
                float2 wind = p + _Time.y*float2(.33,.14);
                float cloud = fieldNoise(wind*.053+21)*.72 + fieldNoise(wind*.136-11)*.28;
                c *= lerp(float3(.79,.85,.92),float3(1.09,1.07,1.02),smoothstep(.22,.73,cloud));

                float r = length(p);
                if (r < 2.95)
                {
                    c = lerp(c,float3(.22,.43,.38),_WorldLevel==1?.38:.12);
                    float ring = min(abs(r-2.8),abs(r-2.55)+.025);
                    c = lerp(c,float3(.48,.92,.81),(.72+wear*.35)*(1-smoothstep(.03,.065,ring)));
                }
                float2 margin = _HalfSize.xy-abs(p);
                float edge = min(margin.x,margin.y);
                if (edge < 0) c *= .45;
                else if (edge < .45) c = lerp(float3(.1,.15,.2),float3(1,.67,.22),step(.5,frac(p.x+p.y)));
                return fixed4(c,1);
            }
            ENDCG
        }
    }
}
