// Layered car paint: a colour-shifting ("flip-flop") base coat that changes hue
// with viewing angle, metallic flakes (each a tiny mirror with a random normal that
// glints in the sun), and a glossy clear coat on top with its own sharp highlight
// and fresnel environment reflection.
// Technique family: racing games, car configurators and showroom renders.
Shader "ShaderShowcase/CarPaint"
{
    Properties
    {
        _FaceColor ("Face Color (head-on)", Color) = (0.35, 0.05, 0.55, 1)
        _FlopColor ("Flop Color (grazing)", Color) = (0.0, 0.45, 0.55, 1)
        _FlakeColor ("Flake Color", Color) = (1.0, 0.85, 0.95, 1)
        _FlakeDensity ("Flakes per metre", Float) = 260
        _FlakeAmount ("Flake Amount", Range(0, 1)) = 0.5
        _ClearCoat ("Clear Coat Strength", Range(0, 1)) = 1
        _BaseRoughness ("Base Roughness", Range(0.05, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "CarPaintForward"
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
                half4 _FaceColor;
                half4 _FlopColor;
                half4 _FlakeColor;
                float _FlakeDensity;
                float _FlakeAmount;
                float _ClearCoat;
                float _BaseRoughness;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionOS = v.positionOS.xyz;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float shadow = light.shadowAttenuation;
                float3 L = light.direction;
                float3 H = normalize(L + V);
                float NdotV = saturate(dot(N, V));
                float NdotL = saturate(dot(N, L));

                // Base coat: hue flips with angle.
                half3 base = lerp(_FlopColor.rgb, _FaceColor.rgb, pow(NdotV, 0.8));
                half3 diffuse = base * (NdotL * shadow * light.color + SampleSH(N) * 0.8);
                float specPow = exp2(10.0 * (1.0 - _BaseRoughness) + 1.0);
                half3 baseSpec = base * 2.0 * pow(saturate(dot(N, H)), specPow) * shadow * light.color;

                // Metallic flakes in object space so they stick to the (spinning) car.
                float3 cell = floor(i.positionOS * _FlakeDensity);
                float3 flakeN = normalize(N + (Hash33(cell) * 2.0 - 1.0) * 0.45);
                float flake = pow(saturate(dot(flakeN, H)), 180.0) * step(1.0 - _FlakeAmount, Hash31(cell + 2.3));
                half3 flakes = _FlakeColor.rgb * flake * 6.0 * shadow * light.color;
                // Flakes also catch the environment, adding sparkle in the reflection.
                flakes += _FlakeColor.rgb * GlossyEnvironmentReflection(reflect(-V, flakeN), 0.3, 1.0) * step(1.0 - _FlakeAmount, Hash31(cell + 2.3)) * 0.25;

                // Clear coat: sharp mirror on top.
                float fresnel = 0.04 + 0.96 * pow(1.0 - NdotV, 5.0);
                half3 env = GlossyEnvironmentReflection(reflect(-V, N), 0.02, 1.0);
                half3 coatSpec = pow(saturate(dot(N, H)), 1500.0) * 12.0 * shadow * light.color;

                half3 color = diffuse + baseSpec + flakes;
                color = lerp(color, env, fresnel * _ClearCoat) + coatSpec * _ClearCoat;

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
