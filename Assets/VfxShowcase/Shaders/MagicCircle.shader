// Procedural magic circle for a ground quad (uv 0..1) - no textures.
// Everything is a polar signed-distance sketch: concentric rings, a band of runes (each
// angular cell picks strokes from a hash), a rotating hexagram made of segment distances,
// tick marks and small orbiting glyph dots. Bands counter-rotate, a pulse travels outward
// and _Intensity lets scripts flare it up. Additive, so it lights the floor in bloom.
// Technique family: summoning / casting circles, area-of-effect markers, rune traps.
Shader "VfxShowcase/MagicCircle"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (0.6, 1.4, 3, 1)
        [HDR] _AccentColor ("Accent Colour", Color) = (2.5, 1.6, 0.6, 1)
        _Intensity ("Intensity", Float) = 1
        _RotateSpeed ("Rotate Speed", Float) = 0.15
        _RuneCount ("Rune Count", Float) = 24
        _StarPoints ("Star Points", Float) = 6
        _LineWidth ("Line Width", Range(0.001, 0.02)) = 0.006
        _PulseSpeed ("Pulse Speed", Float) = 0.6
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "CircleForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "VfxCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _AccentColor;
                float _Intensity;
                float _RotateSpeed;
                float _RuneCount;
                float _StarPoints;
                float _LineWidth;
                float _PulseSpeed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float fogFactor : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float2 Rotate(float2 p, float a) { float s = sin(a), c = cos(a); return float2(c * p.x - s * p.y, s * p.x + c * p.y); }
            static float gAA;   // one pixel in circle units, computed once in uniform control flow
            float Line(float d, float w) { return saturate(1.0 - (d - w * 0.5) / gAA) + exp(-max(d, 0.0) * 45.0) * 0.18; }
            float Ring(float r, float radius, float w) { return Line(abs(r - radius), w); }

            // One rune in a cell, local coords c in [0,1]^2, picks strokes from hash bits.
            float Rune(float2 c, float id, float w)
            {
                float h = Hash11(id * 7.31 + 1.7);
                float h2 = Hash11(id * 3.17 + 9.2);
                float d = 1e3;
                d = min(d, SegmentDistance(c, float2(0.5, 0.12), float2(0.5, 0.88)));                       // spine
                if (h > 0.5) d = min(d, SegmentDistance(c, float2(0.5, 0.7), float2(0.2 + h2 * 0.1, 0.45)));
                if (frac(h * 4.0) > 0.5) d = min(d, SegmentDistance(c, float2(0.5, 0.45), float2(0.8, 0.25)));
                if (frac(h * 8.0) > 0.5) d = min(d, SegmentDistance(c, float2(0.25, 0.88), float2(0.75, 0.88)));
                if (frac(h * 16.0) > 0.6) d = min(d, abs(length(c - float2(0.5, 0.3)) - 0.14));
                if (frac(h2 * 4.0) > 0.5) d = min(d, SegmentDistance(c, float2(0.5, 0.6), float2(0.8, 0.75)));
                return Line(d * 0.15, w);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float r = length(p);
                if (r > 1.0) return 0;
                float t = _Time.y;
                float w = _LineWidth;
                gAA = max(fwidth(r) * 1.2, 1e-4);

                float a = 0.0;
                // Outer double ring + inner rings.
                a += Ring(r, 0.96, w * 1.6) + Ring(r, 0.93, w * 0.6);
                a += Ring(r, 0.74, w) + Ring(r, 0.60, w * 0.8) + Ring(r, 0.22, w);

                // Rune band between 0.76 and 0.91, rotating.
                float2 pr = Rotate(p, t * _RotateSpeed);
                float ang = atan2(pr.y, pr.x) / 6.2831853 + 0.5;
                float cellA = ang * _RuneCount;
                float id = floor(cellA);
                float2 cell = float2(frac(cellA), (r - 0.765) / 0.14);
                if (cell.y > 0.0 && cell.y < 1.0)
                    a += Rune(float2(cell.x * 1.0, cell.y), id, w) * 0.9;

                // Tick marks between 0.62 and 0.72, counter-rotating.
                float2 pt = Rotate(p, -t * _RotateSpeed * 1.7);
                float angT = atan2(pt.y, pt.x) / 6.2831853 + 0.5;
                float tick = abs(frac(angT * 72.0) - 0.5);
                a += step(0.62, r) * step(r, 0.72) * saturate(1.0 - (tick * 6.2831853 * r / 72.0 - w * 0.25) / gAA) * (0.5 + 0.5 * step(0.5, frac(angT * 9.0)));

                // Star polygon (hexagram for 6 points) inscribed in r = 0.6.
                float2 ps = Rotate(p, t * _RotateSpeed * 0.6);
                float dStar = 1e3;
                int n = (int)_StarPoints;
                [loop] for (int k = 0; k < 12; k++)
                {
                    if (k >= n) break;
                    float a0 = 6.2831853 * k / _StarPoints;
                    float a1 = 6.2831853 * (k + 2) / _StarPoints;
                    dStar = min(dStar, SegmentDistance(ps, float2(cos(a0), sin(a0)) * 0.6, float2(cos(a1), sin(a1)) * 0.6));
                }
                float star = Line(dStar, w);

                // Orbiting dots on the inner ring.
                float2 po = Rotate(p, -t * _RotateSpeed * 2.5);
                float angO = atan2(po.y, po.x) / 6.2831853 + 0.5;
                float dots = Line(length(float2((frac(angO * 8.0) - 0.5) * 6.2831853 * 0.4 / 8.0, r - 0.4)) - 0.02, w);

                // Outward pulse + faint fill.
                float pulse = exp(-abs(r - frac(t * _PulseSpeed) * 1.1) * 14.0) * 0.6;
                float fill = (0.05 + 0.05 * Fbm2D(pr * 4.0 + t * 0.2)) * smoothstep(0.98, 0.6, r);

                float3 col = _Color.rgb * (a + fill + pulse * (a + 0.2)) + _AccentColor.rgb * (star + dots);
                col *= _Intensity * smoothstep(1.0, 0.97, r);
                col = MixFogColor(col, float3(0, 0, 0), i.fogFactor);
                return half4(col, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
