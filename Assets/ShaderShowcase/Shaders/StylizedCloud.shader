// Stylised cumulus clouds from plain spheres. The vertex shader puffs the surface
// out with slow 3D noise; the fragment shader uses wrapped, softly banded lighting
// between a lavender shadow and warm white, darkens the cloud base, adds a golden
// "silver lining" when the sun is behind it and a soft rim, and a faint inner
// glow for a heavenly look.
// Technique family: painterly skies and cloud kingdoms in stylised adventure games.
Shader "ShaderShowcase/StylizedCloud"
{
    Properties
    {
        _LitColor ("Lit Color", Color) = (1.0, 0.97, 0.92, 1)
        _ShadowColor ("Shadow Color", Color) = (0.62, 0.62, 0.85, 1)
        _BaseColor ("Underside Color", Color) = (0.5, 0.48, 0.7, 1)
        [HDR] _LiningColor ("Silver Lining", Color) = (2.2, 1.7, 1.0, 1)
        _Puff ("Puffiness", Range(0, 0.5)) = 0.18
        _PuffScale ("Puff Scale", Float) = 1.6
        _Softness ("Light Softness", Range(0.05, 1)) = 0.45
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "ShowcaseNoise.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _LitColor;
            half4 _ShadowColor;
            half4 _BaseColor;
            half4 _LiningColor;
            float _Puff;
            float _PuffScale;
            float _Softness;
        CBUFFER_END

        float3 Puff(float3 positionWS, float3 normalWS, out float n)
        {
            n = Fbm3D(positionWS * _PuffScale + float3(_Time.y * 0.04, 0, _Time.y * 0.03));
            return positionWS + normalWS * (n - 0.35) * _Puff * 2.0;
        }
        ENDHLSL

        Pass
        {
            Name "CloudForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float puff : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                o.positionWS = Puff(TransformObjectToWorld(v.positionOS.xyz), n, o.puff);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = n;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // Bumpy normal from the puff noise so lumps catch the light.
                float3 p = i.positionWS * _PuffScale * 2.0;
                float3 bump = float3(ValueNoise3D(p) - 0.5, ValueNoise3D(p + 5.3) - 0.5, ValueNoise3D(p + 9.1) - 0.5);
                float3 N = normalize(normalize(i.normalWS) + bump * 0.6);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float shadow = lerp(0.55, 1.0, light.shadowAttenuation);

                // Wrapped light, softly stepped into a painterly two-tone.
                float wrap = dot(N, light.direction) * 0.5 + 0.5;
                float lit = smoothstep(0.5 - _Softness * 0.5, 0.5 + _Softness * 0.5, wrap) * shadow;
                half3 sunTint = lerp(half3(1, 1, 1), light.color, 0.4);
                half3 color = lerp(_ShadowColor.rgb, _LitColor.rgb * sunTint, lit);

                // Darker, cooler underside.
                color = lerp(_BaseColor.rgb, color, smoothstep(-0.7, 0.2, N.y));
                color += SampleSH(N) * 0.15;

                // Silver lining when looking toward the sun, plus a soft rim everywhere.
                float rim = pow(1.0 - saturate(dot(N, V)), 3.0);
                float backlit = pow(saturate(dot(-V, light.direction)), 2.0);
                color += _LiningColor.rgb * rim * (0.25 + backlit * 1.2);

                color = MixFog(color, i.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ShowcaseShadow.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                float puff;
                o.positionCS = ShowcaseShadowPositionCS(Puff(TransformObjectToWorld(v.positionOS.xyz), n, puff), n);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float puff;
                o.positionCS = TransformWorldToHClip(Puff(TransformObjectToWorld(v.positionOS.xyz), TransformObjectToWorldNormal(v.normalOS), puff));
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
