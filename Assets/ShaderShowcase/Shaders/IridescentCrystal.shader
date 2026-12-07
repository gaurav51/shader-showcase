// Thin-film iridescent crystal: view-angle hue shift (like a soap bubble or
// beetle shell), faceted environment reflection, inner glow and sparkle glints.
// Technique family: collectible gems, magic crystals, power cores.
Shader "ShaderShowcase/IridescentCrystal"
{
    Properties
    {
        _BaseColor ("Base Tint", Color) = (0.35, 0.3, 0.6, 1)
        _FilmThickness ("Film Thickness", Range(0.2, 4)) = 1.6
        _FilmNoise ("Film Noise", Range(0, 2)) = 0.6
        _IridStrength ("Iridescence Strength", Range(0, 2)) = 1.1
        _ReflectStrength ("Reflection Strength", Range(0, 2)) = 0.9
        [HDR] _InnerGlow ("Inner Glow", Color) = (0.6, 0.4, 2.4, 1)
        _SparkleDensity ("Sparkle Density", Float) = 40
        [HDR] _SparkleColor ("Sparkle Color", Color) = (8, 8, 8, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _FilmThickness;
            float _FilmNoise;
            float _IridStrength;
            float _ReflectStrength;
            half4 _InnerGlow;
            float _SparkleDensity;
            half4 _SparkleColor;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "CrystalForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ShowcaseNoise.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.positionOS = v.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float NdotV = saturate(dot(N, V));

                // Thin-film interference approximated with a cosine palette.
                float film = _FilmThickness * (1.0 - NdotV) + Fbm3D(i.positionOS * 3.0 + _Time.y * 0.1) * _FilmNoise;
                half3 irid = 0.5 + 0.5 * cos(6.2831853 * (film + float3(0.0, 0.33, 0.67)));

                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float NdotL = saturate(dot(N, light.direction)) * light.shadowAttenuation;
                float3 H = normalize(light.direction + V);
                float spec = pow(saturate(dot(N, H)), 128.0) * light.shadowAttenuation;

                float3 R = reflect(-V, N);
                half3 env = GlossyEnvironmentReflection(R, 0.05, 1.0);
                half3 ambient = SampleSH(N);

                float fresnel = pow(1.0 - NdotV, 3.0);
                half3 color = _BaseColor.rgb * (NdotL * light.color * 0.6 + ambient);
                color += irid * _IridStrength * (0.25 + fresnel) * (0.5 + NdotL);
                color += env * _ReflectStrength * (0.2 + fresnel);
                color += spec * light.color * 3.0;

                // Inner glow that pulses through the core.
                float core = pow(NdotV, 2.0) * (0.6 + 0.4 * sin(_Time.y * 2.0 + i.positionOS.y * 4.0));
                color += _InnerGlow.rgb * core * 0.6;

                // View-dependent sparkle glints (fixed cells that flash as the angle changes).
                float3 cell = floor(i.positionOS * _SparkleDensity);
                float3 rnd = Hash33(cell) * 2.0 - 1.0;
                float glint = pow(saturate(dot(normalize(rnd), normalize(V + light.direction))), 200.0);
                glint *= step(0.8, Hash31(cell + 3.7));
                color += _SparkleColor.rgb * glint;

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
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
