Shader "Sanctuary/CityVisitor"
{
    SubShader
    {
        CGINCLUDE
        #include "UnityCG.cginc"
        float4 body(float4 vertex:POSITION):SV_POSITION { return UnityObjectToClipPos(vertex); }
        float4 expand(float4 vertex:POSITION, float3 normal:NORMAL):SV_POSITION
        {
            float4 p=UnityObjectToClipPos(vertex);
            float2 n=mul((float3x3)UNITY_MATRIX_V,UnityObjectToWorldNormal(normal)).xy;
            n.y*=_ProjectionParams.x;
            p.xy+=n*clamp(_ScreenParams.y*.003,2,3.5)*2*p.w/_ScreenParams.xy;
            return p;
        }
        fixed4 outline():SV_Target {return fixed4(.99,.89,.62,.94);}
        fixed4 hidden():SV_Target {return fixed4(.12,.46,.47,1);}
        ENDCG
        ZWrite Off
        Pass
        {
            // Record the whole silhouette, including areas behind scenery.
            ColorMask 0
            ZTest Always
            Stencil { Ref 1 ReadMask 1 WriteMask 1 Comp Always Pass Replace }
            CGPROGRAM
            #pragma vertex body
            #pragma fragment hidden
            ENDCG
        }
        Pass
        {
            // Exclude visible pixels before filling the occluded part.
            ColorMask 0
            ZTest LEqual
            Stencil { Ref 2 ReadMask 2 WriteMask 2 Comp Always Pass Replace }
            CGPROGRAM
            #pragma vertex body
            #pragma fragment hidden
            ENDCG
        }
        Pass
        {
            ZTest Always
            Stencil { Ref 1 ReadMask 3 Comp Equal }
            CGPROGRAM
            #pragma vertex body
            #pragma fragment hidden
            ENDCG
        }
        Pass
        {
            ZTest Always
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            Stencil { Ref 0 ReadMask 1 Comp Equal }
            CGPROGRAM
            #pragma vertex expand
            #pragma fragment outline
            ENDCG
        }
    }
}

