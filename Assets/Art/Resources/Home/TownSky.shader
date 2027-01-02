Shader "Sanctuary/TownSky"
{
    Properties { [PerRendererData] _MainTex ("Town", 2D) = "white" {} }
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
            struct Varyings { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            Varyings vert(appdata_base v)
            {
                Varyings o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy;
                return o;
            }
            float streaks(float2 p)
            {
                // Offset each column so the streaks never start in horizontal bands.
                float column=frac(floor(p.x)*.1031);
                p.y+=frac(column*(column+33.33));
                float2 cell=floor(p);
                float3 h=frac(cell.xyx*float3(.1031,.1030,.0973));
                h+=dot(h,h.yzx+33.33);
                float2 seed=frac((h.xx+h.yz)*h.zy);
                float2 d=frac(p)-float2(.2+.6*seed.x,.5);
                return saturate(1-abs(d.x)*3.6)*saturate(1-abs(d.y)*2)*seed.y;
            }
            fixed4 frag(Varyings i):SV_Target
            {
                // Generate continuous rain in canvas units, independent of atlas crops.
                float2 p=i.uv;
                float2 slant=float2(p.x-.3*p.y,p.y);
                half rain=streaks(slant/float2(8,35))+.55*streaks(slant/float2(5,22)+17);
                half fade=exp2(-max(0,p.y)/270);
                half3 sky=lerp(half3(.026,.063,.125),half3(.035,.135,.265),fade);
                sky+=half3(.16,.25,.34)*rain*fade;
                return half4(sky,smoothstep(-44,0,p.y));
            }
            ENDCG
        }
    }
}
