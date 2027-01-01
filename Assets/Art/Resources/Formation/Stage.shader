Shader "Sanctuary/Formation"
{
    Properties { _MainTex ("Backdrop", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Background" }
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Portrait;
            float _TopInset;
            fixed4 frag(v2f_img input) : SV_Target
            {
                float2 p = (float2(input.uv.x,1-input.uv.y)-.5)*float2(4320,7680)+float2(540,960);
                if(_Portrait.x>0)
                {
                    float x=p.x-540+_Portrait.x*.5;
                    float slot=floor(x/_Portrait.y);
                    p.x=x-(2*slot+1)*_Portrait.z;
                    p.y-=337;
                }
                else if(p.y<172)
                    p.y=(p.y+_TopInset)*172/(172+_TopInset);
                float2 uv=saturate(p/float2(1080,1114));
                fixed3 col=tex2D(_MainTex,float2(uv.x,1-uv.y)).rgb;
                if(p.x<0 || p.x>1080) col*=.55;
                if(p.y>1074) col=fixed3(.09,.10,.11);
                return fixed4(col,1);
            }
            ENDCG
        }
    }
}
