// Bioluminescent mushroom cap. The cap is a dark, slightly glossy lit surface; light comes from
// within: Voronoi spots that glow through the skin, a soft band of light that brightens toward the
// rim, and radial gills on the underside (back faces, since the cap is single-sided with Cull Off).
// Every cap breathes on its own phase, hashed from its pivot, so a ring of them shimmers rather
// than pulsing in lock-step.
// Mesh contract: a lathe whose object-space y runs 0 (rim) .. _CapHeight (crown).
// Technique family: bioluminescence, emissive masks, two-sided shading, per-instance variation.
Shader "VfxShowcase/GlowCap"
{
    Properties
    {
        _CapColor ("Cap Colour", Color) = (0.05, 0.07, 0.09, 1)
        _Gloss ("Gloss", Range(8, 256)) = 48
        [HDR] _SpotColor ("Spot Glow", Color) = (0.3, 2.4, 2.2, 1)
        [HDR] _RimGlow ("Rim Glow", Color) = (0.1, 0.9, 0.85, 1)
        [HDR] _GillColor ("Gill Glow", Color) = (0.2, 1.6, 1.5, 1)
        _SpotScale ("Spot Scale", Float) = 7
        _SpotSize ("Spot Size", Range(0.05, 0.6)) = 0.26
        _CapHeight ("Cap Height (object units)", Float) = 0.38
        _PulseSpeed ("Pulse Speed", Float) = 1.3
        _PulseDepth ("Pulse Depth", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "../../ShaderShowcase/Shaders/ShowcaseNoise.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _CapColor;
            float _Gloss;
            half4 _SpotColor;
            half4 _RimGlow;
            half4 _GillColor;
            float _SpotScale;
            float _SpotSize;
            float _CapHeight;
            float _PulseSpeed;
            float _PulseDepth;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "GlowCapForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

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
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.positionOS = v.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 N = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float t = saturate(i.positionOS.y / _CapHeight);          // 0 rim .. 1 crown

                // Per-cap breathing, phase hashed from the pivot.
                float3 pivot = TransformObjectToWorld(float3(0, 0, 0));
                float phase = Hash31(floor(pivot * 7.3)) * 6.2831;
                float pulse = 1.0 - _PulseDepth * (0.5 + 0.5 * sin(_Time.y * _PulseSpeed + phase));

                // Lighting: main light with shadows, SH, Blinn spec, plus additional lights (fireflies).
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float atten = light.shadowAttenuation * light.distanceAttenuation;
                float ndl = saturate(dot(N, light.direction) * 0.7 + 0.3);
                float3 H = normalize(light.direction + V);
                float spec = pow(saturate(dot(N, H)), _Gloss) * 0.6;
                float3 diffuse = light.color * ndl * atten + SampleSH(N);
                float3 specular = light.color * spec * atten;

                #if defined(_ADDITIONAL_LIGHTS)
                {
                    uint count = GetAdditionalLightsCount();
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    LIGHT_LOOP_BEGIN(count)
                        Light l = GetAdditionalLight(lightIndex, i.positionWS);
                        float d = saturate(dot(N, l.direction) * 0.7 + 0.3);
                        diffuse += l.color * d * l.distanceAttenuation;
                        specular += l.color * l.distanceAttenuation * pow(saturate(dot(N, normalize(l.direction + V))), _Gloss) * 0.6;
                    LIGHT_LOOP_END
                }
                #endif

                float3 col = _CapColor.rgb * diffuse + specular;

                if (front)
                {
                    // Glowing spots seen through the skin: soft core + faint halo, only on the upper cap.
                    float2 vor = Voronoi3D(i.positionOS * _SpotScale + 3.1, 0.0);
                    float spot = smoothstep(_SpotSize, _SpotSize * 0.35, vor.x);
                    float halo = smoothstep(_SpotSize * 2.2, _SpotSize, vor.x) * 0.25;
                    spot = (spot + halo) * smoothstep(0.12, 0.35, t);
                    // Light band brightening toward the rim, with a fresnel lift on the silhouette.
                    float rim = pow(1.0 - t, 3.0) * 0.8 + pow(1.0 - saturate(dot(N, V)), 4.0) * 0.5;
                    col += (_SpotColor.rgb * spot + _RimGlow.rgb * rim) * pulse;
                }
                else
                {
                    // Gills: radial lamellae glowing brightest near the stem.
                    float ang = atan2(i.positionOS.z, i.positionOS.x);
                    float gill = pow(0.5 + 0.5 * sin(ang * 46.0), 3.0);
                    float r = length(i.positionOS.xz);
                    float fade = saturate(1.0 - r * 1.6) * 0.7 + 0.3;
                    col = col * 0.4 + _GillColor.rgb * (0.25 + gill * 0.75) * fade * pulse;
                }

                col = MixFog(col, i.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float3 nws = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDir = normalize(_LightPosition - ws);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, nws, lightDir));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = cs;
                return o;
            }

            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }

            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
