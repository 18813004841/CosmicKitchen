Shader "Sanctuary/Rounded" {
 Properties { _MainTex("Atlas",2D)="white"{} _Tint("Tint",Color)=(1,1,1,1) }
 SubShader {
  Tags { "RenderType"="Opaque" }
  Pass {
   Cull Off
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _MainTex;
   half4 _Tint;
   struct Output { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half3 n:TEXCOORD1; };
   Output vert(appdata_base v) {
     Output o;
     o.pos=UnityObjectToClipPos(v.vertex);
     o.uv=v.texcoord.xy;
     o.n=mul((float3x3)UNITY_MATRIX_IT_MV,v.normal);
     return o;
   }
   fixed4 frag(Output i):SV_Target {
     half3 n=normalize(i.n);
     if(n.z<0)n=-n;
     half key=saturate(dot(n,half3(-.45,.72,.53)));
     half3 color=tex2D(_MainTex,i.uv).rgb*_Tint.rgb;
     half rim=1-n.z;
     return half4(color*(half3(.56,.59,.68)+key*.54+rim*rim*.13),1);
   }
   ENDCG
  }
 }
}
