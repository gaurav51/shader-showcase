// Aurora curtain on a ribbon mesh (uv.x along the curtain, uv.y up). The vertex shader folds the
// ribbon along its normal with travelling waves so the curtain ripples like the real thing. The
// fragment builds vertical rays from stretched noise that drift sideways, a sharp bright lower
// edge with an exponential fade upward, oxygen-green at the hem rising into nitrogen magenta,
// and soft fades at the ends. Additive and two-sided.
// Technique family: auroras, light curtains, ghostly veils, energy walls, waterfall spray sheets.
Shader "VfxShowcase/AuroraCurtain"
{
    Properties
    {
        [HDR] _LowColor ("Hem Colour", Color) = (0.2, 2.6, 0.9, 1)
        [HDR] _MidColor ("Mid Colour", Color) = (0.1, 1.2, 1.1, 1)
        [HDR] _HighColor ("Top Colour", Color) = (1.4, 0.25, 1.6, 1)
        _Intensity ("Intensity", Float) = 1
        _RayScale ("Ray Scale", Float) = 60
        _RayDrift ("Ray Drift Speed", Float) = 0.05
        _FoldAmp ("Fold Amplitude", Float) = 0.6
        _FoldFreq ("Fold Frequency", Float) = 3
        _FoldSpeed ("Fold Speed", Float) = 0.35
        _HemSharpness ("Hem Sharpness", Float) = 14
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "AuroraForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../ShaderShowcase/Shaders/ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _LowColor;
                half4 _MidColor;
                half4 _HighColor;
                float _Intensity;
                float _RayScale;
                float _RayDrift;
                float _FoldAmp;
                float _FoldFreq;
                float _FoldSpeed;
                float _HemSharpness;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float t = _Time.y * _FoldSpeed;
                float x = v.uv.x;
                float fold = sin(x * _FoldFreq * 6.2831 + t * 2.0) * 0.6
                           + sin(x * _FoldFreq * 2.7 * 6.2831 - t * 1.3 + 1.7) * 0.3
                           + (ValueNoise2D(float2(x * 8.0, t)) - 0.5) * 0.6;
                // Upper curtain sways more than the hem.
                float3 p = v.positionOS.xyz + v.normalOS * fold * _FoldAmp * (0.6 + v.uv.y * 0.6);
                VertexPositionInputs pi = GetVertexPositionInputs(p);
                o.positionCS = pi.positionCS;
                o.positionWS = pi.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.fogFactor = ComputeFogFactor(pi.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float x = i.uv.x;
                float y = i.uv.y;

                // Vertical rays: noise stretched along y, drifting along the curtain.
                float rx = x * _RayScale + t * _RayDrift * _RayScale;
                float rays = ValueNoise2D(float2(rx, y * 1.5 - t * 0.2));
                rays = rays * 0.6 + ValueNoise2D(float2(rx * 2.7 + 13.0, y * 0.8)) * 0.4;
                rays = pow(saturate(rays), 2.2) * 2.2;
                float bands = 0.6 + 0.4 * Fbm2D(float2(x * 4.0 - t * 0.03, t * 0.05));

                // Hem: bright sharp lower edge whose height wanders along the curtain.
                float hemY = 0.05 + 0.12 * Fbm2D(float2(x * 3.0, t * 0.07));
                float above = y - hemY;
                float body = above < 0.0 ? exp(above * 60.0) : exp(-above * 2.2);
                float hem = exp(-abs(above) * _HemSharpness);

                float3 col = lerp(_LowColor.rgb, _MidColor.rgb, smoothstep(0.0, 0.45, above));
                col = lerp(col, _HighColor.rgb, smoothstep(0.35, 0.95, y));
                col = col * body * rays * bands + _LowColor.rgb * hem * 0.8 * (0.6 + rays * 0.4);

                float ends = smoothstep(0.0, 0.12, x) * smoothstep(1.0, 0.88, x);
                float top = smoothstep(1.0, 0.7, y);
                col *= ends * top * _Intensity;
                col = MixFogColor(col, float3(0, 0, 0), i.fogFactor);
                return half4(col, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
