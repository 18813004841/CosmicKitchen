Shader "Sanctuary/CityWhitebox"
{
    Properties
    {
        _Lamp ("Street lamp",2D)="black"{}
        _Wrecks ("Wrecks",2D)="white"{}
        _Debris ("Vegetation and debris",2D)="white"{}
    }
    SubShader
    {
        Pass
        {
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma multi_compile_local __ RAINY_STREETS
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _Wrecks,_Debris,_Lamp;
            float4 _Extent;
            float _Apron;
            struct Data {float4 pos:SV_POSITION; float3 ground:TEXCOORD0; float3 uv:TEXCOORD1; fixed4 color:COLOR;};
            Data vert(float4 p:POSITION, float3 uv:TEXCOORD0,float2 delta:TEXCOORD1, fixed4 tint:COLOR)
            {
                Data o;
                if(uv.z>1.5 && uv.z<4.5)
                {
                    float3 up=UNITY_MATRIX_IT_MV[1].xyz;
                    float rise=delta.y*up.y;
                    float lift=max(.14,p.y+rise);
                    p.z+=delta.y*(up.z-1)-(lift-p.y-rise)*up.y/max(.4,up.z);
                    p.y=lift;
                }
                o.pos=UnityObjectToClipPos(p);
                o.ground=p.xyz;
                o.uv=uv;
                o.color=tint;
                return o;
            }
            float hash(float2 p){return frac(52.982*frac(dot(p,float2(.06711056,.00583715))));}
            float noise(float2 p)
            {
                float2 b=floor(p),f=frac(p);f=f*f*(3-2*f);
                return lerp(lerp(hash(b),hash(b+float2(1,0)),f.x),
                            lerp(hash(b+float2(0,1)),hash(b+1),f.x),f.y);
            }
            // Broad colour fields with a few broken, short brush marks.
            float2 marks(float2 p)
            {
                p.y+=p.x*.29;
                float2 cell=floor(p);
                float seed=hash(cell);
                float2 st=frac(p)-.5;
                st.x+=(hash(cell.yx+4.1)-.5)*.52;
                st.y+=(hash(cell*1.37+7.2)-.5)*.66;
                st.y+=st.x*(seed-.75);
                float chip=step(abs(st.x)*.38+abs(st.y),.034+.063*seed);
                return chip*float2(step(.64,seed),step(seed,.21));
            }
            fixed4 frag(Data i):SV_Target
            {
                float2 p=i.ground.xz;
                float2 margin=_Extent.xy-abs(p);
                float edge=min(margin.x,margin.y);
                clip(edge+_Apron);
                half3 shade=lerp(half3(1,1,1),half3(.48,.54,.65),smoothstep(-.1,9,-edge));
                #ifdef RAINY_STREETS
                if(i.uv.z>4.5)
                {
                    float2 st=i.uv.xy;
                    float fleck=hash(floor(p*float2(33,65)));
                    float pool=saturate(1-dot(st,st));
                    float streak=saturate(1-abs(st.x+.09*(fleck-.5))*8);
                    float shine=pool*pool*(.27+fleck*.19+streak*streak*fleck);
                    return fixed4(1,.50+.27*shine,.16,saturate(shine));
                }
                if(i.uv.z>3.5)
                {
                    fixed4 lamp=tex2D(_Lamp,i.uv.xy);
                    clip(lamp.a-.04);
                    return lamp;
                }
                shade*=half3(.62,.65,.71);
                #endif
                if(i.uv.z>1.5)
                {
                    fixed4 c=i.uv.z>2.5?tex2D(_Debris,i.uv.xy):tex2D(_Wrecks,i.uv.xy);
                    clip(c.a-.38);
                    if(i.uv.z<2.5)
                    {
                        half mx=max(c.r,max(c.g,c.b));
                        half sat=mx-min(c.r,min(c.g,c.b));
                        half paint=smoothstep(.13,.34,sat)*smoothstep(.24,.49,mx)*(1-smoothstep(.76,.87,min(c.r,c.g)));
                        half3 alt=i.color.r<.1?half3(.35,.56,.77)*mx:i.color.r<.3?half3(.95,.84,.69)*mx:
                            i.color.r<.5?c.rgb:i.color.r<.7?half3(1,.4,.24)*mx:half3(.9,.69,.28)*mx;
                        c.rgb=lerp(c.rgb,alt,paint*.88);
                    }
                    return fixed4(c.rgb*shade,1);
                }
                if(i.uv.z>.5)
                    return fixed4(.102,.086,.18,.55*(1-smoothstep(.58,.92,dot(i.uv.xy,i.uv.xy))));
                float h=i.ground.y;
                float2 q=float2(p.x*.84+p.y*.52,p.y*.84-p.x*.52);
                float fine=noise(q*2.3);
                float patchiness=noise(q*.19)+.38*noise(p*.69)+.12*fine;
                float2 speck=marks(p*1.42);
                if(h<.02)
                {
                    half3 grass=lerp(half3(.36,.45,.29),half3(.51,.59,.33),step(.48,patchiness));
                    grass=lerp(grass,half3(.63,.66,.365),step(.66,patchiness));
                    half3 soil=lerp(half3(.76,.60,.37),half3(.845,.699,.445),step(1.,patchiness));
                    grass=lerp(grass,soil,smoothstep(.805,.83,patchiness+.04*noise(p*3)));
                    grass+=speck.x*.125-speck.y*.14;
                    if(h>.01)grass=grass*half3(.51,.48,.59)+half3(.045,.04,.09);
                    return fixed4(grass*shade,1);
                }
                if(h<.04)
                {
                    float2 tile=p*.7;
                    float2 f=frac(tile);
                    float2 d=min(f,1-f);
                    half3 paving=half3(.655,.61,.535)+floor(hash(floor(tile))*4)*.025;
                    paving+=.112*step(min(f.x,1-f.y),.069);
                    paving=lerp(half3(.27,.27,.31),paving,smoothstep(.006,.032,min(d.x,d.y)));
                    paving-=.09*step(.96,patchiness)+speck.x*.09;
                    return fixed4(paving*shade,1);
                }
                half3 road=half3(.288,.325,.405);
                road+=.037*step(.52,patchiness)+.03*step(.84,patchiness);
                road-=.061*step(1.09,patchiness);
                road+=.077*speck.x-.081*speck.y;
                // Fractured seams fade to a point instead of covering every street.
                float seam=noise(p*.49+11)+.26*noise(q*1.74)+.066*fine-.68;
                float width=.014*saturate((.61-patchiness)*6);
                road+=.064*step(abs(seam-.019),width*.68);
                road=lerp(road,half3(.174,.19,.26),.84*step(abs(seam),width));
                if(h>.07)
                {
                    half3 paint=i.color.b<.8?half3(1.,.728,.26):half3(.866,.849,.747);
                    road=lerp(road,paint,.9*smoothstep(.31,.4,fine+.22*noise(p*8)));
                }
                #ifdef RAINY_STREETS
                float grain=hash(floor(p*61));
                float wet=smoothstep(.47,.82,patchiness+.09*grain);
                float2 rain=p*1.32;
                float seed=hash(floor(rain));
                float age=frac(_Time.y*.86+seed*7);
                float radius=length(frac(rain)-.5+(seed-.5)*.46);
                float ring=saturate(1-abs(radius-age*.31)*64)*(1-age)*step(.69,seed);
                float reflection=wet*(.2+.8*fine)*(grain*.55+.45);
                road*=.67+.3*grain;
                road+=half3(.12,.17,.24)*(reflection+ring*.85);
                #endif
                return fixed4(road*shade,1);
            }
            ENDCG
        }
    }
}
