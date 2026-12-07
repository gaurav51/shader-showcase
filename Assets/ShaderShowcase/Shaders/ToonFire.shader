// Stylised cel-shaded fire on a teardrop mesh. Scrolling 3D noise erodes the
// surface with alpha clipping (more at the tip) so tongues of flame break off;
// colour is quantised into hard bands (core / body / dark outline) from a value
// built from view-facing, height and noise. The vertex shader sways and licks the
// flame upward. Unlit HDR output so bloom gives it a glow.
// Technique family: stylised campfires, torches and spells in cartoon-styled games.
Shader "ShaderShowcase/ToonFire"
{
    Properties
    {
        [HDR] _CoreColor ("Core Color", Color) = (2.4, 2.0, 0.8, 1)
        [HDR] _MidColor ("Body Color", Color) = (2.2, 0.62, 0.08, 1)
        [HDR] _OuterColor ("Outline Color", Color) = (0.9, 0.1, 0.04, 1)
        _NoiseScale ("Noise Scale", Float) = 3.2
        _Speed ("Rise Speed", Float) = 1.6
        _Erosion ("Erosion", Range(0, 1)) = 0.5
        _OutlineBand ("Outline Band Width", Range(0, 0.2)) = 0.09
        _CoreThreshold ("Core Threshold", Range(0, 1.5)) = 1.15
        _Wobble ("Sway", Range(0, 0.5)) = 0.12
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "ToonFireForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _MidColor;
                half4 _OuterColor;
                float _NoiseScale;
                float _Speed;
                float _Erosion;
                float _OutlineBand;
                float _CoreThreshold;
                float _Wobble;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 local : TEXCOORD2;
                float h : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                float seed = Hash21(origin.xz) * 20.0;
                float h = v.uv.y;
                float t = _Time.y;

                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                // Sway grows toward the tip; a quick flicker stretches the flame.
                float sway = h * h * _Wobble;
                p.x += (sin(t * 3.1 + seed + h * 3.0) + 0.5 * sin(t * 7.3 + seed * 2.0)) * sway;
                p.z += (cos(t * 2.7 + seed * 1.3 + h * 2.5) + 0.5 * sin(t * 6.1 + seed)) * sway;
                p.y += h * h * 0.12 * sin(t * 9.0 + seed);

                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.local = p - origin + seed;
                o.h = h;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float facing = saturate(dot(N, V));

                // Noise rising through the flame (stretched vertically for licks).
                float3 np = i.local * _NoiseScale * float3(1.0, 0.55, 1.0) - float3(0, _Time.y * _Speed, 0);
                float n = Fbm3D(np);

                // Erode more toward the tip so the top breaks into tongues.
                float shape = n + 0.38 - i.h * 0.55 + facing * 0.12;
                float margin = shape - _Erosion;
                clip(margin);

                // Hard bands: thin dark outline at the eroded edge, then body, then core.
                float heat = facing * 0.75 + (1.0 - i.h) * 0.45 + (n - 0.5) * 0.8;
                half3 color = heat > _CoreThreshold ? _CoreColor.rgb : _MidColor.rgb;
                color = margin < _OutlineBand ? _OuterColor.rgb : color;

                color = MixFog(color, i.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
