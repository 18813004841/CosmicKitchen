Shader "Sanctuary/Scenery"
{
    SubShader
    {
        Tags { "Queue"="Geometry-1" }
        Pass
        {
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float4 _Party[5];
            struct Data
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float4 ring : TEXCOORD0;
            };
            Data vert(float4 vertex : POSITION, fixed4 color : COLOR, float4 area : TEXCOORD0)
            {
                Data o;
                o.pos = UnityObjectToClipPos(vertex);
                float nearest=1e6;
                [unroll] for(int i=0;i<5;i++)
                {
                    float2 delta=area.xy-_Party[i].xy;
                    nearest=min(nearest,dot(delta,delta));
                }
                float fade=1-smoothstep(.25,3.2,sqrt(nearest)-area.z);
                o.color = color;
                o.color.a *= 1-.38*fade;
                o.ring=float4(vertex.xz-area.xy,area.z,area.w*fade);
                return o;
            }
            fixed4 frag(Data i) : SV_Target
            {
                if(i.ring.w>0)
                {
                    float d=length(i.ring.xy)-i.ring.z;
                    float rim=1-smoothstep(.025,.062,abs(d));
                    float fill=.17*(1-smoothstep(-.04,0,d));
                    return fixed4(1,.68+.16*rim,.23,max(fill,.94*rim)*i.ring.w);
                }
                return i.color;
            }
            ENDCG
        }
    }
}
