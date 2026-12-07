// Procedural snow cover: snow settles on upward-facing surfaces (normal vs world up
// + noise), thickens the mesh in the vertex shader, gets carved by a persistent
// trail texture (painted by ShowcaseSnowTrail), and is shaded with soft wrapped
// light, blue-tinted shadows, subsurface glow and view-dependent ice-crystal sparkles.
// Technique family: winter levels, deformable snow in adventure and survival games.
Shader "ShaderShowcase/Snow"
{
    Properties
    {
        _RockColor ("Rock Color", Color) = (0.22, 0.21, 0.24, 1)
        _RockColor2 ("Rock Color 2", Color) = (0.4, 0.37, 0.36, 1)
        _SnowColor ("Snow Color", Color) = (0.95, 0.97, 1.0, 1)
        _SnowShadowColor ("Snow Shadow Color", Color) = (0.42, 0.55, 0.85, 1)
        [HDR] _SSSColor ("Subsurface Color", Color) = (0.3, 0.55, 0.9, 1)
        _Coverage ("Coverage", Range(0, 1.5)) = 0.75
        _CoverageSharpness ("Coverage Sharpness", Range(1, 20)) = 7
        _SnowHeight ("Snow Thickness (vertex)", Range(0, 0.3)) = 0.09
        [Toggle] _UseTrail ("Use Trail Texture", Float) = 1
        _TrailDepth ("Trail Depth", Range(0, 1)) = 0.9
        _SparkleDensity ("Sparkle Density (per metre)", Float) = 90
        [HDR] _SparkleColor ("Sparkle Color", Color) = (6, 6, 7, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "ShowcaseNoise.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _RockColor;
            half4 _RockColor2;
            half4 _SnowColor;
            half4 _SnowShadowColor;
            half4 _SSSColor;
            float _Coverage;
            float _CoverageSharpness;
            float _SnowHeight;
            float _UseTrail;
            float _TrailDepth;
            float _SparkleDensity;
            half4 _SparkleColor;
        CBUFFER_END

        // Set globally by ShowcaseSnowTrail. Rect = (centre x, centre z, size, enabled).
        TEXTURE2D(_SnowTrailTex); SAMPLER(sampler_SnowTrailTex);
        float4 _SnowTrailRect;

        float SnowCoverage(float3 normalWS, float3 positionWS)
        {
            float n = Fbm2D(positionWS.xz * 3.0) - 0.5;
            float c = (normalWS.y - (1.0 - _Coverage)) * _CoverageSharpness + n * 2.0;
            return saturate(c);
        }

        float SampleTrail(float3 positionWS)
        {
            float2 uv = (positionWS.xz - _SnowTrailRect.xy) / max(_SnowTrailRect.z, 1e-3) + 0.5;
            float inside = step(0.0, uv.x) * step(uv.x, 1.0) * step(0.0, uv.y) * step(uv.y, 1.0);
            float t = SAMPLE_TEXTURE2D_LOD(_SnowTrailTex, sampler_SnowTrailTex, uv, 0).r;
            return t * inside * _SnowTrailRect.w * _UseTrail;
        }

        float3 SnowDisplace(float3 positionWS, float3 normalWS, out float coverage, out float trail)
        {
            coverage = SnowCoverage(normalWS, positionWS);
            trail = SampleTrail(positionWS);
            float lumps = 0.75 + 0.5 * ValueNoise2D(positionWS.xz * 6.0);
            return positionWS + float3(0, 1, 0) * coverage * _SnowHeight * lumps * (1.0 - trail * _TrailDepth);
        }
        ENDHLSL

        Pass
        {
            Name "SnowForward"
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
                float coverage : TEXCOORD2;
                float trail : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                o.positionWS = SnowDisplace(TransformObjectToWorld(v.positionOS.xyz), n, o.coverage, o.trail);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = n;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 baseN = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float shadow = light.shadowAttenuation;

                // Sharpen coverage per pixel for crisp snow edges.
                float coverage = smoothstep(0.35, 0.65, SnowCoverage(baseN, i.positionWS));

                // Soft snow normal: lumpy noise; trail edges form little ridges.
                float2 p = i.positionWS.xz * 8.0;
                float3 snowN = normalize(baseN + float3(ValueNoise2D(p) - 0.5, 0, ValueNoise2D(p + 7.1) - 0.5) * 0.35
                    + float3(ValueNoise2D(p * 4.0) - 0.5, 0, ValueNoise2D(p * 4.0 + 3.3) - 0.5) * 0.15);
                float3 N = normalize(lerp(baseN, snowN, coverage));

                // Rock.
                float rockNoise = Fbm3D(i.positionWS * 4.0);
                half3 rock = lerp(_RockColor.rgb, _RockColor2.rgb, rockNoise);
                float NdotL = saturate(dot(N, light.direction));
                half3 rockLit = rock * (NdotL * shadow * light.color + SampleSH(N));

                // Snow: wrapped diffuse, blue shadows, subsurface, sparkles.
                float wrap = saturate((dot(N, light.direction) + 0.4) / 1.4) * shadow;
                // Mostly neutral light so warm suns don't turn snow pink.
                half3 sunTint = lerp(half3(1, 1, 1), light.color, 0.35);
                half3 snow = lerp(_SnowShadowColor.rgb, _SnowColor.rgb * sunTint, wrap);
                snow += SampleSH(N) * 0.25;
                float sss = pow(saturate(dot(V, -light.direction)), 3.0) * 0.4 + pow(1.0 - saturate(dot(N, V)), 3.0) * 0.3;
                snow += _SSSColor.rgb * sss;
                // Pressed snow in the trail is denser and darker.
                snow *= lerp(1.0, 0.78, i.trail);

                float3 cell = floor(i.positionWS * _SparkleDensity);
                float3 rnd = normalize(Hash33(cell) * 2.0 - 1.0);
                float3 H = normalize(light.direction + V);
                float glint = pow(saturate(dot(rnd, H)), 400.0) * step(0.75, Hash31(cell + 1.3)) * shadow;
                snow += _SparkleColor.rgb * glint;

                half3 color = lerp(rockLit, snow, coverage);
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
                float c, t;
                o.positionCS = ShowcaseShadowPositionCS(SnowDisplace(TransformObjectToWorld(v.positionOS.xyz), n, c, t), n);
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
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                float c, t;
                o.positionCS = TransformWorldToHClip(SnowDisplace(TransformObjectToWorld(v.positionOS.xyz), n, c, t));
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
