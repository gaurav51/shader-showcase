// Summoning sigil. Concentric rings rotate in opposite directions, tick marks and hashed rune
// tablets ride the outer ring, and two triangles chase each other into a hexagram. A beam tracks
// the pointer; a click flashes the circle and sends a ring racing outward.
Shader "Shader2D/Arcane Sigil"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        [HDR] _RingColor ("Rings", Color) = (0.35, 1.15, 1.9, 1)
        [HDR] _RuneColor ("Runes", Color) = (1.55, 1.05, 0.35, 1)
        [HDR] _StarColor ("Star", Color) = (0.85, 0.4, 2.1, 1)
        _Spin ("Spin Speed", Float) = 0.35
        _Background ("Background", Color) = (0.025, 0.015, 0.055, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert2D
            #pragma fragment frag
            #include "Shader2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                SHADER2D_POINTER_PROPS
                half4 _RingColor;
                half4 _RuneColor;
                half4 _StarColor;
                float _Spin;
                half4 _Background;
            CBUFFER_END

            float TickRing(float r, float ang, float radius, float count)
            {
                float f = frac(ang / TAU * count);
                float tang = min(f, 1.0 - f) * (TAU / count) * radius;
                float radial = abs(r - radius);
                float d = length(float2(tang, max(radial - 0.012, 0.0)));
                return FillAA(d - 0.0035);
            }

            float TriStroke(float2 p, float radius, float rot)
            {
                float d = 8.0;
                [unroll] for (int k = 0; k < 3; k++)
                {
                    float a0 = rot + k * TAU / 3.0;
                    float a1 = a0 + TAU / 3.0;
                    d = min(d, SdSegment(p, radius * float2(cos(a0), sin(a0)), radius * float2(cos(a1), sin(a1))));
                }
                return StrokeAA(d, 0.0032);
            }

            // A tiny tablet of bars and a dot. q is in glyph space, roughly -1..1.
            float Glyph(float2 q, float id)
            {
                float tab = FillAA(SdRoundBox(q, float2(0.46, 0.62), 0.16));
                float h1 = Hash11(id);
                float h2 = Hash11(id + 1.7);
                float h3 = Hash11(id + 4.1);
                float g = FillAA(SdBox(q, float2(0.09, 0.55)));
                g = max(g, FillAA(SdBox(q - float2(0.02, lerp(-0.22, 0.22, h1)), float2(0.36, 0.075))));
                g = max(g, FillAA(SdBox(q - float2(lerp(-0.12, 0.12, h2), lerp(-0.38, 0.38, h3)), float2(0.22, 0.065))) * step(0.35, h2));
                g = max(g, FillAA(SdCircle(q - float2(lerp(-0.16, 0.18, h3), 0.36), 0.09)));
                return g * tab;
            }

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 p = i.uv - 0.5;
                float t = _Time.y * _Spin;
                float r = length(p);
                float ang = atan2(p.y, p.x);
                float flash = exp(-max(_Click.z, 0.0) * 5.0) * step(0.5, _Click.w);

                float3 col = _Background.rgb;
                // Soft ground glow under the circle.
                col += _RingColor.rgb * exp(-pow(r * 2.3, 2.0)) * 0.08;

                float rings = 0;
                rings += StrokeAA(r - 0.42, 0.0035);
                rings += StrokeAA(r - 0.36, 0.0022);
                rings += StrokeAA(r - 0.2, 0.0025);
                rings += TickRing(r, ang + t, 0.39, 48.0);
                rings += TickRing(r, ang - t * 1.4, 0.23, 24.0);
                // Dashed outer ring: knock out every other tick's neighbour.
                float dash = step(0.5, frac((ang - t * 0.8) / TAU * 18.0));
                rings += StrokeAA(r - 0.445, 0.002) * dash;

                float runes = 0;
                float generation = floor(_Time.y * 0.18);
                [unroll] for (int n = 0; n < 8; n++)
                {
                    float a = t * 0.85 + (n + 0.5) * TAU / 8.0;
                    float2 c = float2(cos(a), sin(a)) * 0.33;
                    float2 q = mul(Rot2(-a), p - c);
                    q = float2(q.y, -q.x) / 0.038; // local +y points outward
                    runes = max(runes, Glyph(q, n + generation * 8.0));
                }

                float star = max(TriStroke(p, 0.145, t * 1.6), TriStroke(p, 0.145, -t * 1.6 + 0.15));

                float2 idle = float2(cos(_Time.y * 0.8), sin(_Time.y * 0.8)) * 0.1;
                float2 aim = lerp(idle, clamp(_Pointer.xy - 0.5, -0.42, 0.42), _Pointer.z);
                float beam = StrokeAA(SdSegment(p, float2(0, 0), aim), 0.003);
                float beamGlow = exp(-pow(SdSegment(p, float2(0, 0), aim) * 28.0, 2.0));

                // Motes on the inner ring.
                float motes = 0;
                [unroll] for (int m = 0; m < 5; m++)
                {
                    float a = -t * 2.0 + m * TAU / 5.0;
                    float2 c = 0.2 * float2(cos(a), sin(a));
                    motes += exp(-length(p - c) * 90.0);
                }

                float core = exp(-r * 16.0);
                float coreRing = StrokeAA(r - 0.045, 0.003);

                float ringAmt = saturate(rings);
                col += _RingColor.rgb * ringAmt * (0.85 + flash * 1.4);
                col += _RuneColor.rgb * runes * (0.95 + flash);
                col += _StarColor.rgb * star * (0.9 + 0.4 * sin(_Time.y * 3.0) + flash);
                col += _RingColor.rgb * (beam * 1.3 + beamGlow * 0.35) * lerp(0.45, 1.0, _Pointer.z);
                col += lerp(_RingColor.rgb, _RuneColor.rgb, 0.5) * motes * 1.4;
                col += float3(2.2, 2.5, 2.8) * core;
                col += _RingColor.rgb * coreRing;
                col += _RuneColor.rgb * ClickRing(i.uv, _Click, 0.7, 0.018, 0.8) * 1.5;

                // Dust.
                float2 g = i.uv * 18.0;
                float2 id = floor(g);
                float2 f = frac(g) - 0.5;
                float h = Hash21(id);
                col += float3(0.5, 0.6, 0.9) * exp(-dot(f, f) * 40.0) * step(0.93, h) * 0.4;

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
