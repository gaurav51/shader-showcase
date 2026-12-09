// Cherry-blossom petal for mesh particles (streams: Position, Normal, Color, UV, AgePercent,
// StableRandom.x). The petal outline is cut from the UV square: an egg shape with the classic
// notch at the tip, so a cheap cupped quad mesh reads as a real petal. Two-sided lighting with
// light transmission through the thin petal, a white-to-pink gradient from base to tip, fine veins
// and a per-particle tint shift. Alpha-tested, so thousands sort for free and cast no overdraw.
// Technique family: petals, leaves, feathers, confetti, paper scraps.
Shader "VfxShowcase/Petal"
{
    Properties
    {
        _BaseColor ("Base Colour", Color) = (1, 0.93, 0.95, 1)
        _TipColor ("Tip Colour", Color) = (0.95, 0.45, 0.62, 1)
        [HDR] _TransColor ("Transmission", Color) = (1.4, 0.55, 0.75, 1)
        [HDR] _Glow ("Self Glow", Color) = (0.12, 0.03, 0.06, 1)
        _Notch ("Tip Notch", Range(0, 0.4)) = 0.18
        _Veins ("Vein Strength", Range(0, 1)) = 0.25
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "PetalForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../../ShaderShowcase/Shaders/ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _TipColor;
                half4 _TransColor;
                half4 _Glow;
                float _Notch;
                float _Veins;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float4 uvAgeRand : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 uvAgeRand : TEXCOORD2;
                half4 color : COLOR;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                // Particle meshes arrive already in world space (object = identity).
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uvAgeRand = v.uvAgeRand;
                o.color = v.color;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float2 uv = i.uvAgeRand.xy;
                float x = uv.x * 2.0 - 1.0;                     // across
                float y = uv.y;                                  // base 0 .. tip 1
                // Egg outline: narrow at the base, widest past the middle, notched tip.
                float width = pow(saturate(sin(y * 3.14159 * 0.92 + 0.08)), 0.6) * lerp(0.35, 1.0, smoothstep(0.0, 0.55, y));
                float notch = _Notch * smoothstep(0.12, 0.0, abs(x)) * smoothstep(0.75, 1.0, y);
                clip(min(width - abs(x), (1.0 - notch) - y));
                clip(i.color.a - 0.02 - Hash21(uv * 97.0 + i.uvAgeRand.w) * (1.0 - i.color.a));

                float3 N = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float atten = light.shadowAttenuation;
                float ndl = saturate(dot(N, light.direction)) * 0.75 + 0.25;
                float trans = pow(saturate(dot(V, -light.direction)), 3.0) * 0.6 + saturate(dot(-N, light.direction)) * 0.5;

                float veins = pow(0.5 + 0.5 * cos(atan2(x, y + 0.15) * 22.0), 6.0) * _Veins * y;
                float3 albedo = lerp(_BaseColor.rgb, _TipColor.rgb, smoothstep(0.1, 1.0, y) * (0.7 + i.uvAgeRand.w * 0.5));
                albedo *= 1.0 - veins * 0.3;
                albedo *= i.color.rgb;

                float3 lit = albedo * (light.color * ndl * atten + SampleSH(N)) + _TransColor.rgb * albedo * trans * light.color * atten;
                #if defined(_ADDITIONAL_LIGHTS)
                {
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    uint count = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light l = GetAdditionalLight(lightIndex, i.positionWS);
                        float d = abs(dot(N, l.direction)) * 0.8 + 0.2;
                        lit += albedo * l.color * l.distanceAttenuation * d;
                    LIGHT_LOOP_END
                }
                #endif
                lit += _Glow.rgb * albedo;
                lit = MixFog(lit, i.fogFactor);
                return half4(lit, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
