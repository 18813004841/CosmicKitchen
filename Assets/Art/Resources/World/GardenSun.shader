Shader "Hidden/Sanctuary/GardenSun"
{
    SubShader
    {
        Pass
        {
            Cull Off ZTest Always ZWrite Off
            Blend One One
            BlendOp Max
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "GardenPaint.cginc"
            struct V {float4 pos:SV_POSITION;float h:TEXCOORD0;};
            V vert(float4 vertex:POSITION)
            {
                float3 p=mul(unity_ObjectToWorld,vertex).xyz;
                float2 clipPos=gardenUV(p)*2-1;
                #if UNITY_UV_STARTS_AT_TOP
                clipPos.y=-clipPos.y;
                #endif
                V o;
                o.pos=float4(clipPos,.5,1);
                o.h=p.y;
                return o;
            }
            half4 frag(V i):SV_Target{return i.h;}
            ENDCG
        }
    }
}
