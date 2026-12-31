Shader "Sanctuary/MonsterPaint"
{
    Properties
    {
        _MainTex("Paint", 2D)="white"{}
        [HideInInspector] _Tint("Tint",Color)=(1,1,1,1)
        _Gloss("Gloss",Range(0,1))=.2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            half4 _Tint;
            half _Gloss;
            struct Output
            {
                float4 pos:SV_POSITION;
                float2 uv:TEXCOORD0;
                half3 normal:TEXCOORD1;
                half glow:TEXCOORD2;
            };
            Output vert(float4 v:POSITION, float3 normal:NORMAL,float2 uv:TEXCOORD0,half4 mask:COLOR)
            {
                Output o;
                o.pos=UnityObjectToClipPos(v);
                o.normal=mul((float3x3)UNITY_MATRIX_IT_MV,normal);
                o.uv=uv;
                o.glow=step(.95,mask.a);
                return o;
            }
            half4 frag(Output i):SV_Target
            {
                half3 n=normalize(i.normal);
                half3 paint=tex2D(_MainTex,i.uv).rgb;

                half key=saturate(dot(n,half3(-.55,.67,.49))*.76+.24);
                half rim=1-saturate(n.z);
                half warm=saturate(dot(n,half3(-.76,.62,-.16)));
                half cool=saturate(dot(n,half3(.81,.38,-.37)));
                half shine=saturate(dot(n,normalize(half3(-.44,.56,.73))));
                half gel=step(.3,_Gloss);
                half3 c=paint*_Tint.rgb*lerp(half3(.52,.48,.72),half3(1.09,1.04,1.10),key);
                // Soft sky fill and a narrow amber kicker opposite the blue edge.
                c+=paint*half3(.09,.14,.23)*saturate(-n.y);
                c+=rim*(half3(.05,.09,.19)+warm*warm*half3(.96,.40,.16)+cool*cool*half3(.26,.58,.92));
                c+=_Gloss*(.35*pow(shine,9)+pow(shine,60));
                c+=gel*rim*half3(.02,.37,.43)*saturate(paint.g*2);
                half3 iris=paint*(.82+.42*paint.g)+.18*pow(shine,25)+.18*rim;
                return half4(lerp(c,iris,i.glow),1);
            }
            ENDCG
        }
    }
}

