Shader "Vertigo/Runner"
{
    // The character and small props: soft wrapped light, a sky rim that keeps the silhouette readable, optional glow.
    Properties
    {
        [MainColor] _Color ("Color", Color) = (0.1, 0.12, 0.2, 1)
        [HDR] _Glow ("Glow", Color) = (0, 0, 0, 1)
        _Rim ("Rim", Float) = 0.6
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull [_Cull]
        HLSLINCLUDE
        #include "VertigoCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Color, _Glow;
            float _Rim, _Cull;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            struct Varyings { float4 posCS : SV_POSITION; float3 posWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };

            Varyings Vert(float4 posOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings o;
                o.posWS = TransformObjectToWorld(posOS.xyz);
                o.posCS = TransformWorldToHClip(o.posWS);
                o.normalWS = TransformObjectToWorldNormal(normalOS);
                return o;
            }

            float4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0), v = normalize(_WorldSpaceCameraPos - i.posWS);
                float3 c = Light3(_Color.rgb, n, i.posWS, i.posCS, 0.35);
                float3 h = normalize(v + _MainLightPosition.xyz);
                c += _MainLightColor.rgb * pow(saturate(dot(n, h)), 40.0) * 0.12;
                float rim = pow(1.0 - saturate(dot(n, v)), 3.0) * _Rim;
                c += rim * SkyColor(normalize(reflect(-v, n) * float3(1, 0.5, 1) + float3(0, 0.3, 0))) * 0.6;
                return float4(Haze(c + _Glow.rgb, i.posWS), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment DepthFrag
            #include "VertigoPasses.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex PlainVert
            #pragma fragment DepthFrag
            #include "VertigoPasses.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex PlainVert
            #pragma fragment NormalFrag
            #include "VertigoPasses.hlsl"
            ENDHLSL
        }
    }
}
