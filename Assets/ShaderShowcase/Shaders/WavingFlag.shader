// Waving flag. All motion is in the vertex shader: travelling sine waves plus a slow
// gust noise ripple along the cloth, pinned at the pole and growing toward the free
// edge, with a slight droop when the wind drops. Normals are rebuilt from the same
// displacement function, folds get darker (cheap cloth AO), the cloth is lit from
// both sides with some light shining through, and the design is drawn procedurally.
// Technique family: castles, ships, sports games and capture-the-flag modes.
Shader "ShaderShowcase/WavingFlag"
{
    Properties
    {
        _FieldColor ("Field Color", Color) = (0.08, 0.12, 0.45, 1)
        _BandColor ("Band Color", Color) = (0.85, 0.15, 0.25, 1)
        _EmblemColor ("Emblem Color", Color) = (1, 0.82, 0.3, 1)
        _Size ("Flag Size (w, h)", Vector) = (1.8, 1.1, 0, 0)
        _Amplitude ("Wave Amplitude", Float) = 0.12
        _WindSpeed ("Wind Speed", Float) = 2.4
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "ShowcaseNoise.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _FieldColor;
            half4 _BandColor;
            half4 _EmblemColor;
            float4 _Size;
            float _Amplitude;
            float _WindSpeed;
        CBUFFER_END

        // Displacement (z) and droop (y) for a point on the flag; uv in 0..1.
        float3 FlagOffset(float2 uv)
        {
            uv = saturate(uv);   // normals sample just past the edges; pow() of a negative is NaN
            float t = _Time.y * _WindSpeed;
            float gust = ValueNoise2D(float2(_Time.y * 0.35, 1.7));
            float amp = _Amplitude * (0.5 + gust) * pow(uv.x, 0.9);
            float z = sin(uv.x * 9.0 - t * 2.2 + uv.y * 1.3) * amp
                    + sin(uv.x * 17.0 - t * 3.7 - uv.y * 2.5) * amp * 0.35
                    + (ValueNoise2D(float2(uv.x * 4.0 - t * 1.2, uv.y * 3.0)) - 0.5) * amp * 0.8;
            float droop = -uv.x * uv.x * 0.18 * (1.0 - gust) * _Size.y;
            float pull = -abs(z) * 0.25 * uv.x;   // cloth shortens as it folds
            return float3(pull, droop, z);
        }

        float3 FlagPos(float2 uv) { return float3(uv.x * _Size.x, (uv.y - 0.5) * _Size.y, 0) + FlagOffset(uv); }
        ENDHLSL

        Pass
        {
            Name "FlagForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float fold : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float2 uv = v.uv;
                float3 p = FlagPos(uv);
                float e = 0.01;
                float3 du = FlagPos(uv + float2(e, 0)) - FlagPos(uv - float2(e, 0));
                float3 dv = FlagPos(uv + float2(0, e)) - FlagPos(uv - float2(0, e));
                float3 n = cross(dv, du);
                n = dot(n, n) > 1e-12 ? normalize(n) : float3(0, 0, -1);
                float3 off = FlagOffset(uv);
                float3 offL = FlagOffset(uv - float2(0.04, 0)), offR = FlagOffset(uv + float2(0.04, 0));
                o.fold = saturate((offL.z + offR.z - 2.0 * off.z) * 12.0 / max(_Amplitude, 1e-3)); // concave = in a fold

                VertexPositionInputs pos = GetVertexPositionInputs(p);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(n);
                o.uv = uv;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            float Star(float2 p, float r)
            {
                // Five-point star SDF (Inigo Quilez).
                const float2 k1 = float2(0.809016994375, -0.587785252292);
                const float2 k2 = float2(-k1.x, k1.y);
                p.x = abs(p.x);
                p -= 2.0 * max(dot(k1, p), 0.0) * k1;
                p -= 2.0 * max(dot(k2, p), 0.0) * k2;
                p.x = abs(p.x);
                p.y -= r;
                float2 ba = 0.45 * float2(-k1.y, k1.x) - float2(0, 1);
                float h = clamp(dot(p, ba) / dot(ba, ba), 0.0, r);
                return length(p - ba * h) * sign(p.y * ba.x - p.x * ba.y);
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 N = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));

                // Design: field, diagonal band, gold border, star emblem.
                float2 uv = i.uv;
                float2 a = float2(uv.x * _Size.x / _Size.y, uv.y);
                half3 albedo = _FieldColor.rgb;
                float band = abs((uv.y - 0.5) - (uv.x - 0.55) * 0.6);
                albedo = lerp(albedo, _BandColor.rgb, step(band, 0.11));
                albedo = lerp(albedo, _EmblemColor.rgb, step(band, 0.11) * step(0.085, band));
                float border = min(min(uv.y, 1.0 - uv.y), min(uv.x * 2.0, (1.0 - uv.x) * 2.0));
                albedo = lerp(albedo, _EmblemColor.rgb, step(border, 0.035));
                float star = Star((a - float2(0.42, 0.66)) * float2(1, -1), 0.17);
                albedo = lerp(albedo, _EmblemColor.rgb, 1.0 - smoothstep(-0.005, 0.005, star));
                // Weave.
                albedo *= 0.92 + 0.08 * step(0.5, frac(uv.x * 180.0)) * step(0.5, frac(uv.y * 110.0));

                float ndl = dot(N, light.direction);
                float shadow = lerp(0.35, 1.0, light.shadowAttenuation);
                half3 diffuse = albedo * (saturate(ndl) * light.color * shadow + SampleSH(N));
                half3 through = albedo * light.color * saturate(-ndl) * 0.35 * shadow;   // light through the cloth
                float sheen = pow(1.0 - saturate(dot(N, V)), 3.0) * 0.15;
                half3 color = (diffuse + through) * (1.0 - i.fold * 0.45) + sheen * light.color;
                return half4(MixFog(color, i.fogFactor), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "ShowcaseShadow.hlsl"
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = FlagPos(v.uv);
                o.positionCS = ShowcaseShadowPositionCS(TransformObjectToWorld(p), TransformObjectToWorldNormal(float3(0, 0, 1)));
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
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(FlagPos(v.uv)); return o; }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
