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
            // Atlas silhouettes are premultiplied. Light primitives only add radiance.
            half4 frag(Varying i):SV_Target
            {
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
