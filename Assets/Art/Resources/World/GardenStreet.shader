Shader "Sanctuary/GardenStreet"
{
    Properties
    {
        [HideInInspector] _GardenSun ("Sun height",2D)="black" {}
    }
    SubShader
    {
        Pass
        {
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "GardenPaint.cginc"
            float4 _Extent;
            struct Data { float4 pos:SV_POSITION; float3 world:TEXCOORD0; float3 uv:TEXCOORD1; half4 color:COLOR; float leafY:TEXCOORD2; };
            Data vert(float4 p:POSITION,float3 uv:TEXCOORD0,float2 extra:TEXCOORD1,half4 tint:COLOR)
            {
                Data o;
                o.pos=UnityObjectToClipPos(p);
                o.world=p.xyz;
                o.uv=uv;
                o.leafY=extra.x;
                o.color=tint;
                return o;
            }
            fixed4 frag(Data i):SV_Target
            {
                float2 p=i.world.xz;
                float2 margin=_Extent.xy-abs(p);
                float edge=min(margin.x,margin.y);
                clip(edge+24);
                half3 shade=lerp(half3(1,1,1),half3(.54,.52,.57),smoothstep(0,10,-edge));
                float3 n=visibleNormal(i.world);
                float grain=seedAt(floor((p+i.world.y*.83)*58))-.5;
                if(i.uv.z>6.5)
                {
                    if(i.uv.z<7.5)
                    {
                        float3 radial=normalize(float3(i.uv.x,i.leafY,i.uv.y));
                        float2 v=p+i.world.y*float2(.49,.87);
                        float spot=wash(v*4.8)+.32*wash(v*12);
                        n=normalize(lerp(n,radial,.59));
                        float crest=smoothstep(.35,.78,dot(n,normalize(gardenLight))+.36*(spot-.6));
                        half3 leaves=i.color.rgb*lerp(half3(.64,.79,.75),half3(1.09,1.03,.9),crest);
                        leaves+=half3(.125,.085,.007)*smoothstep(.79,.87,spot);
                        return fixed4(litPaint(leaves,i.world,n,grain)*shade,1);
                    }
                    if(i.uv.z>9.5)
                    {
                        float2 metal=p+i.world.y*float2(.53,1.21);
                        float flake=wash(metal*3.1)+.39*wash(metal*11)+.14*wash(metal*24);
                        float rust=flake+.27*(1-smoothstep(.4,1.15,i.world.y));
                        half3 paint=i.color.rgb;
                        paint=lerp(paint,half3(.646,.451,.281),smoothstep(.995,1.051,rust));
                        paint=lerp(paint,lerp(half3(.613,.268,.146),half3(.25,.139,.126),smoothstep(1.09,1.28,rust)),smoothstep(1.045,1.09,rust));
                        paint+=.08*(flake-.72)+.08*smoothstep(.54,.78,n.y)*(1-smoothstep(.8,.99,n.y));
                        return fixed4(litPaint(paint,i.world,n,grain)*shade,1);
                    }
                    if(i.uv.z>8.5)return fixed4(1,.92,.54,1);
                    return fixed4(litPaint(i.color.rgb,i.world,n,grain)*shade,1);
                }
                if(i.uv.z>.5)
                    return fixed4(.19,.106,.13,.44*(1-smoothstep(.47,.94,dot(i.uv.xy,i.uv.xy))));
                float h=i.world.y;
                float fine=wash(p*3.2);
                float brush=wash(p*float2(1.54,2.95)+.3*fine);
                float daub=strokes(p);
                float cloud=wash(p*.19)+.42*wash(p*.65)+.17*brush;
                half3 sun=shade*(.94+.09*wash(p*.078)+.016*grain)*sunlight(i.world,float3(0,1,0));
                if(h<.02)
                {
                    half3 grass=lerp(half3(.36,.399,.18),half3(.708,.675,.264),smoothstep(.28,1.09,cloud+.098*daub));
                    float soil=smoothstep(1.1,1.24,cloud+.09*fine+.134*daub);
                    grass=lerp(grass,half3(.797,.623,.374),soil);
                    grass+=.076*(brush-.5)+.086*(fine-.5)+.025*grain+.064*daub;
                    float2 patch=p*float2(2.1,3.4);
                    float2 v=frac(patch)-.5;
                    float seed=seedAt(floor(patch));
                    v+=.49*(float2(seed,seedAt(floor(patch)+7))-.5);
                    v.x+=v.y*(seed-.61)*3.4;
                    grass+=step(abs(v.x)*2+abs(v.y),.21)*step(.47,seed)*half3(.145,.13,.035);
                    if(h>.01)grass=grass*half3(.55,.47,.57)+half3(.08,.049,.068);
                    return fixed4(grass*sun,1);
                }
                if(h<.04)
                {
                    float2 tile=i.uv.xy*float2(.81,1);
                    float2 f=frac(tile);
                    float2 d=min(f,1-f);
                    float dist=min(d.x,d.y)-.37*length(max(0,.078-d))+.025*daub;
                    half3 paving=half3(.818,.716,.59)+.083*seedAt(floor(tile))+.041*(brush+grain-.5);
                    paving+=.109*(1-smoothstep(.015,.075,min(f.x,1-f.y)));
                    paving-=.158*(1-smoothstep(.014,.075,min(1-f.x,f.y)));
                    paving=lerp(half3(.49,.38,.306),paving,smoothstep(.003,.018,dist));
                    paving-=.15*(1-smoothstep(.012,.063,f.y));
                    paving+=daub*.078;
                    paving=lerp(paving,half3(.47,.5,.19),smoothstep(.88,1.05,fine+.33*daub)*(1-smoothstep(.01,.125,dist)));
                    return fixed4(paving*sun,1);
                }
                half3 road=half3(.355,.33,.342)+cloud*.081+half3(-.024,.013,.046)*wash(p*.24);
                road+=.043*(brush-.5)+.021*grain+.032*(fine-.5)+.042*daub+half3(.044,.019,.004);
                float seam=wash(p*.53)+.15*wash(p*2.4)+.04*fine-.61;
                float fade=saturate((.69-cloud)*8);
                road-=.183*fade*(1-smoothstep(.003,.021,abs(seam)));
                road+=.059*fade*(1-smoothstep(0,.013,abs(seam-.02)));
                float puddle=wash(p*float2(.51,1.17))+.11*fine+.051*brush+.095*daub;
                road-=.056*smoothstep(.993,1.014,puddle);
                road=lerp(road,half3(.51,.58,.632)+grain*.042+.11*brush,smoothstep(1.01,1.03,puddle));
                if(h>.07)
                {
                    half3 paint=i.color.b<.8?half3(1,.762,.37):half3(.917,.844,.729);
                    road=lerp(road,paint,.93*smoothstep(.22,.45,fine+.19*grain));
                }
                return fixed4(road*sun,1);
            }
            ENDCG
        }
    }
}
