Shader "Vertigo/Glow"
{
    // Every flat light in the scene, drawn from distance fields.
    Properties
    {
        [HDR] _Color ("Color", Color) = (1, 1, 1, 1)
        [Enum(Hook, 0, Pad, 1, Beam, 2, Blob, 3, Line, 4)] _Shape ("Shape", Float) = 0
        _Heat ("Heat", Range(0, 1)) = 0
        _Lit ("Lit", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "VertigoCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Shape, _Heat, _Lit;
            CBUFFER_END
            struct Varyings { float4 posCS : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            Varyings Vert(float4 posOS : POSITION, float2 uv : TEXCOORD0, float4 color : COLOR)
            {
                Varyings o;
                o.posCS = TransformObjectToHClip(posOS.xyz);
                o.uv = uv;
                o.color = color;
                return o;
            }

            float Band(float d, float w) { float f = fwidth(d) + 1e-4; return saturate(0.5 - (abs(d) - w) / f); }

            float4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float r = length(p), ang = atan2(p.y, p.x);
                if (_Shape < 0.5)           // grapple point: three arcs around a ring
                {
                    float arcs = step(0.28, abs(frac(ang * 3.0 / TWO_PI) - 0.5) * 2.0);
                    float k = Band(r - 0.86, 0.045 + 0.02 * _Heat) * arcs + Band(r - 0.62, 0.02);
                    float halo = exp(-abs(r - 0.74) * 9.0) * (0.22 + 0.5 * _Heat) * saturate((1.0 - r) * 8.0);
                    float3 c = lerp(_Color.rgb, float3(3.6, 3.2, 1.6), _Heat * 0.75);
                    return float4(c * (k * (1.0 + _Heat) + halo), k * 0.9);
                }
                if (_Shape < 1.5)           // checkpoint pad
                {
                    float sweep = frac(ang / TWO_PI * 2.0 - _Time.y * 0.25);
                    float k = Band(r - 0.90, 0.018) + Band(r - 0.80, 0.007) + Band(r - frac(_Time.y * 0.5) * 0.85, 0.006) * _Lit * (1.0 - frac(_Time.y * 0.5));
                    float fill = smoothstep(0.35, 0.9, r) * step(r, 0.9) * (0.10 + 0.25 * sweep * sweep) * _Lit;
                    float3 c = lerp(float3(0.20, 0.24, 0.36), _Color.rgb, _Lit);
                    float a = saturate(k * 0.85 + fill * 0.5);
                    return float4(c * (k * 0.85 + fill), a);
                }
                if (_Shape < 2.5)           // finish beam
                {
                    float up = i.uv.y, x = abs(p.x);
                    float a = exp(-x * x * 9.0) * pow(1.0 - up, 1.6) * smoothstep(0.0, 0.02, up) * smoothstep(1.0, 0.8, x);
                    a *= 0.12 + 0.88 * smoothstep(12.0, 60.0, distance(GetAbsolutePositionWS(unity_ObjectToWorld._m03_m13_m23), _WorldSpaceCameraPos));   // a landmark from afar, a glow up close
                    a *= 0.75 + 0.35 * Noise(float2(p.x * 5.0, up * 30.0 - _Time.y * 1.5));
                    return float4(_Color.rgb * a, 0.0);
                }
                if (_Shape < 3.5)           // landing marker: a soft shadow with a thin ring
                {
                    float a = (smoothstep(1.0, 0.1, r) * 0.42 + Band(r - 0.9, 0.03) * 0.35) * _Heat;
                    return float4(_Color.rgb * a, a);
                }
                return float4(_Color.rgb * i.color.rgb * i.color.a, i.color.a * _Color.a) * smoothstep(1.0, 0.6, abs(p.y));    // rope and trails
            }
            ENDHLSL
        }
    }
}
