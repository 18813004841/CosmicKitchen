Shader "Sanctuary/ShelterGate"
{
    Properties
    {
        _Charge ("Return", Float) = 0
        _Shelter ("Diameter, angle, radius", Vector) = (11,0,5,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-15" "RenderType"="Transparent" "DisableBatching"="True" }
        ZWrite Off Cull Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Charge,_Clock,_DoorX;
            float4 _Shelter;
            struct v2f {float4 pos:SV_POSITION;float2 p:TEXCOORD0;float2 local:TEXCOORD1;};
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.p=(v.texcoord.xy-.5)*_Shelter.x;
                float c=cos(_Shelter.y),s=sin(_Shelter.y);
                o.local=mul(float2x2(c,-s,s,c),o.p);
                return o;
            }
            fixed4 frag(v2f i):SV_Target
            {
                float t=_Clock;
                float r=length(i.p)/_Shelter.z;
                float a=atan2(i.p.x,i.p.y+.00001)/6.2831853+.5;
                float d=abs(r-1);
                float rim=1-smoothstep(.001,.007,d);
                float ticks=step(.68,frac(a*72-t*.21))*(1-smoothstep(.004,.011,abs(r-.974)));
                float2 b=abs(i.local-float2(.18,-.06))-float2(2.12,1.65);
                float shadow=.68*(1-smoothstep(.12,1.01,length(max(b,0))));
                float2 v=(i.p-float2(_DoorX,-1.58))*float2(.86,1.48);
                float spill=exp2(-dot(v,v)*1.2)*(.46+.10*sin(t*3)+_Charge*.31);
                float fill=saturate((1-r)*18)*(.035+_Charge*.1);
                float light=(rim*.81+ticks*.56+exp2(-d*45)*.26)*(.84+.14*sin(t*3)+_Charge*.44);
                return float4(float3(.24,1,.8)*(light+fill+spill)*(1-shadow)+shadow*float3(.03,.03,.06),
                    saturate(shadow+fill+rim*.56+ticks*.36));
            }
            ENDCG
        }
    }
}
