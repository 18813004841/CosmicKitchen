Shader "Sanctuary/SurveyMist"
{
    Properties { [PerRendererData] _MainTex ("Visibility", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float2 _WorldSize;
            struct Pixel {float4 vertex:SV_POSITION; float2 uv:TEXCOORD0;};
            Pixel vert(appdata_base v)
            {
                Pixel o;
                o.vertex=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy;
                return o;
            }
            float hash(float2 p)
            {
                float3 v=frac(p.xyx*float3(.1031,.1030,.0973));
                v+=dot(v,v.yzx+33.33);
                return frac((v.x+v.y)*v.z);
            }
            float noise(float2 p)
            {
                float2 f=frac(p), i=floor(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                            lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            fixed4 frag(Pixel i):SV_Target
            {
                float a=tex2D(_MainTex,i.uv).a;
                float2 p=i.uv*_WorldSize*.27;
                float cloud=.5*noise(p)+.3*noise(p*3.1)+.2*noise(p*8.7);
                // Only vary partially visible texels. Solid fog still conceals every room.
                float edge=4*a*(1-a);
                float opacity=saturate(a+edge*(cloud-.46)*1.3);
                float shade=.024+.055*cloud*cloud+.19*edge*cloud;
                return fixed4(shade,shade+.019,shade+.029,opacity);
            }
            ENDCG
        }
    }
}
