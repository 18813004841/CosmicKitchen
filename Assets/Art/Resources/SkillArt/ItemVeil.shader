Shader "Sanctuary/ItemVeil"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Varying { float4 pos:SV_POSITION; half rim:TEXCOORD0; };
            Varying vert(float4 vertex:POSITION,float3 normal:NORMAL)
            {
                Varying o;
                o.pos=UnityObjectToClipPos(vertex);
                o.rim=1-abs(normalize(mul((float3x3)UNITY_MATRIX_IT_MV,normal)).z);
                return o;
            }
            half4 frag(Varying i):SV_Target
            {
                half rim=smoothstep(.27,.82,i.rim);
                return half4(lerp(half3(.39,.15,.57),half3(.91,.72,1),rim),.32+.63*rim);
            }
            ENDCG
        }
    }
}
