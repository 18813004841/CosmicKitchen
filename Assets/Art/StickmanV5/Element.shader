Shader "Sanctuary/Element"
{
    Properties
    {
        [Enum(Void,1,Water,2,Aurora,3,Forest,4,Gold,5,Fire,6,Earth,7)] _Element("Element", Float) = 1
        _Eyes("Eyes", Color) = (1,1,1,1)
        [HideInInspector] _Tint("Tint",Color)=(1,1,1,1) [HideInInspector] _ModularHead("Head",Float)=0 [HideInInspector] _Head("Head", Vector) = (0,1.772,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        // Only shade the nearest surface where the skinned limbs overlap.
        Pass { ColorMask 0 ZWrite On }
        Pass
        {
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Element;
            float _FireOffset;
            float3 _Head;
            float4x4 _WorldToHero;
            half4 _Eyes, _Tint; half _ModularHead;
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 local : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half4 mask : TEXCOORD2;
            };

            Varyings vert(float4 vertex : POSITION, float3 normal : NORMAL, half4 mask : COLOR)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(vertex);
                // Skinned vertices may be supplied in the root bone space.
                float4 world = mul(unity_ObjectToWorld, vertex);
                o.local = _WorldToHero[3][3] > .5 ? mul(_WorldToHero,world).xyz
                    : world.xyz - unity_ObjectToWorld._m03_m13_m23;
                o.normal = mul((float3x3)UNITY_MATRIX_IT_MV, normal);
                o.mask = mask;
                return o;
            }

            half4 water(float2 p, float t, half rim)
            {
                float y = p.y - .073 + .014*sin(p.x*21+t*2) + .007*sin(p.x*38-t*3);
                float2 q = p*37;
                q += sin(q.yx*.73 + float2(t,-t*.65));
                half web = saturate(1-abs(sin(q.x)+sin(q.y)+.6*sin(q.x+q.y+t)) * 4);
                float2 cell = p*13 + float2(.18*sin(t+p.y*11),-t*.75);
                float seed = frac(dot(floor(cell),float2(.372,.713)));
                float d = length(frac(cell)-float2(.22+.56*seed,.5));
                half bubble = saturate(1-abs(d-.13*seed)*32)*step(.42,seed);
                half fill = 1-smoothstep(-.006,.006,y);
                half foam = saturate(1-abs(y)*135);
                half3 col = lerp(half3(.36,.78,.96),half3(.015,.47,.66),fill);
                col += half3(.36,.74,.78)*(rim+fill*(web*.65+bubble)+foam);
                return half4(col,saturate(.14+.55*fill+rim+foam));
            }

            half4 forest(float2 p, half rim, half light)
            {
                float2 uv = float2(p.x+.55*p.y,p.y-.55*p.x)*float2(5.6,3.4);
                uv.y += floor(uv.x)*.47;
                uv = frac(uv)*2-1;
                float width = .73*(1-uv.y*uv.y);
                half leaf = saturate((width-abs(uv.x))*18);
                half veins = saturate(1-abs(frac((uv.y-abs(uv.x)*.7)*3)-.5)*8);
                veins = max(veins,saturate(1-abs(uv.x)*24));
                half3 col = half3(.012,.19,.105)+half3(.1,.38,.04)*light;
                col += half3(.38,.55,.045)*leaf*(.32+.68*veins)+half3(.45,.85,.22)*rim;
                return half4(col,saturate(.77+rim));
            }

            // A moving studio reflection with a dark horizon and sharp highlight.
            half4 goldSkin(half3 n, half rim, float t)
            {
                half3 ray = reflect(half3(0,0,-1), n);
                half h = ray.y + .23*ray.x + .09*sin(t*1.4);
                half sky = smoothstep(-.09,.08,h);
                half3 col = lerp(half3(.43,.16,.018),half3(1,.71,.17),sky);
                col += half3(.53,.39,.068)*saturate(-h*1.2);
                col += half3(.5,.43,.68)*smoothstep(.71,.98,h);
                half gleam = saturate(1-abs(ray.x-.32*ray.y-.64*sin(t*.74))*7);
                col += half3(.94,.82,.46)*(gleam*gleam+.6*rim);
                return half4(col,1);
            }

            half4 fireSkin(float3 p, half rim, half light, float t)
            {
                // Advect the hot seams upward. Keep the centre of the face dark.
                float phase = (t+_FireOffset)*3.14159265;
                float y = p.y*15 - phase*2;
                float x = p.x*28 + p.z*14 + 1.16*sin(y) + .49*sin(2*y+phase+p.x*16);
                half flow = sin(x) + .58*sin(2.14*x-y) + .32*sin(x*3+y);
                half face = 1-smoothstep(.115,.24,length(p.xy));
                half heat = saturate(.21 + .39*flow + .64*rim - face*.51);
                half3 color = lerp(half3(.135,.012,.025),half3(.61,.039,.009),light);
                color += half3(.25,.026,.003)*(1-face);
                color = lerp(color,half3(1,.19,.005),smoothstep(.08,.55,heat));
                color = lerp(color,half3(1,.88,.24),smoothstep(.52,1,heat));
                color += half3(1,.52,.034)*rim*1.36;
                return half4(color,1);
            }

            half4 earthSkin(float2 p, half rim, half light)
            {
                // Offset hexagonal rock faces with weathered edges and mineral flecks.
                float2 q = p*float2(6.2,7.3);
                q += .12*sin(q.yx*3.2+q.xy*1.4)+.046*sin(q.yx*8);
                float2 grid = float2(1,1.73205);
                float2 a = (frac(q/grid+.5)-.5)*grid;
                float2 b = (frac(q/grid)-.5)*grid;
                float2 tile = dot(a,a)<dot(b,b) ? a : b;
                half seed = frac(dot(q-tile,float2(.373,.731))+.07);
                half2 h = abs(tile);
                half edge = .5-max(h.x,dot(h,half2(.5,.866025)));
                half grain = frac(dot(floor(p*108),float2(.417,.761)));
                half3 col = lerp(half3(.31,.19,.135),half3(.84,.59,.355),seed);
                col *= .64+.55*light+.11*grain;
                col *= .44+.56*smoothstep(.012,.052,edge);
                col += half3(.4,.3,.2)*saturate(tile.y*2-tile.x)*saturate(1-abs(edge-.07)*15);
                return half4(col+half3(.38,.24,.14)*rim,1);
            }

            // The same head-relative coordinates drive both meshes.
            half4 celestial(Varyings i)
            {
                half3 n=normalize(i.normal);
                float t=_Time.y;
                float2 p=i.local.xy-_Head.xy;
                half edge=1-saturate(n.z);
                half key=saturate(dot(n,half3(-.48,.72,.52)));
                half3 col,eyes;
                if(_Element<2){
                    float2 q=p*14;
                    float warp=sin(q.x+.7*sin(q.y+t)+t*.46)+.58*cos(q.y*1.6+q.x*.7-t*.42);
                    half gas=pow(saturate(1-abs(warp+.28*sin(q.y*3))*.69),3);
                    float2 stars=p*43;
                    half seed=frac(dot(floor(stars),float2(.7181,.4531)));
                    half star=saturate(1-length(frac(stars)-.5)*7)*step(.85,seed);
                    col=half3(.034,.014,.09)+half3(.09,.048,.25)*key;
                    col+=half3(.29,.066,.62)*gas*(.24+.76*key)+half3(.81,.76,1)*star;
                    col+=half3(.52,.16,1)*edge*edge+half3(.44,.75,1)*pow(edge,6);
                    eyes=half3(.8,.94,1);

                }else{
                    float l=dot(n,normalize(float3(-.54,.72,.45)));
                    float k=saturate(.5+.5*l);
                    float glow=pow(saturate(l),22);
                    float wave=sin(7*p.y-9*p.x+2*n.x+1.6*t+sin(5*p.x));
                    float d=sin(11*p.y-7*p.x+n.y*2+t);
                    col=lerp(float3(.15,.27,.9),float3(.41,1,1),.5+.5*wave);
                    col=lerp(col,float3(.96,.57,1),.76*smoothstep(.08,.95,d));
                    col*=.67+.37*k;
                    col+=.15*smoothstep(.2,.98,n.z)+.44*edge+glow*.6+.22*exp(-abs(d-.15)*17);
                    eyes=float3(.036,.055,.32);
                }
                col*=_Tint.rgb;
                if(_ModularHead>.5){
                    half3 ink=i.mask.rgb*(.75+.36*key);
                    if(_Element<2) ink=max(ink,half3(.46,.21,.79));
                    col=lerp(col,ink,step(.2,i.mask.a));
                    return half4(lerp(col,eyes,step(.95,i.mask.a)),1);
                }
                return half4(lerp(col,eyes,i.mask.r),1);
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normal);
                half rim = 1-saturate(n.z);
                rim *= rim;
                half light = saturate(dot(n,half3(-.46,.82,.34)));
                float t = _Time.y;
                float3 p = i.local - _Head;
                float2 uv = float2(p.x-.38*p.z,p.y);
                half4 c;
                if (_Element < 1.5 || (_Element > 2.5 && _Element < 3.5)) return celestial(i);
                if (_Element < 2.5) c = water(uv,t,rim);
                else if (_Element < 4.5) c = forest(uv,rim,light);
                else if (_Element < 5.5) c = goldSkin(n,rim,t);
                else if (_Element < 6.5) c = fireSkin(p,rim,light,t);
                else c = earthSkin(uv,rim,light);
                if (_Element < 4.5) c.rgb += half3(.66,.78,.91)*pow(light,22) + .32*rim*rim;
                c.rgb *= _Tint.rgb;
                if (_ModularHead > .5) {
                    half3 pigment = i.mask.rgb;
                    #ifndef UNITY_COLORSPACE_GAMMA
                    pigment = GammaToLinearSpace(pigment);
                    #endif
                    half3 baseCol = pigment*(.55+.55*light)*_Tint.rgb;
                    half detail = step(.4,i.mask.a);
                    half blend = _Element < 4.5 ? .39+.52*detail : .91*step(.2,i.mask.a);
                    c.rgb = lerp(c.rgb,baseCol,blend);
                    c.a = max(c.a,.6+.4*detail);
                    return lerp(c,half4(pigment*1.55,1),step(.95,i.mask.a));
                }
                return lerp(c,_Eyes,i.mask.r);
            }
            ENDCG
        }
    }
}


