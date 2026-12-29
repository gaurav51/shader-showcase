// Draws every scale of Kardashev.compute into one picture, far things first. In order: other
// universes, galaxies, gas between the stars, stars, the home system (traced), its swarm,
// things built in space, ships, and a lens.
Shader "SimShowcase/Kardashev"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "SimCommon.hlsl"
        #include "KardashevCommon.hlsl"

        #define HALF_W 960.0
        #define HALF_H 540.0

        float4x4 _Clip;                                      // home space to clip space
        float4 _Lens;
        float3 _EyeO, _EyeX, _EyeY, _EyeZ;                   // camera at home; X and Y reach the picture's edge
        float3 _SideS, _UpS, _AheadS, _EyeS, _HomeS;         // camera in the galaxy or the universe
        float _Age, _Day, _Power, _Works, _Gold, _Lit;
        Texture3D<float4> _Noise;
        StructuredBuffer<float4> _Spots;
        StructuredBuffer<float2> _State;

        float4 NoiseAt(float3 p) { return _Noise.SampleLevel(sampler_LinearRepeat, p, 0); }

        static const float2 Corner[6] = { float2(-1, -1), float2(1, -1), float2(1, 1), float2(-1, -1), float2(1, 1), float2(-1, 1) };

        struct Dot { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; nointerpolation float4 col : TEXCOORD1; nointerpolation float4 more : TEXCOORD2; };

        // a sprite in the galaxy or the universe: never thinner than `least` pixels, only fainter
        Dot Sprite(float3 p, float2 q, float size, float least, float4 col, float4 more)
        {
            Dot o = (Dot)0;
            float3 rel = p - _EyeS, v = float3(dot(rel, _SideS), dot(rel, _UpS), dot(rel, _AheadS));
            o.positionCS = float4(0, 0, -1, -1);
            if (v.z <= 1e-7 || dot(col, 1.0) <= 0.0) return o;
            float want = size * HALF_H * abs(_Lens.y) / v.z, r = max(want, least);
            o.positionCS = float4(v.xy * _Lens.xy, 0.0, v.z);
            o.positionCS.xy += q * r / float2(HALF_W, HALF_H) * v.z;
            o.uv = q;
            o.col = size > 0.0 ? col * min(1.0, want / r * want / r) : col;       // size 0: a point, only its light counts
            o.more = float4(more.xyz, r);
            return o;
        }

        struct Full { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

        Full FullVert(uint v : SV_VertexID)
        {
            Full o;
            float2 p = float2((v << 1) & 2, v & 2);
            o.positionCS = float4(p * 2.0 - 1.0, 0.0, 1.0);
            o.uv = p;
            #if UNITY_UV_STARTS_AT_TOP
            o.uv.y = 1.0 - o.uv.y;
            #endif
            return o;
        }

        // how brightly the star still shines on what is outside the swarm
        float3 Sunlight() { return float3(1.0, 0.93, 0.82) * 3.2 * (1.0 - 0.72 * _Swarm); }
        ENDHLSL

        // 0: other universes, each its own bubble. The first one is ours.
        Pass
        {
            ZWrite Off
            ZTest Always
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            Dot vert(uint v : SV_VertexID, uint id : SV_InstanceID)
            {
                float4 h = Hash4(id * 9u + 3u), g = Hash4(id * 9u + 4u);
                float y = h.x * 2.0 - 1.0, a = h.y * TAU, r = 3.4 + 26.0 * pow(h.z, 0.45);
                float3 p = float3(sqrt(1.0 - y * y) * cos(a), y, sqrt(1.0 - y * y) * sin(a)) * r;
                p += sin(_T * 0.2 + h.xyz * TAU) * 0.25;
                float size = 0.6 + 1.5 * g.x * g.x;
                if (id == 0u) { p = 0.0; size = 1.32; }
                float d = length(p - _EyeS), show = smoothstep(10.85, 11.35, _Power) * smoothstep(size * 1.5, size * 3.5, d) * smoothstep(48.0, 14.0, d);
                float3 hue = g.y < 0.4 ? float3(0.22, 0.34, 1.0) : g.y < 0.7 ? float3(0.60, 0.22, 1.0) : g.y < 0.9 ? float3(0.10, 0.70, 0.95) : float3(1.0, 0.35, 0.45);
                if (id == 0u) hue = float3(1.0, 0.66, 0.25);
                return Sprite(p, Corner[v], size, 1.5, float4(hue, 1.0) * show, float4(h.xyz, 0.0));
            }

            float4 frag(Dot i) : SV_Target
            {
                float r2 = dot(i.uv, i.uv);
                if (r2 > 1.0) discard;
                float z = sqrt(1.0 - r2), rim = pow(1.0 - z, 3.0) * smoothstep(1.0, 0.96, r2);
                float3 n = _SideS * i.uv.x + _UpS * i.uv.y - _AheadS * z;
                float web = 0.0;
                for (int k = 0; k < 5; k++)                    // threads of light inside
                {
                    float3 q = n * (1.0 - k * 0.19) * 0.42 + i.more.xyz * 7.0;
                    web += pow(saturate(1.0 - abs(NoiseAt(q).x - 0.5) * 7.0), 5.0) * (1.0 - k * 0.12);
                }
                float film = NoiseAt(n * 0.35 + i.more.zxy + _T * 0.01).y;
                float3 oil = 0.5 + 0.5 * cos(TAU * (film * 1.8 + float3(0.0, 0.33, 0.67)));
                float3 c = i.col.rgb * (web * 0.16 + 0.05) + lerp(i.col.rgb, oil * i.col.a, 0.35) * rim * 1.5;
                c += i.col.a * pow(saturate(dot(n, normalize(float3(-0.4, 0.8, -0.3)))), 60.0) * 0.7;
                return float4(c, i.col.a * (0.10 + 0.45 * rim));
            }
            ENDHLSL
        }

        // 1: galaxies
        Pass
        {
            ZWrite Off
            ZTest Always
            Blend One One

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            Dot vert(uint v : SV_VertexID, uint id : SV_InstanceID)
            {
                float4 s = _Spots[id], h = Hash4(id * 17u + 9u);
                float2 state = _State[id];
                float since = _T - state.x, on = state.x > 0.0 ? _Gold : 0.0;
                float knot = saturate((s.w - 0.8) * 0.12), light = (0.10 + 1.1 * pow(h.x, 7.0)) * (0.35 + 3.0 * knot);
                float3 c = lerp(float3(0.16, 0.24, 1.0), float3(1.0, 0.40, 0.80), saturate(knot * 1.3 + 0.3 * h.y * h.y)) * light;
                c = lerp(c, float3(1.0, 0.52, 0.13) * (light * 1.7 + 0.05), on * saturate(since * 1.5));
                c += float3(0.6, 0.9, 1.0) * on * exp(-since * 2.2) * (0.25 + 1.6 * knot);
                if (state.x <= 0.0 && state.y > 0.0 && _T > state.y) c += float3(1.0, 0.16, 0.05) * exp(-(_T - state.y) * 3.0) * 0.9;
                float d = distance(s.xyz, _EyeS), out1 = smoothstep(9.0, 10.3, _Power);
                c *= lerp(0.30 * smoothstep(0.55, 0.05, d) + 0.02, 0.95, out1) * smoothstep(1.32, 1.05, length(s.xyz));
                if (distance(s.xyz, _HomeS) < 1e-5) c = float3(1.0, 0.7, 0.35) * smoothstep(8.6, 9.1, _Power) * 1.4;     // ours; until then it is drawn star by star
                c *= 1.0 - 0.55 * smoothstep(10.8, 11.5, _Power);
                return Sprite(s.xyz, Corner[v], 0.0016 * (0.6 + h.z) * lerp(0.4, 1.0, out1), 1.15, float4(c, 0.0), float4(h.y * TAU, 0.25 + 0.75 * h.w, h.x, 0.0));
            }

            float4 frag(Dot i) : SV_Target
            {
                float r2 = dot(i.uv, i.uv);
                float3 c = i.col.rgb * exp(-r2 * 3.5) * saturate(1.0 - r2);
                if (i.more.w < 5.0) return float4(c * 1.6, 0.0);
                float s, co;
                sincos(i.more.x, s, co);
                float2 p = float2(i.uv.x * co - i.uv.y * s, (i.uv.x * s + i.uv.y * co) / i.more.y);
                float r = length(p), arms = 0.55 + 0.45 * cos(2.0 * atan2(p.y, p.x) - log(r + 0.03) * 5.0);
                float3 disc = i.col.rgb * exp(-r * 4.0) * lerp(1.0, arms, saturate(r * 4.0)) * 2.2 + float3(1.0, 0.8, 0.55) * dot(i.col.rgb, 0.4) * exp(-r * r * 90.0) * 3.0;
                return float4(disc * saturate(1.0 - r2) * lerp(1.0, 0.8, i.more.z), 0.0);
            }
            ENDHLSL
        }

        // 2: glowing gas, then dust in front of it
        Pass
        {
            ZWrite Off
            ZTest Always
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            Dot vert(uint v : SV_VertexID, uint id : SV_InstanceID)
            {
                float4 h = Hash4(id * 23u + 7u), g = Hash4(id * 23u + 8u);
                float2 n = Gauss(h.zw), m = Gauss(g.xy);
                bool dust = id >= 2800u, core = id < 260u, pink = !dust && !core && g.z < 0.16;
                float r = dust ? 0.16 + 0.85 * h.x : 0.08 - 0.30 * log(1.0 - 0.95 * h.x), which = floor(h.y * 4.0);
                if (which > 1.5 && h.w < 0.55) which -= 2.0;
                float a = which * 1.5708 * (which > 1.5 ? 1.0 : 2.0) + (which > 1.5 ? -2.4 : 0.0) + log(r / 0.12) / 0.29;
                a += dust ? -0.15 + m.x * 0.10 : pink ? m.x * 0.05 : m.x * 0.17;
                float3 p = float3(cos(a) * r, m.y * (dust ? 0.004 : 0.008), sin(a) * r);
                float size = dust ? 0.012 + 0.034 * g.w * g.w : pink ? 0.008 + 0.014 * g.w : 0.05 + 0.07 * g.w;
                float4 c;
                if (core) { p = float3(n.x, n.y * 0.5, m.x) * 0.075; size = 0.11; c = float4(1.0, 0.62, 0.30, 0.0) * 0.012; }
                else if (dust) c = float4(0.012, 0.006, 0.004, 1.0) * 0.42 * smoothstep(0.14, 0.30, r);
                else if (pink) c = float4(1.0, 0.20, 0.38, 0.0) * 0.17;
                else c = float4(lerp(float3(0.22, 0.36, 1.0), float3(0.75, 0.55, 0.45), saturate(0.5 - r)), 0.0) * 0.020 * lerp(1.0, 0.45, smoothstep(6.0, 5.2, _Power)) * lerp(0.30, 1.0, smoothstep(0.08, 0.36, r));
                // the part of the disc the wave has crossed is wrapped star by star and glows with waste heat
                float reach = (_Age - 3.95) * 2.0, wave = _Gold * smoothstep(reach, reach - 0.35, distance(p, _HomeS));
                if (!dust && !pink) c.rgb = lerp(c.rgb, float3(1.0, 0.34, 0.08) * dot(c.rgb, 0.5), wave * 0.75);
                c *= smoothstep(1.35, 0.75, r) * smoothstep(size * 0.8, size * lerp(2.6, 9.0, smoothstep(6.0, 5.2, _Power)), distance(p, _EyeS)) * smoothstep(9.0, 8.0, _Power);
                return Sprite(p, Corner[v], size, 1.0, c, float4(h.xyz, 0.0));
            }

            float4 frag(Dot i) : SV_Target
            {
                float r2 = dot(i.uv, i.uv);
                float n = NoiseAt(float3(i.uv * 0.22, 0.0) + i.more.xyz * 5.0).x + 0.5 * NoiseAt(float3(i.uv * 0.6, 0.3) + i.more.zxy * 5.0).y;
                float a = saturate(1.0 - r2);
                return i.col * a * a * smoothstep(0.35, 1.05, n) * 1.6;
            }
            ENDHLSL
        }

        // 3: stars. The first one is ours, and stands in for the home system once that is too small to draw.
        Pass
        {
            ZWrite Off
            ZTest Always
            Blend One One

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            Dot vert(uint v : SV_VertexID, uint id : SV_InstanceID)
            {
                float4 s = _Spots[id];
                float2 state = _State[id];
                float kind = floor(s.w), seed = frac(s.w), dice = Hash4(id).y;
                float light = 0.10 + 1.5 * pow(seed, 14.0);
                float3 c = kind < 0.5 ? float3(1.0, 0.70, 0.40) : kind < 1.5 ? lerp(float3(0.42, 0.60, 1.0), float3(1.0, 0.92, 0.85), dice * dice) : float3(1.0, 0.78, 0.58);
                c *= light;
                float since = _T - state.x, on = state.x > 0.0 ? _Gold : 0.0;
                c = lerp(c, float3(1.0, 0.43, 0.09) * (light * 1.3 + 0.10), on * saturate(since * 1.2));
                c += float3(0.45, 0.85, 1.0) * on * exp(-since * 1.6) * 1.1;
                if (state.x <= 0.0 && state.y > 0.0 && _T > state.y) c += float3(1.0, 0.22, 0.08) * exp(-(_T - state.y) * 4.0) * 0.5;
                float d = distance(s.xyz, _EyeS);
                float inside = smoothstep(6.0, 5.2, _Power);
                c *= lerp(0.62, clamp(0.10 / max(d, 0.02), 0.10, 3.0), inside) * smoothstep(9.2, 8.2, _Power);
                if (id == 0u)
                {
                    s.xyz = _HomeS;
                    c = lerp(float3(1.0, 0.45, 0.12), float3(0.6, 0.9, 1.0), 0.5 + 0.5 * sin(_T * 5.0)) * 5.0 * smoothstep(4.3, 4.9, _Power) * smoothstep(7.2, 6.4, _Power);
                }
                return Sprite(s.xyz, Corner[v], 0.0, id == 0u ? 3.5 : 1.0 + 1.2 * saturate(dot(c, 0.4)), float4(max(c, 0.0), 0.0), 0.0);
            }

            float4 frag(Dot i) : SV_Target
            {
                float r2 = dot(i.uv, i.uv);
                return i.col * exp(-r2 * 3.0) * saturate(1.0 - r2) * 1.7;
            }
            ENDHLSL
        }

        // 4: the home system, traced: star, planets, moon, and air round the living one
        Pass
        {
            ZWrite On
            ZTest Always
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex FullVert
            #pragma fragment frag

            Texture2D<float4> _World, _Lights;
            float4 _Others[5];

            float2 Map(float3 d) { return float2(atan2(d.z, d.x) / TAU + 0.5, asin(clamp(d.y, -1.0, 1.0)) / 3.14159265 + 0.5); }
            float4 WorldAt(float3 d, float lod) { return _World.SampleLevel(sampler_LinearRepeat, Map(d), lod); }

            // soft-edged ball. x: distance, y: how much of the pixel it covers
            float2 Ball(float3 ro, float3 rd, float3 at, float r, float pixel)
            {
                float3 oc = at - ro;
                float along = dot(oc, rd);
                if (along <= 0.0) return float2(1e9, 0.0);
                float miss = length(oc - rd * along), wide = pixel * along, big = max(r, wide);
                float cover = saturate((big - miss) / wide + 0.5) * (r / big) * (r / big);
                return float2(along - sqrt(max(big * big - miss * miss, 0.0)), cover);
            }

            static const float Top = 1.055, Thin = 0.0125;
            static const float3 Blue = float3(3.6, 8.4, 20.0);

            float Depth(float3 p, float3 d, float far, int steps)
            {
                float sum = 0.0;
                for (int k = 0; k < steps; k++) sum += exp(-(length(p + d * far * ((k + 0.5) / steps)) - 1.0) / Thin);
                return sum * far / steps;
            }

            float Exit(float3 p, float3 d, float r) { float b = dot(p, d); return -b + sqrt(max(b * b - dot(p, p) + r * r, 0.0)); }

            // light the air adds between two points; what is left of the light behind it
            float3 Air(float3 p, float3 rd, float far, float3 sun, float3 key, out float3 left)
            {
                const int N = 12;
                float step1 = far / N, deep = 0.0, m = dot(rd, sun);
                float3 sum = 0.0;
                for (int k = 0; k < N; k++)
                {
                    float3 q = p + rd * step1 * (k + 0.5);
                    float here = exp(-(length(q) - 1.0) / Thin) * step1;
                    deep += here;
                    float b = dot(q, sun), below = length(q - sun * b);
                    float open = b > 0.0 ? 1.0 : smoothstep(0.985, 1.004, below);
                    if (open > 0.0) sum += here * open * exp(-Blue * (deep + Depth(q, sun, Exit(q, sun, Top), 4)));
                }
                left = exp(-Blue * deep);
                float halo = 0.10 * 0.42 / pow(max(1.42 - 1.3 * m, 0.02), 1.5);
                return sum * key * (Blue * 0.0597 * (1.0 + m * m) + halo);
            }

            float3 Planet(float3 n, float3 v, float3 sun, float lod)
            {
                float s, c;
                sincos(_Day, s, c);
                float3x3 turn = float3x3(c, 0, s, 0, 1, 0, -s, 0, c);
                float3 d = mul(turn, n), l = mul(turn, sun), e = mul(turn, v);
                float4 w = WorldAt(d, lod);
                float3 east = normalize(float3(-d.z, 0.0, d.x) + 1e-5), north = cross(d, east);
                float step1 = 0.0035 * exp2(max(lod - 1.0, 0.0));
                float2 slope = float2(WorldAt(d + east * step1, lod).x, WorldAt(d + north * step1, lod).x) - w.x;
                bool sea = w.x < 0.0;
                float3 bump = sea ? d : normalize(d - (east * slope.x + north * slope.y) * 0.10 / step1);

                float cold = abs(d.y) + w.x * 0.55 + (w.w - 0.5) * 0.10;
                float3 ground = lerp(float3(0.30, 0.20, 0.10), float3(0.035, 0.085, 0.022), smoothstep(0.36, 0.60, w.y + 0.18 * (abs(d.y) - 0.3)));
                ground = lerp(ground, float3(0.16, 0.13, 0.11), smoothstep(0.24, 0.50, w.x));
                ground *= 0.7 + 0.6 * w.w;
                float ice = smoothstep(0.80, 0.88, cold);
                ground = lerp(ground, 0.75, ice);
                float3 water = lerp(float3(0.004, 0.018, 0.050), float3(0.010, 0.095, 0.115), exp(w.x * 26.0));
                float3 col = lerp(sea ? water : ground, 0.62, sea ? smoothstep(0.90, 0.95, cold) : 0.0);

                float drift = _T * 0.004;
                float3 dc = float3(d.x * cos(drift) + d.z * sin(drift), d.y, d.z * cos(drift) - d.x * sin(drift));
                float cloud = WorldAt(dc, lod).z, shade = WorldAt(normalize(dc + (l - d * dot(l, d)) * 0.012), lod).z;
                float day = saturate(dot(d, l)), soft = smoothstep(-0.05, 0.18, dot(d, l));
                float3 key = Sunlight() * lerp(float3(1.0, 0.42, 0.16), 1.0, smoothstep(0.0, 0.28, day));
                float3 lit = col * key * saturate(dot(bump, l)) * soft * (1.0 - 0.7 * shade);
                if (sea)
                {
                    float3 q = d * 9.0;
                    float3 wave = normalize(d + 0.06 * (NoiseAt(q + _T * 0.004).xyz - 0.5));
                    lit += key * pow(saturate(dot(wave, normalize(l + e))), 170.0) * 0.45 * soft * (1.0 - shade);
                }
                lit = lerp(lit, (key * 0.62 * day + float3(0.0015, 0.002, 0.004)) * (0.72 + 0.28 * (1.0 - shade)), cloud * 0.92);

                // what people light up
                float4 people = _Lights.SampleLevel(sampler_LinearRepeat, Map(d), max(lod - 1.0, 0.0));
                float fine = NoiseAt(d * 9.0).w * 0.6 + NoiseAt(d * 4.3).w * 0.4, night = smoothstep(0.10, -0.12, dot(d, l));
                float crowd = smoothstep(0.30, 0.72, NoiseAt(d * 1.6).x * 0.6 + NoiseAt(d * 0.7 + 0.4).y * 0.4);
                float town = people.x * (0.03 + 0.10 * crowd + 3.0 * crowd * pow(saturate(fine * 1.5 - 0.42), 2.0));
                float3 lamp = lerp(float3(1.0, 0.50, 0.16), float3(1.0, 0.62, 0.28), _Lit);
                lit += lamp * town * lerp(night, 1.0, 0.10 * _Lit) * (1.4 + 0.5 * _Lit) * (1.0 - 0.75 * cloud);
                // Type I: the grid that ties it all together
                float2 g = Map(d) * float2(48.0, 24.0);
                float2 line1 = abs(frac(g) - 0.5) / max(fwidth(g), 1e-4);
                float wire = saturate(1.3 - min(line1.x * max(cos(asin(clamp(d.y, -1.0, 1.0))), 0.1), line1.y)) * smoothstep(0.95, 0.8, abs(d.y));
                lit += float3(0.25, 0.75, 1.0) * wire * _Lit * (0.10 + 0.55 * night) * (0.35 + 0.65 * pow(NoiseAt(d * 1.2 + _T * 0.05).x, 2.0) * 2.0);
                lit += float3(1.0, 0.25, 0.05) * people.y * people.y * 9.0;
                return lit;
            }

            float3 Star(float3 n, float3 v)
            {
                float mu = saturate(dot(n, v));
                float3 q = n * 1.3 + _T * float3(0.003, 0.002, 0.0);
                float g = NoiseAt(q * 2.0 + (NoiseAt(q).xyz - 0.5) * 0.12).x * 0.6 + NoiseAt(q * 5.0 - _T * 0.006).y * 0.4;
                float spot = smoothstep(0.36, 0.28, NoiseAt(n * 0.55 + 0.2).x);
                float heat = (0.45 + 0.55 * sqrt(mu)) * (0.55 + 0.95 * g) * (1.0 - 0.6 * spot);
                return float3(1.0, 0.50 * heat, 0.13 * heat * heat) * heat * 9.0;
            }

            struct Out { float4 col : SV_Target; float depth : SV_Depth; };

            Out frag(Full i)
            {
                float2 s = i.uv * 2.0 - 1.0;
                float3 rd = normalize(_EyeZ + _EyeX * s.x + _EyeY * s.y), ro = _EyeO;
                float pixel = length(_EyeY) / HALF_H, show = smoothstep(5.0, 4.6, _Power);
                float near = 1e9, cover = 0.0;
                int what = -1;
                float3 centre = 0.0;

                float2 h = Ball(ro, rd, 0.0, STAR_R, pixel);
                if (h.y > 0.0) { near = h.x; cover = h.y; what = 0; }
                h = Ball(ro, rd, _Planet, 1.0, pixel);
                if (h.y > 0.0 && h.x < near) { near = h.x; cover = h.y; what = 1; centre = _Planet; }
                h = Ball(ro, rd, _Moon, 0.27, pixel);
                if (h.y > 0.0 && h.x < near) { near = h.x; cover = h.y; what = 2; centre = _Moon; }
                float left1 = 2.4 * pow(max(1.0 - 0.9 * _Swarm, 0.0), 0.34);       // the forge shrinks as it is used up
                h = Ball(ro, rd, _Forge, left1, pixel);
                if (h.y > 0.0 && h.x < near) { near = h.x; cover = h.y; what = 3; centre = _Forge; }
                for (int k = 0; k < 5; k++)
                {
                    h = Ball(ro, rd, _Others[k].xyz, _Others[k].w, pixel);
                    if (h.y > 0.0 && h.x < near) { near = h.x; cover = h.y; what = 4 + k; centre = _Others[k].xyz; }
                }

                float3 col = 0.0, p = ro + rd * near, n = normalize(p - centre), sun = normalize(-p);
                float3 key = Sunlight();
                if (what == 0) col = Star(n, -rd);
                else if (what == 1) col = Planet(n, -rd, sun, clamp(log2(near * pixel * 2048.0 / TAU / max(dot(n, -rd), 0.25)), 0.0, 9.0));
                else if (what == 2)
                {
                    float a = NoiseAt(n * 0.8).x, b = NoiseAt(n * 2.7).x;
                    float3 bump = normalize(n + (NoiseAt(n * 3.1).xyz - 0.5) * 0.55);
                    col = float3(0.30, 0.29, 0.28) * (0.45 + 0.75 * a) * (0.7 + 0.6 * b) * key * saturate(dot(bump, sun)) * smoothstep(-0.05, 0.1, dot(n, sun));
                    col += float3(1.0, 0.72, 0.38) * pow(saturate(NoiseAt(n * 3.4).w * NoiseAt(n * 1.1).x * 2.2 - 0.35), 2.0) * 5.0 * _Works * smoothstep(0.15, -0.1, dot(n, sun));
                }
                else if (what == 3)
                {
                    float crack = saturate(1.0 - abs(NoiseAt(n * 0.9).x - 0.5) * 11.0), fine = saturate(1.0 - abs(NoiseAt(n * 2.3).y - 0.5) * 8.0);
                    col = float3(0.24, 0.17, 0.13) * (0.5 + NoiseAt(n * 2.0).x) * key * saturate(dot(n, sun));
                    col += float3(1.0, 0.26, 0.04) * (crack * 3.0 + fine * crack * 4.0 + 0.15) * smoothstep(2.0, 2.4, _Age);
                }
                else if (what > 3)
                {
                    float w = NoiseAt(float3(n.xz * 0.12, n.y * 1.3 + what * 0.37)).x + 0.25 * NoiseAt(n * float3(0.6, 2.4, 0.6)).y;
                    float3 a = what == 6 ? float3(0.62, 0.45, 0.30) : what == 7 ? float3(0.70, 0.60, 0.40) : what == 8 ? float3(0.20, 0.42, 0.62) : what == 4 ? float3(0.55, 0.45, 0.30) : float3(0.55, 0.20, 0.09);
                    col = a * (0.35 + 1.0 * w) * key * (0.03 + saturate(dot(n, sun)));
                }
                float alpha = cover;
                col *= cover;

                // rings of the second giant
                {
                    float3 at = _Others[3].xyz, up = normalize(float3(0.35, 1.0, 0.2));
                    float t = dot(at - ro, up) / dot(rd, up);
                    if (t > 0.0 && t < near)
                    {
                        float r = length(ro + rd * t - at) / _Others[3].w;
                        float a = smoothstep(1.3, 1.36, r) * smoothstep(2.35, 2.3, r) * (0.35 + 0.65 * NoiseAt(float3(r * 1.7, 0.3, 0.3)).x) * step(0.04, abs(r - 1.93));
                        a *= saturate(_Others[3].w / (t * pixel) * 0.3);
                        col = lerp(col, float3(0.62, 0.52, 0.40) * key * 0.5, a);
                        alpha = lerp(alpha, 1.0, a);
                    }
                }

                // corona
                float along = dot(-ro, rd);
                if (what != 0 && along > 0.0 && near > along)
                {
                    float3 q = ro + rd * along;
                    float r = length(q) / STAR_R;
                    float ray = NoiseAt(normalize(q) * 0.6 + _T * 0.003).x * 0.7 + NoiseAt(normalize(q) * 1.9 - _T * 0.005).y * 0.3;
                    float loop1 = pow(saturate(1.0 - abs(r - 1.05 - 0.10 * ray) * 12.0), 2.0) * smoothstep(0.52, 0.66, ray);
                    col += float3(1.0, 0.42, 0.12) * (exp(-(r - 1.0) * lerp(5.5, 1.7, ray)) * 2.0 * ray + loop1 * 2.2) * (1.0 - alpha);
                }

                // air
                float3 o1 = ro - _Planet;
                float b = dot(o1, rd), c = b * b - dot(o1, o1) + Top * Top;
                if (c > 0.0 && b < 0.0 && _Power < 3.0)
                {
                    float t0 = max(-b - sqrt(c), 0.0), t1 = -b + sqrt(c);
                    if (what == 1) t1 = min(t1, near);
                    if (t0 < near)
                    {
                        float3 left, glow = Air(o1 + rd * t0, rd, t1 - t0, normalize(-_Planet), key * 1.5, left);
                        col = col * left + glow;
                        alpha = 1.0 - (1.0 - alpha) * dot(left, 0.3333);
                    }
                }

                Out o;
                o.col = float4(min(col, 40.0), alpha) * show;
                float4 clip = mul(_Clip, float4(p, 1.0));
                o.depth = cover > 0.5 && what >= 0 ? clip.z / clip.w : UNITY_RAW_FAR_CLIP_VALUE;
                return o;
            }
            ENDHLSL
        }

        // 5: the swarm. Hexagons of mirror, each on its own orbit, flown in from the forge.
        Pass
        {
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            StructuredBuffer<float2> _SwarmState;

            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; nointerpolation float3 inner : TEXCOORD1; nointerpolation float3 edge : TEXCOORD2; };

            Varyings vert(uint v : SV_VertexID, uint id : SV_InstanceID)
            {
                static const uint Fan[12] = { 0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 5 };
                Varyings o = (Varyings)0;
                o.positionCS = float4(0, 0, -1, -1);
                float since = _T - _SwarmState[id].x;
                if (_SwarmState[id].x <= 0.0) return o;
                float4 h = Hash4(id * 3u + 13u);
                float3 at, along;
                Orbit(id, _T, at, along);
                float land = 1.0 + 2.5 * h.x, k = smoothstep(0.0, land, since);
                float3 place = lerp(_Forge, at, k) + normalize(h.xyz - 0.5) * 9.0 * k * (1.0 - k);
                float3 face = normalize(place + (h.yzw - 0.5) * 7.0), x = normalize(cross(face, along + 1e-4)), y = cross(face, x);
                float d = max(dot(place - _EyeO, _EyeZ), 1e-3);
                float size = max(0.25 * (0.7 + 0.6 * h.w) * lerp(0.35, 1.0, k), d * length(_EyeY) / HALF_H * 0.55);
                float a = Fan[v] * TAU / 6.0;
                o.uv = float2(cos(a), sin(a));
                o.positionCS = mul(_Clip, float4(place + (x * o.uv.x + y * o.uv.y) * size, 1.0));

                float3 to = normalize(_EyeO - place), out1 = normalize(place);
                float front = dot(to, face), near = 1.0 - k;
                // seen from inside it is a mirror full of sun; from outside only its waste heat
                float3 hot = float3(1.0, 0.60, 0.24) * (0.8 + 3.2 * pow(saturate(dot(reflect(-to, face), -out1)), 6.0));
                float3 back = float3(0.30, 0.055, 0.012) * (0.25 + 0.75 * h.y) + float3(0.05, 0.05, 0.07) * pow(1.0 - abs(front), 2.0);
                o.inner = front < 0.0 ? hot : back;
                o.edge = front < 0.0 ? hot * 1.4 : float3(1.0, 0.42, 0.10) * (0.35 + 1.4 * step(0.985, h.z));
                o.inner += float3(0.4, 0.8, 1.0) * near * 0.8;
                o.edge += float3(0.5, 0.9, 1.0) * (near * 1.5 + 2.0 * exp(-abs(since - land) * 3.0));
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float2 q = abs(i.uv);
                float r = max(q.y, q.x * 0.8660254 + q.y * 0.5) / 0.8660254, w = fwidth(r);
                return float4(lerp(i.inner, i.edge, smoothstep(0.80 - w, 0.86 + w, r)), 1.0);
            }
            ENDHLSL
        }

        // 6: things built in space: a ring round the world and lifts up to it, stations, pieces of the forge
        Pass
        {
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Varyings { float4 positionCS : SV_POSITION; float3 p : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; nointerpolation float4 kind : TEXCOORD3; };

            Varyings vert(uint v : SV_VertexID, uint id : SV_InstanceID)
            {
                Varyings o = (Varyings)0;
                o.positionCS = float4(0, 0, -1, -1);
                float4 h = Hash4(id * 31u + 3u), g = Hash4(id * 31u + 4u);
                float3 at, x, y = float3(0, 1, 0), z, size;
                float show;
                if (id < 256u)
                {
                    float a = (id + 0.5) / 256.0 * TAU - _Day;
                    x = float3(-sin(a), 0, cos(a)); z = float3(cos(a), 0, sin(a));
                    at = _Planet + z * 1.5;
                    size = float3(0.0172, 0.030, 0.008);
                    float lift = abs(frac((id + 0.5) / 256.0 * 6.0) - 0.5) * 2.0;      // it closes from the lifts outward
                    show = saturate((_Works * 1.7 - 0.6 - (1.0 - lift)) * 12.0);
                    o.kind = float4(0, h.xyz);
                }
                else if (id < 352u)
                {
                    uint k = (id - 256u) / 16u, j = (id - 256u) % 16u;
                    float a = k / 6.0 * TAU - _Day;
                    x = float3(-sin(a), 0, cos(a)); z = float3(cos(a), 0, sin(a));
                    at = _Planet + z * (1.0 + (j + 0.5) / 32.0);
                    size = float3(0.0022, 0.0022, 0.0157);
                    show = saturate(_Works * 40.0 - j);
                    o.kind = float4(1, h.xyz);
                }
                else if (id < 480u)
                {
                    float3 axis = normalize(float3(h.x - 0.5, 1.2, h.y - 0.5)), u = normalize(cross(axis, float3(1, 0, 0.3)));
                    float r = 1.12 + 1.1 * h.z * h.z, a = h.w * TAU + _T * 0.10 / r;
                    z = u * cos(a) + cross(axis, u) * sin(a);
                    at = _Planet + z * r;
                    x = normalize(cross(axis, z)); y = cross(z, x);
                    size = float3(0.004, 0.018, 0.0015) * (0.6 + 1.2 * g.x);
                    show = saturate(_Works * 160.0 - (id - 352.0));
                    o.kind = float4(2, h.xyz);
                }
                else
                {
                    float y1 = h.x * 2.0 - 1.0, a = h.y * TAU + _T * 0.05 * (0.5 + g.y);
                    z = float3(sqrt(1.0 - y1 * y1) * cos(a), y1 * 0.5, sqrt(1.0 - y1 * y1) * sin(a));
                    at = _Forge + z * lerp(1.8, 3.0 + 7.0 * h.z, saturate(_Swarm * 4.0));
                    x = normalize(cross(z, g.xyz - 0.5)); y = cross(z, x);
                    float s, c;
                    sincos(_T * (g.x - 0.5), s, c);
                    float3 t = x * c + y * s; y = y * c - x * s; x = t;
                    size = (0.05 + 0.32 * h.w * h.w) * (0.5 + g.xyz);
                    show = saturate(_Swarm * 30.0);
                    o.kind = float4(3, h.xyz);
                }
                if (show <= 0.0) return o;
                uint face = v / 6u, axis1 = face >> 1;
                float side = (face & 1u) ? 1.0 : -1.0;
                float2 q = Corner[v % 6u];
                float3 c1 = axis1 == 0u ? float3(side, q) : axis1 == 1u ? float3(q.x, side, q.y) : float3(q, side);
                float3 n1 = axis1 == 0u ? float3(side, 0, 0) : axis1 == 1u ? float3(0, side, 0) : float3(0, 0, side);
                o.p = at + (x * c1.x * size.x + y * c1.y * size.y + z * c1.z * size.z) * show;
                o.n = x * n1.x + y * n1.y + z * n1.z;
                o.uv = q;
                o.positionCS = mul(_Clip, float4(o.p, 1.0));
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float3 sun = normalize(-i.p), n = normalize(i.n), key = Sunlight();
                // the planet's shadow
                float3 q = i.p - _Planet;
                float b = dot(q, sun), dark = b < 0.0 ? smoothstep(0.98, 1.02, length(q - sun * b)) : 1.0;
                float3 lit = key * saturate(dot(n, sun)) * dark + 0.02;
                if (i.kind.x < 0.5)
                {
                    float seam = step(0.12, abs(i.uv.y)) , win = step(0.45, NoiseAt(float3(i.uv * float2(0.21, 0.37), i.kind.y * 9.0)).w);
                    return float4(float3(0.42, 0.44, 0.48) * lit + lerp(float3(0.35, 0.85, 1.0) * 2.2, float3(1.0, 0.75, 0.42) * win * 0.55, seam), 1.0);
                }
                if (i.kind.x < 1.5) return float4(float3(0.5, 0.9, 1.0) * (0.5 + 2.0 * step(0.93, frac(i.uv.y * 0.5 - _T * 1.2 + i.kind.y))), 1.0);
                if (i.kind.x < 2.5) return float4(float3(0.10, 0.14, 0.34) * lit * 2.0 + float3(1.0, 0.8, 0.5) * step(abs(i.uv.y), 0.12) * 1.5, 1.0);
                float crack = saturate(1.0 - abs(NoiseAt(i.p * 0.6 + i.kind.yzw).x - 0.5) * 10.0);
                return float4(float3(0.22, 0.16, 0.13) * lit + float3(1.0, 0.25, 0.04) * crack * 1.6, 1.0);
            }
            ENDHLSL
        }

        // 7: ships, drawn as short trails: to the moon, to the forge, out to the swarm, and away for good
        Pass
        {
            ZWrite Off
            ZTest LEqual
            Blend One One

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; nointerpolation float3 col : TEXCOORD1; };

            float3 Way(uint id, float4 h, float4 g, float k)
            {
                float3 odd = normalize(h.xyz - 0.5 + 1e-4);
                if (id < 1500u) { float3 a = _Planet + odd * 1.08, b = _Moon + g.xyz * 0.3 - 0.15; return lerp(a, b, k) + (cross(odd, float3(0, 1, 0)) * 0.5 + float3(0, 0.15, 0)) * k * (1.0 - k) * 2.0; }
                if (id < 3500u) return lerp(_Planet + odd * 1.6, _Forge + odd * 2.8, k) + float3(0.0, 9.0 * (h.x - 0.5), 0.0) * 4.0 * k * (1.0 - k) + normalize(_Planet) * 60.0 * k * (1.0 - k) * h.y;
                if (id < 6500u) { float3 b, along; Orbit((id * 2654435u) % uint(max(_Swarm, 0.05) * PANELS), _T, b, along); return lerp(_Forge + odd * 2.5, b, k) + odd * 22.0 * k * (1.0 - k); }
                float y = h.x * 2.0 - 1.0, a = h.y * TAU + k * 0.5;
                return float3(sqrt(1.0 - y * y) * cos(a), y * 0.75, sqrt(1.0 - y * y) * sin(a)) * 50.0 * pow(10.0, k * 3.6);
            }

            Varyings vert(uint v : SV_VertexID, uint id : SV_InstanceID)
            {
                Varyings o = (Varyings)0;
                o.positionCS = float4(0, 0, -1, -1);
                float4 h = Hash4(id * 41u + 3u), g = Hash4(id * 41u + 4u);
                float on, speed, size, trail = 0.02;
                float3 c = float3(0.55, 0.85, 1.0);
                if (id < 1500u) { on = 0.5 * smoothstep(0.9, 1.5, _Age) * smoothstep(4.0, 3.0, _Age); speed = 0.10; size = 0.0035; c = lerp(c, float3(1.0, 0.7, 0.35), step(0.5, h.w)); }
                else if (id < 3500u) { on = smoothstep(1.6, 2.1, _Age) * smoothstep(4.0, 3.4, _Age); speed = 0.05; size = 0.10; trail = 0.012; }
                else if (id < 6500u) { on = saturate(_Swarm * 20.0) * smoothstep(4.0, 3.2, _Age); speed = 0.16; size = 0.10; c = float3(1.0, 0.65, 0.30); }
                else { on = smoothstep(2.85, 3.05, _Age) * smoothstep(4.3, 3.9, _Age); speed = 0.09; size = 0.0; trail = 0.018; }
                if (on <= h.w) return o;
                float k = frac(g.w + _T * speed * (0.7 + 0.6 * g.x));
                if (id < 3500u && (id & 1u)) k = 1.0 - k;                        // half of them are coming home
                float3 p = Way(id, h, g, k), q = Way(id, h, g, saturate(k - ((id < 3500u && (id & 1u)) ? -trail : trail)));
                float4 a = mul(_Clip, float4(p, 1.0)), b = mul(_Clip, float4(q, 1.0));
                if (a.w <= 0.0 || b.w <= 0.0) return o;
                const float2 wide = float2(HALF_W, HALF_H);
                float2 sa = a.xy / a.w * wide, sb = b.xy / b.w * wide, dir = sa - sb;
                float len = length(dir);
                dir = len > 0.01 ? dir / len : float2(1, 0);
                if (len > 160.0) sb = sa - dir * 160.0;
                float want = size * HALF_H * abs(_Lens.y) / a.w, r = clamp(want, 1.0, 2.2);
                float2 e = Corner[v];
                float2 at = (e.x > 0.0 ? sa + dir * r : sb - dir * r) + float2(-dir.y, dir.x) * e.y * r;
                o.positionCS = float4(at / wide * a.w, a.z, a.w);
                o.uv = e;
                o.col = c * smoothstep(0.0, 0.04, k) * smoothstep(1.0, 0.95, k) * (0.45 + 1.6 * h.w * h.w);
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float head = saturate(i.uv.x * 0.5 + 0.5);
                return float4(i.col * (1.0 - i.uv.y * i.uv.y) * (head * head * 0.6 + 1.4 * pow(head, 12.0)), 0.0);
            }
            ENDHLSL
        }

        // 8: the lens: glare round the star
        Pass
        {
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma vertex FullVert
            #pragma fragment frag

            Texture2D<float4> _Scene;

            half4 frag(Full i) : SV_Target
            {
                float3 col = _Scene.SampleLevel(sampler_LinearClamp, i.uv, 0).rgb;
                float z = dot(-_EyeO, _EyeZ);
                if (z > 0.0 && _Power < 5.0)
                {
                    float3 to = -_EyeO / z;
                    float2 at = float2(dot(to, _EyeX) / dot(_EyeX, _EyeX), dot(to, _EyeY) / dot(_EyeY, _EyeY));
                    float big = STAR_R / z / length(_EyeY), seen = 0.0;
                    for (int k = 0; k < 16; k++)                                  // how much of the star is in view
                    {
                        float a = k * 2.39996, r = sqrt((k + 0.5) / 16.0) * 0.9 * big;
                        float2 q = at + float2(cos(a) * 0.5625, sin(a)) * r;
                        if (all(abs(q) < 1.0)) seen += saturate(dot(_Scene.SampleLevel(sampler_LinearClamp, q * 0.5 + 0.5, 0).rgb, 0.12)) / 16.0;
                    }
                    float2 d = (i.uv * 2.0 - 1.0 - at) * float2(1.7778, 1.0);
                    float r = length(d) / max(big, 0.02), a = atan2(d.y, d.x);
                    float spike = 0.6 + 0.4 * pow(abs(cos(a * 3.0)), 24.0) + 0.10 * sin(a * 23.0) * sin(a * 11.0 + 1.0);
                    col += float3(1.0, 0.60, 0.28) * seen * spike * (0.55 / (1.0 + r * r * 0.45) + 0.05 / (1.0 + r * 0.5)) * smoothstep(5.0, 4.0, _Power);
                    col += float3(0.35, 0.55, 1.0) * seen * 0.16 * exp(-abs(d.y) / 0.006) * exp(-abs(d.x) * 1.6);
                }
                return half4(min(col, 30.0), 1.0);
            }
            ENDHLSL
        }
    }
}
