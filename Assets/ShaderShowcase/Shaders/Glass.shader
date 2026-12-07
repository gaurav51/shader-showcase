// Refractive glass: bends the opaque texture behind it along the view-space normal,
// splits red/green/blue by different amounts for dispersion, tints more where the
// glass is thicker (grazing angles), and blends to an environment reflection with
// Schlick fresnel. Optional frosting blurs the refraction with a rotated disc of taps;
// the "etched" pattern alternates frosted and clear bands.
// Technique family: bottles, windows, potions and crystal props in modern games.
Shader "ShaderShowcase/Glass"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.75, 0.95, 1.0, 1)
        _Refraction ("Refraction Strength", Range(0, 0.3)) = 0.09
        _Dispersion ("Dispersion", Range(0, 0.5)) = 0.18
        _Frost ("Frost", Range(0, 1)) = 0
        [Toggle] _Etched ("Etched Bands (frost pattern)", Float) = 0
        _EtchFrequency ("Etch Band Frequency", Float) = 9
        _Roughness ("Reflection Roughness", Range(0, 1)) = 0.05
        [HDR] _SpecColor ("Specular Color", Color) = (6, 6, 6, 1)
        _EdgeDarkening ("Edge Darkening", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "GlassForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One Zero
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Refraction;
                float _Dispersion;
                float _Frost;
                float _Etched;
                float _EtchFrequency;
                float _Roughness;
                half4 _SpecColor;
                float _EdgeDarkening;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionOS = v.positionOS.xyz;
                o.screenPos = ComputeScreenPos(pos.positionCS);
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float NdotV = saturate(dot(N, V));
                float2 screenUV = i.screenPos.xy / i.screenPos.w;

                // Thicker at grazing angles: more bending, more tint.
                float thickness = 1.0 - NdotV;
                float3 nVS = TransformWorldToViewDir(N);
                float2 offset = -nVS.xy * _Refraction * (0.35 + thickness);
                offset.x *= _ScreenParams.y / _ScreenParams.x;

                // Sharp refraction with per-channel dispersion.
                half3 sharp;
                sharp.r = SampleSceneColor(screenUV + offset * (1.0 - _Dispersion)).r;
                sharp.g = SampleSceneColor(screenUV + offset).g;
                sharp.b = SampleSceneColor(screenUV + offset * (1.0 + _Dispersion)).b;

                // Frosting: a rotated disc of taps, with an optional etched band pattern.
                float frost = _Frost;
                if (_Etched > 0.5)
                {
                    float bands = sin(i.positionOS.y * _EtchFrequency * 6.2831 + sin(atan2(i.positionOS.z, i.positionOS.x) * 6.0) * 0.6);
                    frost *= smoothstep(-0.1, 0.1, bands);
                }
                half3 refr = sharp;
                if (frost > 0.01)
                {
                    half3 blur = 0;
                    float rot = Hash21(screenUV * _ScreenParams.xy) * 6.2831;
                    float radius = 0.025 * frost;
                    [unroll] for (int k = 0; k < 8; k++)
                    {
                        float a = rot + k * 0.785398;
                        float r = radius * sqrt((k + 0.5) / 8.0);
                        blur += SampleSceneColor(screenUV + offset + float2(cos(a), sin(a)) * r);
                    }
                    blur /= 8.0;
                    refr = lerp(sharp, blur * 1.08 + 0.04, frost);
                }

                refr *= lerp(half3(1, 1, 1), _Tint.rgb, 0.35 + thickness * 0.65);
                refr *= 1.0 - pow(thickness, 3.0) * _EdgeDarkening;

                // Reflection with Schlick fresnel (F0 = 0.04 for glass).
                float fresnel = 0.04 + 0.96 * pow(thickness, 5.0);
                half3 env = GlossyEnvironmentReflection(reflect(-V, N), _Roughness + frost * 0.4, 1.0);
                half3 color = lerp(refr, env, fresnel);

                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float3 H = normalize(light.direction + V);
                float specPow = lerp(800.0, 60.0, frost);
                color += _SpecColor.rgb * pow(saturate(dot(N, H)), specPow) * light.color * light.shadowAttenuation;

                color = MixFog(color, i.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
