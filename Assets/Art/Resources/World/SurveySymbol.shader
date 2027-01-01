Shader "Sanctuary/SurveySymbol"
{
    Properties { [PerRendererData] _MainTex ("Symbol", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            fixed4 frag(v2f_img i):SV_Target
            {
                fixed3 c=tex2D(_MainTex,i.uv).rgb;
                return fixed4(c,smoothstep(.14,.34,max(c.r,c.g)));
            }
            ENDCG
        }
    }
}
