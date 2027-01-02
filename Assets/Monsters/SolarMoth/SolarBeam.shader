Shader "Sanctuary/SolarBeam"
{
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Output
            {
                float4 pos:SV_POSITION;
                float3 uv:TEXCOORD0;
                half4 color:COLOR;
            };
            Output vert(appdata_full v)
            {
                Output o;
                float3 p=UnityObjectToViewPos(v.vertex);
                // Expand sparks in the camera plane, including in orthographic battles.
                float scale=length(mul((float3x3)unity_ObjectToWorld,float3(1,0,0)));
                p.xy+=v.texcoord1.xy*scale;
                o.pos=mul(UNITY_MATRIX_P,float4(p,1));
                o.uv=v.texcoord.xyz;
                o.color=v.color;
                return o;
            }
            half4 frag(Output i):SV_Target
            {
                float r=i.uv.z>0.5 ? length(i.uv.xy) : abs(i.uv.y);
                half core=1-smoothstep(.025,.21,r);
                half haze=saturate(1-r);
                return half4(lerp(i.color.rgb,half3(1,.97,.76),core),
                             i.color.a*(core+.76*haze*haze*haze));
            }
            ENDCG
        }
    }
}
