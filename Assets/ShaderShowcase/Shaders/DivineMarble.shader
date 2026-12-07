// Heavenly marble with gold-filled cracks (kintsugi). Soft white stone with warped
// sine veins and a little subsurface warmth; a separate Voronoi crack network is
// filled with polished gold that reflects the environment, sparkles, and carries
// slow pulses of divine light travelling along the veins.
// Technique family: temples, holy relics and celestial architecture.
Shader "ShaderShowcase/DivineMarble"
{
    Properties
    {
        _StoneColor ("Stone Color", Color) = (0.97, 0.96, 0.95, 1)
        _VeinColor ("Grey Vein Color", Color) = (0.62, 0.62, 0.68, 1)
        _GoldColor ("Gold Color", Color) = (1.0, 0.76, 0.33, 1)
        [HDR] _GlowColor ("Divine Glow", Color) = (3.0, 2.2, 1.0, 1)
        _CrackScale ("Gold Crack Scale", Float) = 1.1
        _CrackWidth ("Gold Crack Width", Range(0.005, 0.1)) = 0.022
        _PulseSpeed ("Pulse Speed", Float) = 0.6
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "MarbleForward"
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
                half4 _StoneColor;
                half4 _VeinColor;
                half4 _GoldColor;
                half4 _GlowColor;
                float _CrackScale;
                float _CrackWidth;
                float _PulseSpeed;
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
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float shadow = light.shadowAttenuation;
                float3 H = normalize(light.direction + V);
                float3 R = reflect(-V, N);
                float3 p = i.positionWS;

                // Marble veins.
                float phase = dot(p, float3(0.5, 0.9, 0.35)) * 2.6 + Fbm3D(p * 1.3) * 6.5;
                float vein = pow(1.0 - abs(sin(phase)), 14.0) + pow(1.0 - abs(sin(phase * 2.3 + 1.0)), 30.0) * 0.5;
                half3 stone = lerp(_StoneColor.rgb, _VeinColor.rgb, saturate(vein) * 0.45);
                stone *= 0.96 + 0.04 * ValueNoise3D(p * 30.0);

                // Gold crack network (warped Voronoi edges).
                float3 cp = p * _CrackScale + (float3(ValueNoise3D(p * 1.7), ValueNoise3D(p * 1.7 + 3.1), ValueNoise3D(p * 1.7 + 6.2)) - 0.5) * 0.8;
                float2 vor = Voronoi3D(cp, 0.0).xy;
                float edgeDist = vor.y - vor.x;
                float gold = 1.0 - smoothstep(_CrackWidth * 0.6, _CrackWidth, edgeDist);

                // Stone lighting: wrapped diffuse + gentle subsurface warmth.
                float wrap = saturate((dot(N, light.direction) + 0.3) / 1.3) * lerp(0.35, 1.0, shadow);
                half3 sunTint = lerp(half3(1, 1, 1), light.color, 0.3); // keep the marble white under a warm sun
                half3 stoneLit = stone * (wrap * sunTint * 1.1 + SampleSH(N) * 0.6 + 0.08);
                stoneLit += stone * half3(1.0, 0.85, 0.7) * pow(1.0 - saturate(dot(N, V)), 3.0) * 0.15;
                stoneLit += pow(saturate(dot(N, H)), 90.0) * 0.35 * shadow * light.color;

                // Gold: metallic reflection + sharp highlight + glints.
                half3 env = GlossyEnvironmentReflection(R, 0.15, 1.0);
                half3 goldLit = _GoldColor.rgb * (env * 1.4 + 0.25 + pow(saturate(dot(N, H)), 120.0) * 4.0 * shadow * light.color);
                float3 gcell = floor(p * 90.0);
                goldLit += _GoldColor.rgb * 6.0 * pow(saturate(dot(normalize(Hash33(gcell) * 2.0 - 1.0), H)), 200.0) * step(0.8, Hash31(gcell));

                // Divine light pulsing along the veins.
                float pulse = pow(0.5 + 0.5 * sin(dot(p, float3(0.2, 1.0, 0.2)) * 2.5 - _Time.y * _PulseSpeed * 6.2831), 10.0);
                half3 glow = _GlowColor.rgb * gold * (0.15 + pulse * 0.9);

                half3 color = lerp(stoneLit, goldLit, gold) + glow;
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
