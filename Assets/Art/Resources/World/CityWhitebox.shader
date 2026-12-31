Shader "Sanctuary/CityWhitebox"
{
    Properties
    {
        _Surface ("Asphalt, grass, soil, paving",2D)="white"{}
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
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _Surface,_Wrecks,_Debris;
            float4 _Extent;
            struct Data {float4 pos:SV_POSITION; float3 ground:TEXCOORD0; float3 uv:TEXCOORD1; fixed4 color:COLOR;};
            Data vert(float4 p:POSITION, float3 uv:TEXCOORD0,float2 delta:TEXCOORD1, fixed4 tint:COLOR)
            {
                Data o;
                if(uv.z>1.5)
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
            half3 sampleTile(float2 p,float2 quadrant)
            {
                float2 pos=abs(frac(.5*p)*2-1);
                return tex2D(_Surface,pos*.474+.013+.5*quadrant).rgb;
            }
            half3 weathered(float2 p,float2 quadrant)
            {
                float2 other=float2(.74*p.x-.63*p.y,.63*p.x+.74*p.y)+.43;
                float2 edge=abs(frac(p)-.5);
                float2 second=abs(frac(other)-.5);
                float blend=smoothstep(-.13,.13,max(edge.x,edge.y)-max(second.x,second.y));
                return lerp(sampleTile(p,quadrant),sampleTile(other,quadrant),blend);
            }
            fixed4 frag(Data i):SV_Target
            {
                float2 p=i.ground.xz;
                float2 margin=_Extent.xy-abs(p);
                clip(min(margin.x,margin.y));
                if(i.uv.z>1.5)
                {
                    fixed4 c=i.uv.z>2.5?tex2D(_Debris,i.uv.xy):tex2D(_Wrecks,i.uv.xy);
                    clip(c.a-.33);
                    return fixed4(c.rgb*float3(.94,.94,.92),1);
                }
                if(i.uv.z>.5)
                    return fixed4(.065,.046,.033,.68*saturate(1-dot(i.uv.xy,i.uv.xy)));
                float h=i.ground.y;
                float patchiness=noise(p*.087)+.43*noise(p*.32)+.18*noise(p*1.82);
                float2 q=p+float2(noise(p*.15),noise(p*.173+11))*.88;
                half3 dust=weathered(q*.114,float2(0,0));
                if(h<.04)
                {
                    half3 grass=weathered(q*.091,float2(1,1));
                    half3 soil=lerp(dust,grass,smoothstep(.52,1.04,patchiness))*(.68+.33*patchiness);
                    if(h<.02)return fixed4(soil*(h>.01?.57:1),1);
                    half3 paving=sampleTile(p*.139,float2(1,0));
                    return fixed4(lerp(paving*.91,soil,smoothstep(.62,1.17,patchiness)),1);
                }
                half3 asphalt=weathered(q*.093,float2(0,1));
                half3 road=lerp(asphalt*(.79+.26*patchiness),dust,.49*smoothstep(.95,1.32,patchiness));
                if(h>.07)
                {
                    float wear=noise(p*4.3)*.45+noise(p*.9)*.35+asphalt.g;
                    road=lerp(road,i.color.rgb*float3(.89,.81,.69),.74*smoothstep(.42,.88,wear));
                }
                return fixed4(road,1);
            }
            ENDCG
        }
    }
}

