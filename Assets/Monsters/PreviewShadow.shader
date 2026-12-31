Shader "Sanctuary/MonsterPreviewShadow"
{
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Raster { float4 pos:SV_POSITION; half2 uv:TEXCOORD0; };
            Raster vert(float4 vertex:POSITION, float2 uv:TEXCOORD0)
            {
                Raster o;
                o.pos=UnityObjectToClipPos(vertex);
                o.uv=uv*2-1;
                return o;
            }
            half4 frag(Raster i):SV_Target
            {
                half r=dot(i.uv,i.uv);
                half core=exp2(-9*r);
                return half4(lerp(half3(.09,.24,.47),half3(.008,.018,.072),saturate(core*1.8)),.78*saturate(1-r)*(.48+.52*core));
            }
            ENDCG
        }
    }
}
