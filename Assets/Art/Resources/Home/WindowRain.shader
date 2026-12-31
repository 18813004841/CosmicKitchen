Shader "Sanctuary/WindowRain"
{
    Properties
    {
        [PerRendererData] _MainTex ("Window",2D) = "white" {}
        _Speed ("Rain speed",Range(0,2)) = 1
        _Strength ("Droplet strength",Range(0,1.5)) = 1
        _PreviewTime ("Fixed preview time",Float) = -1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off Lighting Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Speed, _Strength, _PreviewTime;
            struct Interpolators { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            Interpolators vert(appdata_base v)
            {
                Interpolators o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord;
                return o;
            }

            float hash(float2 p)
            {
                float3 q=frac(p.xyx*float3(.1031,.1030,.0973));
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }

            // XY refracts the scenery, Z catches the sky, W shades the lower rim.
            float4 bead(float2 d,float radius)
            {
                float2 n=d/radius;
                float r=dot(n,n);
                float inside=1-smoothstep(.56,1.24,r);
                float2 h=n+float2(.30,.41);
                float glint=exp2(-dot(h,h)*12)+.32*smoothstep(.16,.68,n.y);
                return inside*float4(n*radius*1.14,glint,.62*smoothstep(.18,.84,r));
            }

            float4 rivulets(float2 p,float t,float spacing,float seed)
            {
                float column=floor(p.x/spacing);
                float rate=hash(float2(column,seed));
                float cycle=t*(.125+rate*.22)+hash(float2(seed,column)) * 7;
                float id=floor(cycle);
                float a=hash(float2(column+seed,id));
                float b=hash(float2(id+41,column-seed));
                float u=frac(cycle);
                float y=-85+u*410+7*sin(13*u+5*a)+3*sin(37*u+b*6);
                float path=(column+.27+.46*a)*spacing;
                float x=p.x-path-1.6*sin(p.y*.071+b*16)-.8*sin(p.y*.154+a*7);
                float r=2.35+2.05*b;
                float behind=y-p.y;
                float4 drop=bead(float2(x, -behind*.73),r);
                float tail=smoothstep(1.,6.,behind)*(1-smoothstep(7.,40.+38.*a,behind));
                float dx=x/(.58+r*.24);
                float wet=exp2(-dx*dx)*tail;
                drop+=float4(x*1.5,0,.27,.29)*wet;
                return drop;
            }

            float4 frag(Interpolators input) : SV_Target
            {
                float2 size=float2(941,1672);
                float2 p=float2(input.uv.x,1-input.uv.y)*size;
                float t=(_PreviewTime>=0?_PreviewTime:_Time.y)*_Speed;
                float2 cell=floor(p/17);
                float a=hash(cell), b=hash(cell+37.1);
                float2 d=p-17*(cell+.19+.62*float2(a,b));
                float age=frac(t*(.10+.13*b)+hash(cell+5));
                float growth=smoothstep(0.,.26,age)*(1-smoothstep(.78,1.,age));
                d.y-=(age*age-.25)*2.;
                float4 water=bead(d,.88+1.42*a)*growth;
                water+=rivulets(p,t,34.,23.);
                water+=rivulets(p+float2(12,20),t*.76,49.,97.);
                float2 edge=min(p-float2(177,120),float2(815,293)-p);
                if(p.y<100)edge=float2(8,8);
                float mask=saturate(min(edge.x,edge.y)*.24);
                // Keep the foreground lamp, cable and articulated arm dry.
                if(p.x<393 && p.y>119)
                {
                    float2 q=(p-float2(292,250))/float2(87,76);
                    float shade=smoothstep(.99,1.14,dot(q,q));
                    float hardware=1-smoothstep(135.,144.,p.y);
                    float gap=smoothstep(280.,305.,p.x);
                    mask*=max(hardware,shade*gap);
                }
                water*=mask*_Strength;
                float2 offset=water.xy/size*float2(1,-1);
                half3 scene=tex2Dgrad(_MainTex,input.uv+offset,ddx(input.uv),ddy(input.uv)).rgb;
                scene*=1-saturate(water.w)*.78;
                scene+=half3(.62,.86,1)*water.z;
                return half4(scene,1);
            }
            ENDCG
        }
    }
}
