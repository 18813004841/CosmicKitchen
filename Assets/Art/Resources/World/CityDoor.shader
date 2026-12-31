Shader "Sanctuary/CityDoor"
{
    Properties { _Fade ("Visibility",Range(0,1))=1 }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float _Fade;
            struct Data { float4 pos:SV_POSITION; float2 p:TEXCOORD0; };
            Data vert(float4 v:POSITION)
            {
                Data o;
                float4 eye=float4(UnityObjectToViewPos(float3(0,0,0)),1);
                eye.xy+=v.xy*1.22+float2(0,.68+.075*sin(_Time.y*4));
                o.pos=mul(UNITY_MATRIX_P,eye);
                o.p=v.xy*2;
                return o;
            }
            float stroke(float2 p)
            {
                float2 arm=float2(.61,.36);
                p.x=abs(p.x);
                return length(p-arm*saturate(dot(p,arm)/dot(arm,arm)));
            }
            fixed4 frag(Data i):SV_Target
            {
                float lower=stroke(i.p+float2(0,.52));
                float upper=stroke(i.p-float2(0,.08));
                float d=min(lower,upper);
                float aa=max(.012,fwidth(d)*.6);
                float edge=1-smoothstep(.235-aa,.235+aa,d);
                float core=1-smoothstep(.135-aa,.135+aa,d);
                float3 gold=lower<upper?float3(1,.93,.54):float3(1,.68,.13);
                return fixed4(lerp(float3(.13,.075,.025),gold,core),edge*_Fade);
            }
            ENDCG
        }
    }
}
