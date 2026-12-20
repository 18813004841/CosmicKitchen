Shader "CosmicKitchen/UI/Grayscale"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            sampler2D _MainTex;
            float4 _ClipRect;
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 local : TEXCOORD1;
                fixed4 color : COLOR;
            };
            Varyings vert(appdata_full input)
            {
                Varyings o;
                o.position=UnityObjectToClipPos(input.vertex);
                o.local=input.vertex.xy;
                o.uv=input.texcoord.xy;
                o.color=input.color;
                return o;
            }
            fixed4 frag(Varyings input) : SV_Target
            {
                fixed4 c=tex2D(_MainTex,input.uv)*input.color;
                c.rgb=dot(c.rgb,half3(.2126,.7152,.0722)).xxx;
                #ifdef UNITY_UI_CLIP_RECT
                c.a*=UnityGet2DClipping(input.local,_ClipRect);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
