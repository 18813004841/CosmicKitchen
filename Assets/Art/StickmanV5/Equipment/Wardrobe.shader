Shader "Sanctuary/Wardrobe"
{
    SubShader
    {
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Output { float4 pos:SV_POSITION; half3 normal:TEXCOORD0; half4 color:COLOR; };
            Output vert(float4 pos:POSITION, float3 normal:NORMAL, half4 color:COLOR)
            {
                Output o;
                o.pos=UnityObjectToClipPos(pos);
                o.normal=mul((float3x3)UNITY_MATRIX_IT_MV,normal);
                o.color=color;
                return o;
            }
            half4 frag(Output i):SV_Target
            {
                half3 n=normalize(i.normal);
                n*=n.z<0 ? -1 : 1;
                half3 c=i.color.rgb;
                half key=saturate(dot(n,half3(-.48,.72,.51)));
                half rim=pow(1-saturate(n.z),2);
                half metal=saturate(i.color.a*1.45);
                half spec=pow(saturate(dot(n,half3(-.29,.43,.855))),28);
                half3 shaded=c*(.6+.48*key)+rim*(.11+metal*.22)+spec*(.055+metal*.58);
                if(i.color.a>.94) shaded=c*1.32+.22;
                #ifndef UNITY_COLORSPACE_GAMMA
                shaded=GammaToLinearSpace(shaded);
                #endif
                return half4(shaded,1);
            }
            ENDCG
        }
    }
}
