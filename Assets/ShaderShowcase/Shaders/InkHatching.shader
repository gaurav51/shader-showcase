// Pen-and-ink cross-hatching. Lighting (with shadows) is turned into a tonal value,
// then up to four layers of hatch lines at different angles fade in as the tone
// darkens, each line thickening smoothly so there's no banding. Lines are drawn in
// screen space with a slight hand-drawn wobble and anti-aliased with fwidth. Paper
// grain, a faint watercolour wash and a jittery inverted-hull ink outline finish it.
// Technique family: sketchbook, comic-book and engraved looks in stylised indie games.
Shader "ShaderShowcase/InkHatching"
{
    Properties
    {
        _PaperColor ("Paper Color", Color) = (0.96, 0.93, 0.86, 1)
        _InkColor ("Ink Color", Color) = (0.12, 0.1, 0.16, 1)
        _WashColor ("Watercolour Wash", Color) = (0.55, 0.7, 0.95, 1)
        _WashAmount ("Wash Amount", Range(0, 1)) = 0.35
        _LineSpacing ("Line Spacing (pixels at 1080p)", Float) = 7
        _Wobble ("Hand Wobble", Range(0, 1)) = 0.35
        _OutlineWidth ("Outline Width", Range(0, 3)) = 1.2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "ShowcaseNoise.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _PaperColor;
            half4 _InkColor;
            half4 _WashColor;
            float _WashAmount;
            float _LineSpacing;
            float _Wobble;
            float _OutlineWidth;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "HatchForward"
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

            // One layer of hatching: returns ink coverage 0..1 for the given darkness.
            float Hatch(float2 px, float angle, float darkness, float wobbleSeed)
            {
                float2 dir = float2(cos(angle), sin(angle));
                float2 perp = float2(-dir.y, dir.x);
                float along = dot(px, dir);
                float c = dot(px, perp) / _LineSpacing;
                // Hand wobble: lines drift slightly along their length.
                c += (ValueNoise2D(float2(along * 0.02, floor(c) * 0.7 + wobbleSeed)) - 0.5) * _Wobble;
                float d = abs(frac(c) - 0.5);          // 0 on a line, 0.5 between lines
                float width = saturate(darkness) * 0.32; // thicker lines for darker tone
                float aa = fwidth(c) * 0.75;
                // Lines break up a little, like a pen lifting.
                float gap = step(0.08, ValueNoise2D(float2(along * 0.05, floor(c) * 1.3 + wobbleSeed)));
                float coverage = 1.0 - smoothstep(width - aa, width + aa, d);
                return coverage * gap * saturate(darkness * 4.0);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float NdotL = dot(N, light.direction);
                float tone = saturate(NdotL * 0.5 + 0.5) * lerp(0.35, 1.0, light.shadowAttenuation);
                tone = saturate(tone * 1.1 + Luminance(SampleSH(N)) * 0.2);

                // Screen-space pixels normalised to 1080p so density is resolution independent.
                float2 px = i.positionCS.xy * (1080.0 / _ScreenParams.y);

                float ink = 0;
                ink = max(ink, Hatch(px, 0.785, (0.85 - tone) / 0.85, 1.0));
                ink = max(ink, Hatch(px, -0.785, (0.6 - tone) / 0.6, 7.0));
                ink = max(ink, Hatch(px, 0.0, (0.38 - tone) / 0.38, 13.0));
                ink = max(ink, Hatch(px * 1.6, 1.25, (0.2 - tone) / 0.2, 19.0));

                // Paper grain and a faint watercolour wash on the lit side.
                float grain = ValueNoise2D(px * 0.6) * 0.06 + ValueNoise2D(px * 0.05) * 0.05;
                half3 paper = _PaperColor.rgb * (0.97 - grain);
                paper = lerp(paper, paper * _WashColor.rgb, _WashAmount * smoothstep(0.2, 0.9, tone));

                // Leave the specular highlight as bare paper.
                float3 H = normalize(light.direction + V);
                float spec = step(0.97, saturate(dot(N, H))) * light.shadowAttenuation;
                ink *= 1.0 - spec;

                half3 color = lerp(paper, _InkColor.rgb, ink);
                color = MixFog(color, i.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        // Jittery ink outline (inverted hull) whose width wavers like a pen stroke.
        Pass
        {
            Name "InkOutline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float fogFactor : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float4 positionCS = TransformObjectToHClip(v.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
                float2 normalCS = mul((float3x3)UNITY_MATRIX_VP, normalWS).xy;
                normalCS /= max(length(normalCS), 1e-4);
                normalCS.x *= _ScreenParams.y / _ScreenParams.x;
                float waver = 0.55 + 0.9 * ValueNoise3D(v.positionOS.xyz * 6.0 + floor(_Time.y * 4.0) * 3.1);
                positionCS.xy += normalCS * _OutlineWidth * 0.005 * waver * positionCS.w;
                o.positionCS = positionCS;
                o.fogFactor = ComputeFogFactor(positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                return half4(MixFog(_InkColor.rgb, i.fogFactor), 1);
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
