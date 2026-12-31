Shader "Sanctuary/Pavement"
{
    SubShader
    {
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Data { float4 pos : SV_POSITION; float2 ground : TEXCOORD0; };
            Data vert(float4 vertex : POSITION)
            {
                Data o;
                o.pos = UnityObjectToClipPos(vertex);
                o.ground = mul(unity_ObjectToWorld, vertex).xz;
                return o;
            }
            float hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }
            fixed4 frag(Data i) : SV_Target
            {
                float2 p = i.ground;
                float2 cell = floor((p+3)/6);
                float2 tile = abs(frac((p+1)/2)-.5)*2;
                float3 c = lerp(float3(.23,.35,.37),float3(.33,.46,.44),hash(cell));
                c += .035*hash(floor((p+1)/2));
                c *= 1-.19*step(.976,max(tile.x,tile.y));
                float2 road = abs(frac(p/24+.5)-.5)*24;
                float d = min(road.x,road.y);
                if (d < 2.6)
                {
                    c = float3(.21,.28,.34);
                    if (max(road.x,road.y)>2.6)
                    {
                        if (abs(d-2.32)<.045) c = float3(.55,.68,.69);
                        if (d < .055 && frac((p.x+p.y)*.5)<.54) c = float3(.91,.69,.33);
                    }
                }
                float2 margin = float2(54,48)-abs(p);
                float edge = min(margin.x,margin.y);
                if (edge < 0) c *= .45;
                else if (edge < .45) c = lerp(float3(.1,.15,.2),float3(1,.67,.22),step(.5,frac(p.x+p.y)));
                float r = length(p);
                if (r < 3) c = lerp(c,float3(.15,.42,.47),.7);
                if (abs(r-2.8)<.055 || abs(r-2.55)<.02) c=float3(.36,.94,.84);
                c += (hash(floor(p*18))-.5)*.045;
                return fixed4(c,1);
            }
            ENDCG
        }
    }
}
