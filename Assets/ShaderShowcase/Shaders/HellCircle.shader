// Infernal summoning circle drawn entirely in the fragment shader on a flat quad.
// Polar coordinates give concentric rings; a band of procedural runes (each glyph
// picks strokes on a 3x3 lattice from hash bits) rotates one way while a seven-point
// star polygon turns the other. Lines get a hot core plus exponential glow and pulse
// like a heartbeat. Additive, so it sits on any ground.
// Technique family: ritual circles, spell decals and boss-arena markings.
Shader "ShaderShowcase/HellCircle"
{
    Properties
    {
        [HDR] _GlowColor ("Glow Color", Color) = (4.0, 0.55, 0.08, 1)
        [HDR] _CoreColor ("Core Color", Color) = (5.0, 2.6, 0.9, 1)
        _RuneCount ("Runes in Ring", Float) = 22
        _Spin ("Spin Speed", Float) = 0.18
        _LineWidth ("Line Width", Range(0.002, 0.03)) = 0.008
        _Pulse ("Pulse Amount", Range(0, 1)) = 0.45
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _GlowColor;
                half4 _CoreColor;
                float _RuneCount;
                float _Spin;
                float _LineWidth;
                float _Pulse;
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

            float SegDist(float2 p, float2 a, float2 b)
            {
                float2 pa = p - a, ba = b - a;
                float h = saturate(dot(pa, ba) / dot(ba, ba));
                return length(pa - ba * h);
            }

            float2 Rotate(float2 p, float a)
            {
                float s = sin(a), c = cos(a);
                return float2(c * p.x - s * p.y, s * p.x + c * p.y);
            }

            // Distance to a procedural glyph inside a unit cell.
            float Glyph(float2 g, float id)
            {
                float d = 1e3;
                // 12 possible strokes on a 3x3 lattice (6 horizontal, 6 vertical) + 2 diagonals.
                [unroll] for (int k = 0; k < 14; k++)
                {
                    float on = step(0.52, Hash11(id * 13.7 + k * 3.1));
                    float2 a, b;
                    if (k < 6)       { float row = floor(k / 2.0) * 0.5; float col = fmod(k, 2.0) * 0.5; a = float2(col, row); b = float2(col + 0.5, row); }
                    else if (k < 12) { int j = k - 6; float col = floor(j / 2.0) * 0.5; float row = fmod(j, 2.0) * 0.5; a = float2(col, row); b = float2(col, row + 0.5); }
                    else if (k == 12){ a = float2(0, 0); b = float2(1, 1); }
                    else             { a = float2(1, 0); b = float2(0, 1); }
                    float sd = SegDist(g, a, b);
                    d = on > 0.5 ? min(d, sd) : d;
                }
                return d;
            }

            float Line(float d, float w) { return 1.0 - smoothstep(w * 0.5, w, d); }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = (i.uv - 0.5) * 2.0;
                float r = length(p);
                float t = _Time.y;
                float w = _LineWidth;
                float core = 0, dist = 1e3;

                // Concentric rings.
                float rings = min(min(abs(r - 0.95), abs(r - 0.9)), min(abs(r - 0.66), abs(r - 0.62)));
                rings = min(rings, abs(r - 0.18));
                dist = min(dist, rings);

                // Rotating rune band between the two outer rings.
                float2 pr = Rotate(p, t * _Spin);
                float ang = atan2(pr.y, pr.x) / 6.2831853 + 0.5;
                float cellId = floor(ang * _RuneCount);
                float2 g;
                g.x = frac(ang * _RuneCount);
                g.y = (r - 0.68) / 0.2;
                g = (g - 0.5) * float2(1.25, 1.25) + 0.5; // padding inside the cell
                float rune = Glyph(saturate(g), cellId) * 0.2;
                float inBand = step(0.0, g.y) * step(g.y, 1.0) * step(0.0, g.x) * step(g.x, 1.0);
                dist = min(dist, inBand > 0.5 ? rune : 1e3);

                // Seven-point star polygon {7/3}, counter-rotating.
                float2 ps = Rotate(p, -t * _Spin * 0.6);
                [unroll] for (int k = 0; k < 7; k++)
                {
                    float a0 = 6.2831853 * k / 7.0 + 1.5708;
                    float a1 = 6.2831853 * fmod(k + 3.0, 7.0) / 7.0 + 1.5708;
                    dist = min(dist, SegDist(ps, float2(cos(a0), sin(a0)) * 0.62, float2(cos(a1), sin(a1)) * 0.62));
                }
                // Dots around the inner ring.
                float2 pd = Rotate(p, t * _Spin * 2.0);
                float da = atan2(pd.y, pd.x);
                float dotCell = (frac(da / 6.2831853 * 12.0) - 0.5) * 6.2831853 / 12.0 * 0.28;
                dist = min(dist, length(float2(dotCell, r - 0.28)) - 0.012);

                core = Line(dist, w);
                float glow = exp(-max(dist, 0.0) * 28.0) * 0.6 + exp(-max(dist, 0.0) * 6.0) * 0.12;

                // Heartbeat pulse travelling outward.
                float beat = pow(0.5 + 0.5 * sin(t * 2.4), 6.0);
                float wave = exp(-abs(r - frac(t * 0.35) * 1.1) * 12.0);
                float pulse = 1.0 + _Pulse * (beat + wave);

                // Flickering embers inside the circle.
                float flick = 0.85 + 0.15 * ValueNoise2D(float2(t * 6.0, r * 4.0));

                half3 color = (_GlowColor.rgb * glow + _CoreColor.rgb * core) * pulse * flick;
                color *= smoothstep(1.0, 0.96, r); // nothing outside the disc
                color = MixFogColor(color, half3(0, 0, 0), i.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
