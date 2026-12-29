// The sea of Deep.compute. In order: the floor and the surface, kelp, the shoal, the hunters, then the
// water itself, which dims and tints everything by distance and carries the shafts of sunlight.
Shader "SimShowcase/Deep"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "SimCommon.hlsl"
        #include "DeepCommon.hlsl"

        float3 _EyeO, _EyeX, _EyeY, _EyeZ;       // camera in cells; X and Y reach the picture's edge
        float4x4 _ViewProj;                      // from cells

        struct Full { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

        Full FullVert(uint id : SV_VertexID)
        {
            Full o;
            o.positionCS = GetFullScreenTriangleVertexPosition(id);
            o.uv = GetFullScreenTriangleTexCoord(id);
            return o;
        }

        float3 Ray(float2 uv) { float2 s = uv * 2.0 - 1.0; return normalize(_EyeZ + _EyeX * s.x + _EyeY * s.y); }

        float3 SunCol() { return lerp(float3(0.10, 0.20, 0.34), float3(2.3, 2.35, 2.0), _Day); }

        // light from everywhere, bluer and dimmer with depth
        float3 Around(float3 p, float3 n)
        {
            float down = saturate((SURFACE_Y - p.y) / SURFACE_Y);
            float3 c = lerp(float3(0.34, 0.72, 0.86), float3(0.12, 0.32, 0.46), down) * lerp(0.13, 1.0, _Day);
            return c * (0.62 + 0.38 * n.y);
        }

        float3 Hue(float h)
        {
            float3 c = saturate(abs(frac(h + float3(0.0, 0.6667, 0.3333)) * 6.0 - 3.0) - 1.0);
            return lerp(1.0, c * c * (3.0 - 2.0 * c), 0.8);
        }
        ENDHLSL

        // 0: sea floor and surface. Alpha holds the distance, for the water pass.
        Pass
        {
            ZWrite On
            ZTest Always

            HLSLPROGRAM
            #pragma vertex FullVert
            #pragma fragment frag

            struct Out { half4 col : SV_Target; float depth : SV_Depth; };

            Out frag(Full i)
            {
                float3 rd = Ray(i.uv), ro = _EyeO;
                ro.y = max(ro.y, BedAt(ro.xz).x + 0.8);
                float t = 0.0, last = 0.0;
                bool hit = false;
                float3 h = 0.0;
                if (rd.y < 0.25)
                {
                    t = rd.y < 0.0 ? max(0.0, (ro.y - 30.0) / -rd.y) : 0.0;
                    last = t;
                    [loop] for (int k = 0; k < 120; k++)
                    {
                        float3 p = ro + rd * t;
                        h = BedAt(p.xz);
                        float gap = p.y - h.x;
                        if (gap < 0.0) { hit = true; break; }
                        if (t > 260.0 || (rd.y > 0.0 && p.y > 30.0)) break;
                        last = t;
                        t += max(gap * 0.5, 0.12 + t * 0.004);
                    }
                }
                Out o;
                if (hit)
                {
                    float u = last, v = t;
                    [unroll] for (int j = 0; j < 6; j++) { float m = 0.5 * (u + v); float3 z = ro + rd * m; if (z.y < BedAt(z.xz).x) v = m; else u = m; }
                    t = v;
                    float3 p = ro + rd * t;
                    h = BedAt(p.xz);
                    const float e = 0.45;
                    float3 n = normalize(float3(BedAt(p.xz - float2(e, 0)).x - BedAt(p.xz + float2(e, 0)).x, 2.0 * e, BedAt(p.xz - float2(0, e)).x - BedAt(p.xz + float2(0, e)).x));
                    float grain = _Bed.SampleLevel(sampler_LinearRepeat, p.xz / 71.0, 0).w, small = _Bed.SampleLevel(sampler_LinearRepeat, p.zx / 23.0, 0).w;
                    float3 sand = lerp(float3(0.62, 0.55, 0.42), float3(0.80, 0.73, 0.58), grain);
                    float3 rock = lerp(float3(0.13, 0.13, 0.14), float3(0.30, 0.27, 0.24), grain);
                    float grown = smoothstep(0.45, 0.62, small * 0.6 + h.z * 0.5) * smoothstep(0.1, 0.7, n.y);
                    float3 coral = Hue(0.82 + 0.27 * frac(h.z * 3.0 + grain * 0.2)) * lerp(0.30, 1.0, small);           // violet through rose to amber
                    rock = lerp(rock, coral, grown * 0.85);
                    float3 c = lerp(sand, rock, smoothstep(0.15, 0.4, h.y));
                    c *= SunCol() * Sunbeam(p, true) * saturate(dot(n, _Sun)) * 1.25 + Around(p, n);
                    c += coral * grown * smoothstep(0.3, 0.6, h.y) * (1.0 - _Day) * 0.55 * (0.6 + 0.4 * sin(_T * 0.8 + h.z * 40.0));   // the reef glows at night
                    o.col = half4(c, t);
                    float4 clip = mul(_ViewProj, float4(p, 1.0));
                    o.depth = clip.z / clip.w;
                    return o;
                }

                // looking up: the sky squeezed into a bright round window, silver mirror around it
                float3 c = 0.0;
                t = 400.0;
                if (rd.y > 0.02 && ro.y < SURFACE_Y)
                {
                    t = min((SURFACE_Y - ro.y) / rd.y, 400.0);
                    float2 q = (ro + rd * t).xz;
                    float w = _Ripple.SampleLevel(sampler_LinearRepeat, q / 40.0, 0).r + 0.5 * _Ripple.SampleLevel(sampler_LinearRepeat, q / 15.0 + 0.3, 0).r;
                    float inside = smoothstep(0.60, 0.74, rd.y + (w - 0.5) * 0.10);
                    float sun = pow(saturate(dot(rd, _Sun) + (w - 0.5) * 0.02), 90.0);
                    c = lerp(float3(0.05, 0.22, 0.32), float3(0.55, 0.95, 1.05), inside) * (0.55 + 0.6 * w) * lerp(0.10, 1.0, _Day) + SunCol() * sun * 9.0;
                }
                o.col = half4(c, t);
                #if UNITY_REVERSED_Z
                o.depth = 0.0;
                #else
                o.depth = 1.0;
                #endif
                return o;
            }
            ENDHLSL
        }

        // 1: kelp. Each strand is a ribbon that leans with the swell; leaves are cut from it.
        Pass
        {
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 pos : TEXCOORD1; float3 n : TEXCOORD2; float tall : TEXCOORD3; };

            Varyings vert(uint v : SV_VertexID, uint id : SV_InstanceID)
            {
                float4 h = Hash4(id * 7u + 3u), g = Hash4((id / 26u) * 13u + 101u);
                float turn = g.x * TAU, far = 34.0 + 62.0 * sqrt(g.y);
                float2 root = 64.0 + far * float2(cos(turn), sin(turn)) + (h.xy - 0.5) * 17.0;
                float3 bed = BedAt(root);
                float open = smoothstep(38.0, 52.0, length(root - _EyeO.xz));       // none in front of the lens
                float tall = (14.0 + 24.0 * h.z) * (0.6 + 0.6 * g.z);
                tall = min(tall, SURFACE_Y - 2.0 - bed.x);
                uint step = v / 6u, corner = v % 6u;
                float s = (step + (corner == 2u || corner == 4u || corner == 5u ? 1.0 : 0.0)) / 24.0;
                float side = corner == 1u || corner == 3u || corner == 4u ? 1.0 : -1.0;
                float y = s * tall;
                float2 lean = float2(sin(_T * 0.6 + root.x * 0.09 + y * 0.10), cos(_T * 0.47 + root.y * 0.08 + y * 0.12)) * (y * 0.10 + y * y * 0.0035);
                float3 p = float3(root.x + lean.x, bed.x - 0.3 + y, root.y + lean.y);
                float yaw = h.w * TAU + y * 0.16 + 0.3 * sin(_T * 0.5 + h.x * 9.0);
                float3 across = float3(cos(yaw), 0.0, sin(yaw));
                Varyings o;
                o.pos = p + across * side * 1.5 * open;
                o.positionCS = mul(_ViewProj, float4(o.pos, 1.0));
                o.uv = float2(side, y);
                o.n = float3(-across.z, 0.15, across.x);
                o.tall = tall;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float beat = frac((i.uv.y - abs(i.uv.x) * 1.5) * 0.42 + (i.uv.x > 0.0 ? 0.5 : 0.0));
                float x = abs(i.uv.x), leaf = 0.92 * sqrt(saturate(beat * 2.0)) * saturate((1.0 - beat) * 1.25) * saturate((i.tall - i.uv.y) * 0.4 + 0.25);
                clip(max(leaf, 0.07) - x);
                float3 n = normalize(i.n), v = normalize(i.pos - _EyeO);
                if (dot(n, v) > 0.0) n = -n;
                float3 c = lerp(float3(0.17, 0.16, 0.025), float3(0.36, 0.40, 0.06), saturate(i.uv.y / i.tall)) * (0.75 + 0.25 * smoothstep(0.0, 0.15, x));
                float sun = Sunbeam(i.pos, false);
                float3 lit = SunCol() * sun * (0.35 + 0.65 * abs(dot(n, _Sun)) + 0.9 * pow(saturate(dot(v, _Sun)), 3.0)) + Around(i.pos, n);
                return half4(c * lit, length(i.pos - _EyeO));
            }
            ENDHLSL
        }

        // 2: the shoal, 3: the hunters. One body, stretched and coloured to suit.
        HLSLINCLUDE
        StructuredBuffer<float4> _Body;          // xyz on a fish one unit long facing +x, w = fin
        StructuredBuffer<Fish> _Fishes;
        StructuredBuffer<Beast> _Beasts;

        struct Swimmer
        {
            float4 positionCS : SV_POSITION;
            float3 pos : TEXCOORD0;
            float3 n : TEXCOORD1;
            float3 local : TEXCOORD2;
            nointerpolation float4 kind : TEXCOORD3;     // shoal or beast, glow, chance, fin
            nointerpolation float3 up : TEXCOORD4;
        };

        Swimmer Pose(float3 q, float3 n, float fin, float3 at, float3 v, float beat, float size, float sway, float4 kind)
        {
            float3 f = normalize(v + float3(1e-4, 0, 0));
            float3 r = normalize(cross(float3(0, 1, 0), f)), u = cross(f, r);
            float back = 0.5 - q.x;
            float bend = sin(beat - back * 4.2) * sway * (0.12 + back * back);
            float lean = cos(beat - back * 4.2) * sway * 2.2 * back;
            q.z += bend;
            n = normalize(n + float3(n.z * lean, 0, 0));
            Swimmer o;
            o.pos = at + (f * q.x + u * q.y + r * q.z) * size;
            o.n = f * n.x + u * n.y + r * n.z;
            o.positionCS = mul(_ViewProj, float4(o.pos, 1.0));
            o.local = q;
            o.kind = kind;
            o.up = u;
            return o;
        }
        ENDHLSL

        Pass
        {
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            Swimmer vert(uint v : SV_VertexID, uint id : SV_InstanceID)
            {
                Fish f = _Fishes[id];
                float4 b = _Body[v * 2], h = Hash4(id * 11u + 5u);
                float s = floor(f.speed.w);
                float3 shape = s < 0.5 ? float3(1.0, 0.86, 0.75) : s < 1.5 ? float3(0.9, 1.5, 0.62) : s < 2.5 ? float3(0.95, 1.65, 0.55) : s < 3.5 ? float3(1.0, 1.1, 0.8) : float3(1.15, 0.75, 0.8);
                float size = (s < 0.5 ? 1.05 : 1.45) * (0.8 + 0.45 * h.z);
                float3 n = normalize(_Body[v * 2 + 1].xyz / shape);
                return Pose(b.xyz * shape, n, b.w, f.place.xyz, f.speed.xyz, f.place.w, size, 0.28, float4(s, frac(f.speed.w), h.w, 0));
            }

            half4 frag(Swimmer i) : SV_Target
            {
                float3 v = normalize(i.pos - _EyeO), n = normalize(i.n);
                if (dot(n, v) > 0.0) n = -n;
                float top = smoothstep(-0.05, 0.09, i.local.y);
                float3 back, belly;
                float shine = 1.0;
                if (i.kind.x < 0.5) { back = float3(0.07, 0.17, 0.25); belly = float3(0.80, 0.86, 0.88); shine = 3.0; }
                else if (i.kind.x < 1.5) { back = float3(0.95, 0.55, 0.03); belly = float3(1.0, 0.82, 0.22); }
                else if (i.kind.x < 2.5) { back = float3(0.02, 0.10, 0.62); belly = float3(0.06, 0.34, 0.95); if (i.local.x < -0.33) belly = back = float3(1.0, 0.75, 0.05); }
                else if (i.kind.x < 3.5) { back = float3(0.95, 0.16, 0.04); belly = float3(1.0, 0.42, 0.12); if (abs(frac(i.local.x * 2.6 + 0.1) - 0.5) < 0.12) belly = back = 0.95; }
                else { back = float3(0.35, 0.06, 0.55); belly = float3(1.0, 0.45, 0.75); }
                float3 c = lerp(belly, back, top);
                float sun = Sunbeam(i.pos, false);
                float3 lit = SunCol() * sun * (0.25 + 0.75 * saturate(dot(n, _Sun))) + Around(i.pos, n);
                float3 col = c * lit * 1.15;

                // scales: a mirror that catches the bright water above, or the sun
                float3 r = reflect(v, n);
                float edge = pow(1.0 - saturate(-dot(n, v)), 4.0);
                col += lerp(float3(0.03, 0.16, 0.24), float3(0.55, 0.90, 1.0), smoothstep(-0.1, 0.8, r.y)) * lerp(0.10, 1.0, _Day) * (0.12 + 0.5 * edge) * shine * 0.42;
                col += SunCol() * sun * pow(saturate(dot(r, _Sun)), 24.0) * shine * 1.6;
                float2 eye = float2(i.local.x - 0.37, i.local.y - 0.025);
                col *= smoothstep(0.018, 0.026, length(eye));

                float3 living = i.kind.x < 0.5 ? float3(0.05, 0.65, 1.0) : i.kind.x < 1.5 ? float3(0.3, 1.0, 0.45) : i.kind.x < 2.5 ? float3(0.15, 0.3, 1.0) : i.kind.x < 3.5 ? float3(1.0, 0.25, 0.35) : float3(0.8, 0.2, 1.0);
                float wave = sin(i.pos.x * 0.16 + i.pos.y * 0.10 - _T * 1.7) * sin(i.pos.z * 0.13 + _T * 0.9);
                float idle = 0.12 + 1.5 * pow(saturate(wave), 3.0) * (0.4 + 0.6 * i.kind.z);                  // light runs through the crowd
                col += living * (1.0 - _Day) * (i.kind.y * i.kind.y * 6.0 + idle) * (0.25 + smoothstep(0.03, -0.03, i.local.y));
                return half4(col, length(i.pos - _EyeO));
            }
            ENDHLSL
        }

        Pass
        {
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            Swimmer vert(uint v : SV_VertexID, uint id : SV_InstanceID)
            {
                Beast b = _Beasts[id];
                float4 q = _Body[v * 2];
                bool whale = b.look.x > 0.5;
                float3 p = q.xyz, n = _Body[v * 2 + 1].xyz;
                if (whale)
                {
                    // whales beat up and down, and their tails lie flat
                    if (q.w > 0.5 && p.x < -0.3) { p = float3(p.x, p.z, p.y * 1.25); n = n.xzy; }
                    if (q.w < 0.5) p.y -= 0.02 * smoothstep(0.0, 0.4, p.x);
                    float back = 0.5 - p.x;
                    p.y += sin(b.speed.w - back * 2.6) * 0.075 * back * back;
                    return Pose(p * float3(1, 1.05, 1.0), n, q.w, b.place.xyz, b.speed.xyz, 0.0, b.place.w, 0.0, float4(1, 0, 0, q.w));
                }
                return Pose(p * float3(1, 0.68, 0.80), n, q.w, b.place.xyz, b.speed.xyz, b.speed.w, b.place.w, 0.16, float4(0, 0, 0, q.w));
            }

            half4 frag(Swimmer i) : SV_Target
            {
                float3 v = normalize(i.pos - _EyeO), n = normalize(i.n);
                if (dot(n, v) > 0.0) n = -n;
                bool whale = i.kind.x > 0.5;
                float grain = _Bed.SampleLevel(sampler_LinearRepeat, i.local.xy * 1.4 + i.local.z, 0).w;
                float line1 = i.kind.w > 0.5 ? 0.85 : smoothstep(-0.035, 0.0, i.local.y + (grain - 0.5) * 0.03);
                float3 c = whale ? lerp(float3(0.42, 0.47, 0.50), float3(0.05, 0.08, 0.12), line1) : lerp(float3(0.62, 0.65, 0.66), float3(0.22, 0.28, 0.33), line1);
                if (whale && i.kind.w < 0.5) c *= 1.0 - 0.4 * smoothstep(0.02, 0.16, i.local.x) * smoothstep(0.0, -0.03, i.local.y) * smoothstep(0.5, 0.2, abs(frac(i.local.z * 90.0) - 0.5));      // throat grooves
                if (!whale)
                {
                    float gill = i.local.x - 0.22;
                    if (i.kind.w < 0.5 && gill > 0.0 && gill < 0.075 && abs(i.local.y) < 0.035) c *= 0.5 + 0.5 * smoothstep(0.15, 0.4, abs(frac(gill * 66.0) - 0.5));
                }
                float2 eye = whale ? float2(i.local.x - 0.30, i.local.y + 0.03) : float2(i.local.x - 0.40, i.local.y - 0.012);
                c *= smoothstep(whale ? 0.005 : 0.008, whale ? 0.007 : 0.012, length(eye));
                float sun = Sunbeam(i.pos, true);
                float3 lit = SunCol() * sun * saturate(dot(n, _Sun)) * 1.3 + Around(i.pos, n);
                float3 col = c * lit * (0.85 + 0.3 * grain) + pow(1.0 - saturate(-dot(n, v)), 4.0) * Around(i.pos, n) * 0.6;
                return half4(col, length(i.pos - _EyeO));
            }
            ENDHLSL
        }

        // 4: the water in between
        Pass
        {
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma vertex FullVert
            #pragma fragment frag

            Texture2D<float4> _Behind;
            float _Seed;

            half4 frag(Full i) : SV_Target
            {
                float4 b = _Behind.Load(int3(i.positionCS.xy, 0));
                float3 rd = Ray(i.uv), ro = _EyeO;
                float far = b.a;
                float3 fade = float3(0.020, 0.0082, 0.0066);
                float grain = frac(52.9829189 * frac(dot(i.positionCS.xy + _Seed * 5.588238, float2(0.06711056, 0.00583715))));
                float reach = min(far, 170.0);
                const int steps = 40;
                float mu = saturate(dot(rd, _Sun));
                float phase = 0.30 + 1.9 * pow(mu, 5.0) + 0.5 * mu * mu;
                float3 sum = 0.0;
                float last = 0.0;
                for (int k = 0; k < steps; k++)
                {
                    float s = (k + grain) / steps;
                    float t = reach * s * s, dt = reach * (2.0 * s) / steps;
                    float3 p = ro + rd * t;
                    if (p.y > SURFACE_Y) break;
                    float beam = Sunbeam(p, false);
                    float down = saturate((SURFACE_Y - p.y) / SURFACE_Y);
                    float3 blue = lerp(float3(0.07, 0.42, 0.62), float3(0.006, 0.105, 0.26), smoothstep(0.0, 1.1, down)) * lerp(0.09, 1.0, _Day);
                    float3 shaft = SunCol() * float3(0.45, 0.95, 1.0) * max(beam * beam * 1.5 - 0.06, 0.0) * min(phase, 1.7) * (1.0 - 0.75 * down);
                    sum += (blue * 0.0125 + shaft * 0.0078) * exp(-fade * t) * dt;
                }
                float3 deep = lerp(float3(0.006, 0.105, 0.26), float3(0.07, 0.40, 0.60), smoothstep(-0.35, 0.65, rd.y)) * lerp(0.09, 1.0, _Day);
                float3 col = b.rgb * exp(-fade * far) + sum + deep * 0.95 * (1.0 - exp(-max(far - 40.0, 0.0) * 0.012));

                // drifting specks near the eye
                for (int l = 0; l < 3; l++)
                {
                    float away = 7.0 + l * 9.0;
                    if (away > far) break;
                    float3 p = ro + rd * (away / max(dot(rd, normalize(_EyeZ)), 0.3)) + float3(0.25 * _T, -0.12 * _T, 0.1 * _T);
                    float3 q = p * 0.85, c = floor(q);
                    float4 h = Hash4(uint(int(c.x) + 4096) + uint(int(c.y) + 4096) * 911u + uint(int(c.z) + 4096) * 8191u);
                    float d = length(frac(q) - 0.25 - 0.5 * h.xyz);
                    col += smoothstep(0.055, 0.0, d) * step(0.55, h.w) * lerp(float3(0.02, 0.25, 0.45), float3(0.30, 0.48, 0.50), _Day) * 0.55;
                }
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
