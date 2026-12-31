Shader "Sanctuary/ShelterEnergy"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("Renderer", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        _Region ("Atlas region", Vector) = (0,0,1,1)
        _Tier ("Shelter level", Float) = 13
        _Phase ("Time offset", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off Lighting Off ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"
            float4 _Region;
            float _Tier, _Phase;

            float glow(float2 p, float k) { return exp2(-dot(p,p)*k); }

            // Project two counter-rotating energy trails onto tilted orbital planes.
            float orbit(float2 p,float angle,float direction)
            {
                float2 axis=float2(.88,.475*direction);
                float2 q=float2(dot(p,axis),dot(p,float2(-axis.y,axis.x)));
                float2 unit=q/float2(.41,.137);
                float2 head=float2(cos(angle),sin(angle));
                float d=length(unit)-1;
                float trail=exp2(-d*d*75)*pow(saturate(dot(unit/max(length(unit),.001),head)),6);
                float2 v=q-head*float2(.41,.137);
                return trail*.6+glow(v,450)+glow(v,1750);
            }

            half4 frag(v2f input) : SV_Target
            {
                float2 uv=(input.texcoord-_Region.xy)/_Region.zw;
                float2 sampleUV=uv;
                float t=_Time.y+_Phase;
                float3 light=0;
                if (_Tier<13.5)
                {
                    float2 p=uv-float2(.524,.651);
                    float spin=orbit(p,t*2.25,1)+orbit(p,-t*1.83+2,-1);
                    light=float3(.84,.35,1)*spin+float3(.9,.21,1)*glow(p,80)*(.55+.32*sin(4*t));
                }
                else if (_Tier<14.5)
                {
                    // Rigid upper deck, fixed landing pad. Only the beam between them changes length.
                    float lift=.023*sin(t*2.05);
                    sampleUV.y-=lift*smoothstep(.33,.47,uv.y);
                    float2 p=uv-float2(.50,.405);
                    float beam=smoothstep(.29,.35,uv.y)*(1-smoothstep(.48,.54,uv.y));
                    float ripple=.5+.5*cos(105*p.y-7*t);
                    light=float3(.15,1,.66)*beam*(exp2(-p.x*p.x*210)*(.23+.36*ripple)
                          +glow(float2(p.x,p.y+.075),150)*.38);
                }
                else
                {
                    float2 p=uv-float2(.51,.76);
                    float pulse=.5+.5*sin(t*2.8);
                    float wave=frac(t*.446);
                    float rim=length(p)-.055-wave*.149;
                    float flare=glow(p,65)*(.24+.85*pulse)+exp2(-rim*rim*3400)*(1-wave)*.6;
                    flare+=glow(p*float2(.26,3),90)*pulse*.87;
                    light=float3(1,.68,.16)*flare;
                }
                float2 atlas=_Region.xy+clamp(sampleUV,.006,.994)*_Region.zw;
                half4 c=SampleSpriteTexture(atlas)*input.color;
                c.rgb=c.rgb*c.a+light*input.color.a;
                return c;
            }
            ENDCG
        }
    }
}
