Shader "Sanctuary/ShelterSelection"
{
    Properties { [PerRendererData] _MainTex ("Navigation", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off Lighting Off ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct Varyings { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; fixed4 tint:COLOR; };
            Varyings vert(appdata_full v)
            {
                Varyings o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy;
                o.tint=v.color;
                return o;
            }
            fixed4 frag(Varyings i):SV_Target
            {
                fixed4 col=tex2D(_MainTex,i.uv);
                // Only transfer the cyan rim and its glow. Keep both illustrations in place.
                float2 pixel=i.uv*float2(941,182);
                bool house=pixel.x<378;
                float dx=(pixel.x-(house?289:470))*(house?1.0:178.0/184.0);
                float2 q=abs(float2(dx,pixel.y-103));
                float inset=min(min(88-q.x,78-q.y),(144-q.x-q.y)*.707);
                // Leave interior icon and label pixels untouched in either state.
                half rim=1-smoothstep(6,15,inset);
                half cyan=max(0,min(col.g,col.b)-col.r);
                if(house)
                {
                    half gray=dot(col.rgb,half3(.65,.22,.13));
                    col.rgb=lerp(col.rgb,gray*half3(.96,.99,1.05),rim*smoothstep(.025,.14,cyan));
                }
                else
                {
                    half glow=exp2(-abs(inset)*.22);
                    half edge=1-smoothstep(1.4,2.9,abs(inset));
                    col.rgb+=half3(0,.58,.64)*glow*rim;
                    col.rgb=lerp(col.rgb,half3(.38,1,1),edge);
                }
                return col*i.tint;
            }
            ENDCG
        }
    }
}
