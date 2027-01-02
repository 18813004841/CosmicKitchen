Shader "Sanctuary/FormationGuide"
{
    Properties
    {
        _Moving ("Moving", Float) = 0
        _ArrowDistance ("Arrow distance", Float) = 1.55
    }
    SubShader
    {
        Tags { "Queue"="Transparent-40" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Moving, _ArrowDistance;
            struct Output { float4 pos:SV_POSITION; float2 p:TEXCOORD0; };
            Output vert(appdata_base v)
            {
                Output o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.p=(v.texcoord.xy-.5)*5.6;
                return o;
            }
            half4 frag(Output i):SV_Target
            {
                float2 p=i.p;
                float r=length(p);
                float gap=min(abs(p.x),abs(p.y));
                float arc=max(abs(r-1)-.014,.095-gap);
                float center=abs(p.x)+abs(p.y)-.085;
                float arrow=max(abs(p.y+abs(p.x)*.72-_ArrowDistance)-.065,abs(p.x)-.245);
                float d=min(min(arc,center),arrow);
                float edge=1-smoothstep(.012,.064,d);
                float ink=1-smoothstep(-.012,.023,d);
                half3 mint=lerp(half3(.56,.96,.81),half3(.56,1,.91),_Moving);
                half3 col=lerp(half3(.025,.14,.14),mint,ink);
                float alpha=edge*lerp(.69,.96,_Moving);
                float fill=(1-smoothstep(.88,1,r))*(.055+.045*_Moving);
                return half4(lerp(mint,col,edge),max(alpha,fill));
            }
            ENDCG
        }
    }
}
