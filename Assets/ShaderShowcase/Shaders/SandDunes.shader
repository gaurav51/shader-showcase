// Desert sand: wind ripples bent into the normal (fading on steep slip faces),
// high-contrast diffuse, a broad shimmering "ocean" specular across the dune
// faces, per-grain glitter from random micro-normals, a warm rim glow and
// drifting wind streaks.
// Technique family: desert adventure games famous for glittering, shimmering dunes.
Shader "ShaderShowcase/SandDunes"
{
    Properties
    {
        _SandColor ("Sand Color", Color) = (0.93, 0.68, 0.47, 1)
        _ShadowColor ("Shadow Color", Color) = (0.5, 0.3, 0.36, 1)
        _WindDir ("Wind Direction (xz)", Vector) = (1, 0, 0.35, 0)
        _RippleScale ("Ripple Frequency", Float) = 9
        _RippleStrength ("Ripple Strength", Range(0, 1)) = 0.5
        [HDR] _OceanSpecColor ("Ocean Specular Color", Color) = (1.4, 1.0, 0.7, 1)
        _OceanSpecPower ("Ocean Specular Power", Range(4, 128)) = 28
        [HDR] _GlitterColor ("Glitter Color", Color) = (5, 4.5, 3.5, 1)
        _GlitterDensity ("Glitter Grains per metre", Float) = 140
        _GlitterAmount ("Glitter Amount", Range(0, 1)) = 0.3
        [HDR] _RimColor ("Rim Color", Color) = (1.2, 0.7, 0.5, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "SandForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _SandColor;
                half4 _ShadowColor;
                float4 _WindDir;
                float _RippleScale;
                float _RippleStrength;
                half4 _OceanSpecColor;
                float _OceanSpecPower;
                half4 _GlitterColor;
                float _GlitterDensity;
                float _GlitterAmount;
                half4 _RimColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 baseN = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float shadow = light.shadowAttenuation;

                // Wind ripples: wavy bands perpendicular to the wind, warped by noise.
                float2 wind = normalize(_WindDir.xz + 1e-5);
                float2 p = i.positionWS.xz;
                float warp = Fbm2D(p * 1.5) * 2.0;
                float phase = dot(p, wind) * _RippleScale + warp * 6.0;
                float slopeFade = smoothstep(0.55, 0.85, baseN.y);   // no ripples on the slip face
                float ripple = cos(phase) * _RippleStrength * slopeFade;
                float3 N = normalize(baseN + float3(wind.x, 0, wind.y) * ripple);

                // High-contrast diffuse so dune shapes read clearly.
                float NdotL = dot(N, light.direction);
                float diffuse = saturate(NdotL * 1.8 + 0.25) * lerp(0.3, 1.0, shadow);
                // Half-neutral sun so a warm key light doesn't push the sand to orange.
                half3 sunTint = lerp(half3(1, 1, 1), light.color, 0.5);
                half3 color = lerp(_ShadowColor.rgb, _SandColor.rgb * sunTint, diffuse);
                color += _SandColor.rgb * SampleSH(N) * 0.25;

                // Broad specular sheen across the ripples ("ocean" spec).
                float3 H = normalize(light.direction + V);
                float ocean = pow(saturate(dot(N, H)), _OceanSpecPower) * shadow;
                color += _OceanSpecColor.rgb * ocean * 0.4;

                // Glitter: every grain has its own random micro-normal.
                float3 grainCell = floor(i.positionWS * _GlitterDensity);
                float3 grainN = normalize(Hash33(grainCell) * 2.0 - 1.0 + N * 0.6);
                float glint = pow(saturate(dot(grainN, H)), 300.0);
                glint *= step(1.0 - _GlitterAmount, Hash31(grainCell + 7.7)) * shadow;
                color += _GlitterColor.rgb * glint;

                // Rim glow on silhouettes.
                float rim = pow(1.0 - saturate(dot(N, V)), 4.0);
                color += _RimColor.rgb * rim * 0.5;

                // Drifting wind streaks.
                float streak = Fbm2D(float2(dot(p, wind) * 2.0 - _Time.y * 1.5, dot(p, float2(-wind.y, wind.x)) * 12.0));
                color += _SandColor.rgb * smoothstep(0.6, 0.85, streak) * 0.18;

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
                o.positionCS = ShowcaseShadowPositionCS(TransformObjectToWorld(v.positionOS.xyz), TransformObjectToWorldNormal(v.normalOS));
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
