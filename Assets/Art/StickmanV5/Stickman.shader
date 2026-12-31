Shader "Sanctuary/StickmanMobile" {
 Properties { [HideInInspector] _Tint("Tint",Color)=(1,1,1,1) [HideInInspector] _ModularHead("Head",Float)=0  _Body("Body",Color)=(.19,.18,.2,1) _Eyes("Eyes",Color)=(.43,.84,1,1) }
 SubShader {
  Tags { "RenderType"="Opaque" }
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   half4 _Body, _Eyes, _Tint; half _ModularHead;
   struct v2f { float4 pos:SV_POSITION; half3 col:COLOR0; };
   v2f vert(float4 pos:POSITION, float3 normal:NORMAL, half4 mask:COLOR) {
    v2f o;
    o.pos=UnityObjectToClipPos(pos);
    half3 n=normalize(mul((float3x3)UNITY_MATRIX_IT_MV,normal));
    half key=saturate(dot(n,half3(-.48,.78,.4)));
    half rim=1-saturate(n.z);
    half3 skin=_Body.rgb*(.52+.8*key)+half3(.11,.13,.18)*rim*rim;
    if (_ModularHead > .5) {
     half3 baseCol=mask.rgb;
     #ifndef UNITY_COLORSPACE_GAMMA
     baseCol=GammaToLinearSpace(baseCol);
     #endif
     half3 shaded=baseCol*(.63+.52*key)*_Tint.rgb+half3(.10,.13,.17)*rim*rim;
     // Unmarked head surfaces share the body color, shading and tint.
     half3 detail=lerp(shaded,baseCol*1.45,step(.95,mask.a));
     o.col=lerp(skin*_Tint.rgb,detail,step(.2,mask.a));
    } else o.col=lerp(skin*_Tint.rgb,_Eyes.rgb,mask.r);
    return o;
   }
   fixed4 frag(v2f i):SV_Target { return fixed4(i.col,1); }
   ENDCG
  }
 }
}