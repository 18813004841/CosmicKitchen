Shader "Sanctuary/S1Cabin"
{
    Properties
    {
        _Floor ("Floor",2D)="white"{}
        _Wall ("Siding",2D)="white"{}
        _Atlas ("City materials",2D)="white"{}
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
            sampler2D _Floor,_Wall,_Atlas;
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
                if(i.cover>.5)
                {
                    float fade=_Open;
                    if(_Viewer.w>.5 && i.relative.z>.5 && i.local.y>2.5)
                        fade=max(fade,1-smoothstep(1.05,2.65,length(i.relative.xy)));
                    clip(frac(52.982*frac(dot(floor(i.pos.xy),float2(.06711056,.00583715))))-fade);
                }
                fixed3 rgb=i.color.rgb;
                float t=i.uv.z;
                if(t>6.5)
                {
                    // Continuous concrete across large halls, sampled at two orientations.
                    float2 p=i.local.xz*.065;
                    float2 q=float2(.81*p.x-.52*p.y,.52*p.x+.81*p.y)+.3;
                    float2 a=abs(frac(p)*2-1), b=abs(frac(q)*2-1);
                    rgb*=lerp(tex2D(_Atlas,a*.46+.02).rgb,tex2D(_Atlas,b*.46+.02).rgb,.44)*1.19;
                }
                else if(t>2.5)
                {
                    float2 offset=float2(fmod(round(t)-3,2),1-step(4.5,t));
                    rgb*=tex2D(_Atlas,i.uv.xy*.48+.01+.5*offset).rgb*1.25;
                }
                else if(t>1.5)rgb*=tex2D(_Wall,i.uv.xy).rgb;
                else if(t>.5)rgb*=tex2D(_Floor,i.uv.xy).rgb;
                if(t>.5 && t<6.5 && i.cover<.5)
                {
                    float2 edge=min(i.uv.xy,1-i.uv.xy);
                    rgb*=.64+.36*smoothstep(0,.085,min(edge.x,edge.y));
                }
                // World-scale patina ties the broken strips and exposed wall caps together.
                float2 tile=(i.local.xz+i.local.y*float2(.24,.35))*.174;
                float2 dirtUV=abs(frac(tile*.5)*2-1)*.46+.02;
                float grit=tex2D(_Atlas,dirtUV).g;
                rgb*=lerp(.51,1.1,smoothstep(.2,.72,grit));
                return fixed4(rgb,1);
            }
            ENDCG
        }
    }
}

