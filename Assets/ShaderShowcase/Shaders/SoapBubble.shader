// Soap bubble: thin-film interference whose film thickness swirls and drains
// toward the bottom (gravity), angle-dependent colour bands, fresnel-weighted
// transparency, environment reflection, a sharp window highlight and a gently
// wobbling surface. Rendered two-sided so the inner wall shows through.
// Technique family: whimsical puzzle/platformer worlds, magic shields, underwater scenes.
Shader "ShaderShowcase/SoapBubble"
{
    Properties
    {
        _Thickness ("Film Thickness", Range(0.1, 3)) = 1.2
        _Swirl ("Swirl Strength", Range(0, 2)) = 0.9
        _Drain ("Gravity Drain", Range(0, 2)) = 0.8
        _FilmIntensity ("Film Colour Intensity", Range(0, 3)) = 1.3
        _BaseAlpha ("Base Alpha", Range(0, 1)) = 0.06
        _Wobble ("Surface Wobble", Range(0, 0.05)) = 0.012
        [HDR] _HighlightColor ("Highlight Color", Color) = (4, 4, 4, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Bubble"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Thickness;
                float _Swirl;
                float _Drain;
                float _FilmIntensity;
                float _BaseAlpha;
                float _Wobble;
                half4 _HighlightColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = v.positionOS.xyz;
                float t = _Time.y;
                float wob = sin(t * 3.1 + p.y * 9.0) * cos(t * 2.3 + p.x * 7.0) + sin(t * 4.7 + p.z * 11.0) * 0.5;
                p += v.normalOS * wob * _Wobble;
                VertexPositionInputs pos = GetVertexPositionInputs(p);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionOS = v.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                float3 N = normalize(i.normalWS) * (isFrontFace ? 1.0 : -1.0);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float NdotV = saturate(abs(dot(N, V)));

                // Film thickness: swirling flow + drainage (thin on top, thick at bottom).
                float t = _Time.y;
                float3 q = i.positionOS * 3.0;
                float swirl = Fbm3D(q + float3(0, t * 0.3, 0) + Fbm3D(q * 0.7 - t * 0.1) * 2.0);
                float drain = (0.5 - i.positionOS.y) * _Drain;
                float thickness = _Thickness * (0.6 + swirl * _Swirl + drain);

                // Interference: path difference grows as the view becomes grazing.
                float cosRefr = sqrt(saturate(1.0 - (1.0 - NdotV * NdotV) / (1.33 * 1.33)));
                float opd = thickness * cosRefr * 2.0;
                half3 film = 0.5 + 0.5 * cos(6.2831853 * (opd + float3(0.0, 0.33, 0.67)));
                film = lerp(half3(1, 1, 1), film, saturate(thickness * 1.5)); // very thin film -> black/clear

                float fresnel = 0.04 + 0.96 * pow(1.0 - NdotV, 4.0);
                float3 R = reflect(-V, N);
                half3 env = GlossyEnvironmentReflection(R, 0.0, 1.0) + 0.15;

                Light light = GetMainLight();
                float3 H = normalize(light.direction + V);
                float highlight = pow(saturate(dot(N, H)), 900.0);
                // Fake soft "window" reflection.
                float window = smoothstep(0.93, 0.95, dot(R, normalize(float3(0.4, 0.8, -0.3)))) * 0.6;

                half3 color = env * film * _FilmIntensity * (fresnel + 0.12);
                color += (_HighlightColor.rgb * highlight + window) * light.color;
                float alpha = saturate(_BaseAlpha + fresnel * 0.8 + highlight + window);
                float sideFade = isFrontFace ? 1.0 : 0.5;
                return half4(color * sideFade, alpha * sideFade);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
