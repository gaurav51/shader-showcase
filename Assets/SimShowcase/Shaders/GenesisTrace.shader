// Draws the world of Genesis.compute: rays walk the land's height field, bend into the water, and
// gather cloud, smoke, rain and shafts of light on the way.
Shader "SimShowcase/GenesisTrace"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "SimCommon.hlsl"
            #include "GenesisCommon.hlsl"

            float3 _EyeO, _EyeX, _EyeY, _EyeZ;       // camera in cells; X and Y reach the picture's edge
            float3 _Sun;                             // the real sun, even when it is down
            float3 _Bolt;                            // lightning: where, and how bright
            float _Fire;                             // how hard the volcano is throwing sparks
            StructuredBuffer<float4> _Mouths;        // 1 = the volcano

            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(uint id : SV_VertexID)
            {
                Varyings o;
                o.positionCS = GetFullScreenTriangleVertexPosition(id);
                o.uv = GetFullScreenTriangleTexCoord(id);
                return o;
            }

            float Grain(float2 p) { return frac(52.9829189 * frac(dot(p, float2(0.06711056, 0.00583715)))); }

            float4 Relief(float2 c) { return _Relief.SampleLevel(sampler_LinearClamp, c / SPAN, 0); }

            float3 Heaven(float3 d)
            {
                float day = smoothstep(-0.12, 0.3, _Sun.y), dusk = exp(-_Sun.y * _Sun.y * 22.0);
                float up = abs(d.y);
                float3 c = lerp(float3(0.20, 0.40, 0.72), float3(0.03, 0.09, 0.30), smoothstep(0.0, 0.65, up)) * day;
                c *= d.y < 0.0 ? lerp(1.0, 0.35, smoothstep(0.0, -0.7, d.y)) : 1.0;
                c += lerp(float3(0.012, 0.020, 0.055), float3(0.003, 0.005, 0.018), smoothstep(0.0, 0.7, up));
                float toward = dot(normalize(d.xz + 1e-4), normalize(_Sun.xz)) * 0.5 + 0.5;
                c += dusk * float3(1.0, 0.36, 0.13) * exp(-up * 4.5) * (0.12 + 0.88 * toward * toward) * 0.75;
                c += dusk * float3(0.45, 0.12, 0.38) * exp(-abs(up - 0.25) * 5.0) * 0.18;
                float s = saturate(dot(d, _Sun));
                c += float3(1.0, 0.78, 0.5) * (pow(s, 1400.0) * 30.0 + pow(s, 40.0) * 0.30) * smoothstep(-0.12, 0.0, _Sun.y);
                float m = saturate(dot(d, _Light) * _Night);
                c += float3(0.7, 0.8, 1.0) * (smoothstep(0.99945, 0.99965, m) * 2.2 + pow(m, 160.0) * 0.12);

                float3 q = d * 210.0;
                float3 cell = floor(q);
                float4 h = Hash4(uint(int(cell.x) + 512) + uint(int(cell.y) + 512) * 1031u + uint(int(cell.z) + 512) * 1062347u);
                float star = smoothstep(0.42, 0.0, length(frac(q) - 0.3 - 0.4 * h.xyz)) * step(0.985, h.w);
                float off = dot(d, normalize(float3(0.4, 0.55, -0.7))) * 3.2, band = exp(-off * off);
                float dust = _Noise.SampleLevel(sampler_LinearRepeat, d * 0.7, 0).a;
                float dark = 1.0 - smoothstep(-0.18, 0.12, _Sun.y);
                c += dark * (star * lerp(float3(1.0, 0.75, 0.5), float3(0.6, 0.8, 1.0), h.x) * (0.4 + 2.2 * h.y * h.y) + band * smoothstep(0.35, 0.75, dust) * float3(0.10, 0.085, 0.16));
                return c;
            }

            // the slab's cut faces: beds of rock over a buried fire
            float3 Cut(float3 p, float3 n)
            {
                float3 q = float3(p.x + p.z, p.y, p.x - p.z);
                float fold = _Noise.SampleLevel(sampler_LinearRepeat, q / float3(700.0, 420.0, 700.0), 0).a;
                float fine = _Noise.SampleLevel(sampler_LinearRepeat, q / 90.0, 0).a;
                float bed = p.y * 0.11 + fold * 9.0;
                float k = frac(bed), id = floor(bed);
                float4 h = Hash4(uint(int(id) + 4096));
                float3 c = lerp(float3(0.30, 0.19, 0.13), float3(0.46, 0.36, 0.27), h.x);
                c = lerp(c, float3(0.24, 0.22, 0.23), h.y * 0.7) * (0.65 + 0.5 * fine) * (0.7 + 0.3 * smoothstep(0.0, 0.12, k));
                float light = saturate(dot(n, _Light)) * 0.8;
                float3 lit = c * (_LightCol * light + _Ambient * 0.8);
                float2 mid = p.xz - _Mouths[1].xz;
                float heat = smoothstep(BASE_Y + 46.0, BASE_Y - 6.0, p.y + (fold - 0.5) * 60.0);
                float crack = _Noise.SampleLevel(sampler_LinearRepeat, q / 150.0 + float3(0.0, -_T * 0.012, 0.0), 0).g;
                lit += heat * (pow(saturate(crack * 1.5), 3.0) * 2.4 + 0.10) * lerp(float3(1.0, 0.13, 0.015), float3(1.0, 0.5, 0.1), heat * crack);
                return lit;
            }

            float3 Land(float3 p, float3 rd, float dist)
            {
                float2 uv = p.xz / SPAN;
                float4 r = Relief(p.xz), sl = _Slope.SampleLevel(sampler_LinearClamp, uv, 0), m = _Matter.SampleLevel(sampler_LinearClamp, uv, 0);
                float steep = length(sl.xy);
                float n1 = _Noise.SampleLevel(sampler_LinearRepeat, float3(uv * 26.0, 0.3), 0).a, n2 = _Noise.SampleLevel(sampler_LinearRepeat, float3(uv * 5.0, 0.8), 0).a;
                float3 n = normalize(float3(-sl.x, 1.0, -sl.y));

                float beds = 0.5 + 0.5 * sin(p.y * 0.42 + n2 * 22.0);
                float3 rock = lerp(float3(0.20, 0.145, 0.115), float3(0.36, 0.295, 0.245), beds * 0.28 + n1 * 0.55);
                rock = lerp(rock, float3(0.34, 0.33, 0.34), smoothstep(90.0, 170.0, p.y));
                float3 c = lerp(float3(0.42, 0.33, 0.21), rock, smoothstep(0.25, 0.8, steep));
                c = lerp(c, float3(0.80, 0.68, 0.46), smoothstep(5.5, 1.0, abs(p.y - _Sea)) * smoothstep(0.7, 0.3, steep) * 0.9);
                float grass = saturate(m.r * 2.0), tree = saturate(m.r * 2.0 - 1.0);
                c = lerp(c, lerp(float3(0.30, 0.34, 0.09), float3(0.13, 0.31, 0.06), n2), grass * 0.92);
                c = lerp(c, lerp(float3(0.035, 0.14, 0.035), float3(0.11, 0.24, 0.045), n1 * 1.4 - 0.2), tree);

                float3 shine = 0.0;
                int2 at = clamp(int2(floor(p.xz + 0.5)), 0, N - 1);
                float4 h;
                float house = House(at, _Matter[clamp(int2(uint2(at) / uint(LOT)) * LOT + LOT / 2, 0, N - 1)].a, h);
                if (m.a > 0.05) c = lerp(c, float3(0.40, 0.36, 0.30), smoothstep(0.1, 0.7, m.a) * 0.75);
                if (house > 0.8)
                {
                    float3 roof = h.y < 0.55 ? float3(0.52, 0.16, 0.08) : h.y < 0.8 ? float3(0.20, 0.25, 0.33) : float3(0.60, 0.42, 0.22);
                    c = steep > 1.1 ? float3(0.78, 0.71, 0.60) : roof;
                    float lamp = step(0.25, h.z) * _Night;
                    float window = step(0.35, frac(p.y * 0.42)) * step(0.35, frac((p.x + p.z) * 0.37));
                    shine = lerp(float3(1.0, 0.42, 0.10), float3(1.0, 0.66, 0.28), h.x) * lamp * (steep > 0.9 ? 4.5 * window : 0.16);
                }
                c = lerp(c, float3(0.52, 0.56, 0.63), smoothstep(0.25, 0.75, m.b + (n1 - 0.5) * 0.4));

                float glow = saturate(m.g * 2.5);
                if (glow > 0.01)
                {
                    float2 q = p.xz / 60.0;
                    float crust = _Noise.SampleLevel(sampler_LinearRepeat, float3(q, _T * 0.05), 0).g;
                    float hot = saturate(glow * 1.15 - 0.75 * smoothstep(0.35, 0.8, crust) * (1.0 - 0.6 * saturate(m.g * 0.25)));
                    shine += hot * hot * lerp(float3(1.6, 0.16, 0.01), float3(4.2, 1.7, 0.35), hot * hot);
                    c = lerp(c, float3(0.045, 0.035, 0.035), glow);
                }

                float sun = saturate(dot(n, _Light)) * r.b;
                float3 light = _LightCol * sun + _Ambient * r.a * (0.55 + 0.45 * n.y);
                light += _Glow.SampleLevel(sampler_LinearClamp, uv, 0).rgb * r.a * 1.8;
                float2 b = p.xz - _Bolt.xy;
                light += float3(0.7, 0.8, 1.2) * _Bolt.z * exp(-dot(b, b) / 26000.0) * 1.5;
                float back = pow(saturate(dot(rd, _Light)), 3.0) * tree * r.b;
                return c * light + shine + float3(0.20, 0.32, 0.05) * back * _LightCol * 0.25;
            }

            float3 Mirror(float3 p, float3 rd)
            {
                rd.y = max(rd.y, 0.02);
                float3 c = Heaven(rd);
                float t = 3.0;
                for (int k = 0; k < 26; k++)
                {
                    float3 q = p + rd * t;
                    if (any(q.xz < 0.0) || any(q.xz > SPAN) || q.y > CLOUD_LO) break;
                    if (q.y < Relief(q.xz).r) return Land(q, rd, t);
                    t *= 1.22;
                }
                float3 q = p + rd * ((CLOUD_LO + 20.0 - p.y) / rd.y);
                bool over = all(q.xz > 0.0) && all(q.xz < SPAN);
                float cloud = over ? smoothstep(0.3, 0.9, Cover(q.xz)) : 0.0;
                return lerp(c, _LightCol * 0.22 + _Ambient, cloud * 0.8);
            }

            float Cloud(float3 p, bool fine)
            {
                float cover = Cover(p.xz);
                if (cover < 0.03) return 0.0;
                float h = (p.y - CLOUD_LO) / (CLOUD_HI - CLOUD_LO);
                float shape = smoothstep(0.0, 0.14, h) * smoothstep(0.35 + 0.65 * cover, 0.15 + 0.2 * cover, h);
                float3 q = (p - float3(_Drift.x, 0.0, _Drift.y)) / 330.0;
                float d = _Noise.SampleLevel(sampler_LinearRepeat, q, 0).r * shape - (1.0 - cover) * 0.85;
                if (fine && d > -0.05) d -= (1.0 - _Noise.SampleLevel(sampler_LinearRepeat, q * 3.7 + float3(0, -_T * 0.01, 0), 0).b) * 0.24;
                return saturate(d * 2.6) * smoothstep(0.02, 0.2, cover);
            }

            // cloud in front of the eye: colour, and how much still gets through
            float4 Clouds(float3 ro, float3 rd, float t0, float t1, float grain)
            {
                float a = (CLOUD_LO - ro.y) / rd.y, b = (CLOUD_HI - ro.y) / rd.y;
                t0 = max(t0, min(a, b));
                t1 = min(t1, max(a, b));
                float4 sum = float4(0, 0, 0, 1);
                if (t1 <= t0) return sum;
                const int steps = 34;
                float dt = min((t1 - t0) / steps, 16.0), t = t0 + dt * grain;
                float mu = dot(rd, _Light);
                float phase = lerp(0.75, 2.6 * pow(saturate(mu * 0.5 + 0.5), 6.0), 0.45);
                for (int k = 0; k < steps && t < t1; k++, t += dt)
                {
                    float3 p = ro + rd * t;
                    float d = Cloud(p, true);
                    if (d < 0.01) continue;
                    float thick = 0.0;
                    for (int s = 1; s <= 4; s++) thick += Cloud(p + _Light * (s * 9.0), false);
                    float beam = max(exp(-thick * 0.85), 0.35 * exp(-thick * 0.22)) * (1.0 - 0.7 * exp(-d * 6.0) * saturate(0.6 - mu));
                    float h = (p.y - CLOUD_LO) / (CLOUD_HI - CLOUD_LO);
                    float3 c = _LightCol * beam * phase * 0.95 + _Ambient * (0.45 + 0.75 * h);
                    c += _Glow.SampleLevel(sampler_LinearClamp, p.xz / SPAN, 0).rgb * (1.0 - h) * 0.55;
                    float2 z = p.xz - _Bolt.xy;
                    c += float3(0.75, 0.82, 1.3) * _Bolt.z * exp(-dot(z, z) / 5000.0) * (0.3 + 1.3 * thick / (1.0 + thick));
                    float keep = exp(-d * dt * 0.085);
                    sum.rgb += sum.a * (1.0 - keep) * c;
                    sum.a *= keep;
                    if (sum.a < 0.02) break;
                }
                return sum;
            }

            // everything thin: haze with shafts of light, rain under the clouds, smoke, steam
            float4 Vapour(float3 ro, float3 rd, float t0, float t1, float grain)
            {
                float4 sum = float4(0, 0, 0, 1);
                float a = (CLOUD_HI - ro.y) / rd.y;
                if (rd.y < 0.0) t0 = max(t0, a); else t1 = min(t1, a);
                if (t1 <= t0) return sum;
                const int steps = 24;
                float dt = (t1 - t0) / steps, t = t0 + dt * grain;
                float mu = dot(rd, _Light);
                for (int k = 0; k < steps; k++, t += dt)
                {
                    float3 p = ro + rd * t;
                    float4 sky = _Sky.SampleLevel(sampler_LinearClamp, p.xz / SPAN, 0);
                    float beam = 1.0;
                    if (p.y < CLOUD_LO) beam = exp(-3.0 * smoothstep(0.25, 0.8, Cover(p.xz + _Light.xz / max(_Light.y, 0.15) * (CLOUD_LO + 15.0 - p.y))));
                    float haze = 0.00026 * exp(-max(p.y - _Sea, 0.0) * 0.011);
                    float wet = p.y < CLOUD_LO + 8.0 ? smoothstep(0.72, 1.0, sky.r) : 0.0;
                    if (wet > 0.0)
                    {
                        float streak = _Noise.SampleLevel(sampler_LinearRepeat, float3(p.x / 60.0 + p.y / 700.0, p.y / 900.0 + _T * 0.55, p.z / 60.0), 0).a;
                        wet *= 0.0034 * smoothstep(0.35, 0.65, streak);
                    }
                    float wide = 16.0 + 0.10 * abs(sky.a - 60.0), off = (p.y - sky.a) / wide;
                    float body = exp(-off * off);
                    if (body * (sky.g + sky.b) > 0.004) body *= smoothstep(0.25, 0.75, _Noise.SampleLevel(sampler_LinearRepeat, p / 110.0 - float3(_T * 0.10, _T * 0.16, _T * 0.05), 0).g);
                    float ash = sky.g * body * 0.055, steam = sky.b * body * 0.045;
                    float3 glow = _Glow.SampleLevel(sampler_LinearClamp, p.xz / SPAN, 0).rgb * exp(-max(p.y - 60.0, 0.0) * 0.008);
                    float3 lit = _LightCol * beam;
                    float3 c = haze * (lit * (0.5 + 2.2 * pow(saturate(mu), 5.0)) + _Ambient * 0.8 + glow * 1.2)
                             + wet * (lit * 0.35 + _Ambient * 1.5 + glow * 0.3)
                             + ash * (float3(0.13, 0.115, 0.11) * (lit + _Ambient * 1.4) + glow * 0.55)
                             + steam * (lit * 0.6 + _Ambient * 1.3 + glow * 0.5);
                    float all = haze + wet + ash + steam, keep = exp(-all * dt);
                    sum.rgb += sum.a * c / max(all, 1e-6) * (1.0 - keep);
                    sum.a *= keep;
                }
                return sum;
            }

            float3 Sparks(float3 ro, float3 rd, float t1)
            {
                float3 mouth = _Mouths[1].xyz, sum = 0.0;
                float3 m = mouth + float3(0, 30, 0) - ro;
                if (_Fire < 0.01 || length(cross(m, rd)) > 130.0) return sum;
                for (uint k = 0; k < 64; k++)
                {
                    float clock = _T * (0.42 + 0.2 * frac(k * 0.618)) + k * 0.37;
                    float4 h = Hash4(k + uint(clock) * 131u);
                    float age = frac(clock) * 2.0;
                    float3 v = float3((h.x - 0.5) * 46.0, 62.0 + 62.0 * h.y, (h.z - 0.5) * 46.0);
                    float3 p = mouth + v * age - float3(0, 48.0 * age * age, 0);
                    float t = dot(p - ro, rd);
                    if (t < 0.0 || t > t1 + 3.0) continue;
                    float3 d = ro + rd * t - p;
                    float size = 0.5 + 1.1 * h.w;
                    sum += lerp(float3(3.0, 0.5, 0.05), float3(4.0, 2.2, 0.7), h.w) * (1.0 - age * 0.45) * size / (size + dot(d, d) * 1.8 / size) * smoothstep(60.0, 0.0, dot(d, d));
                }
                return sum * _Fire;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 s = i.uv * 2.0 - 1.0;
                float3 rd = normalize(_EyeZ + _EyeX * s.x + _EyeY * s.y), ro = _EyeO;
                rd = abs(rd) < 1e-5 ? 1e-5 : rd;
                float3 first = rd;
                float grain = Grain(i.positionCS.xy);

                float3 lo = float3(0.0, BASE_Y, 0.0), hi = float3(SPAN, CLOUD_HI, SPAN);
                float3 a = (lo - ro) / rd, b = (hi - ro) / rd, n0 = min(a, b), f0 = max(a, b);
                float t0 = max(max(max(n0.x, n0.y), n0.z), 0.0), t1 = min(min(f0.x, f0.y), f0.z);
                float3 col = 0.0;
                if (t1 <= t0) return half4(Heaven(rd), 1.0);

                float3 p = ro + rd * (t0 + 0.01), through = 1.0;
                float4 r = Relief(p.xz);
                float stop = t1;                      // where the air in front of the eye ends
                bool done = false, wet = false, dipped = false;
                float3 side = t0 == n0.x ? float3(-sign(rd.x), 0, 0) : t0 == n0.y ? float3(0, -sign(rd.y), 0) : float3(0, 0, -sign(rd.z));
                if (p.y < r.r)
                {
                    col = Cut(p, side);
                    stop = t0;
                    done = true;
                }
                else if (p.y < r.g)
                {
                    // into the sea through its cut face
                    float F = 0.03 + 0.97 * pow(1.0 - saturate(-dot(side, rd)), 5.0);
                    col += F * Heaven(reflect(rd, side));
                    through *= 1.0 - F;
                    wet = dipped = true;
                    stop = t0;
                }

                float t = 0.0, last = 0.0, depth = 0.0;
                float3 at = p;
                [loop] for (int k = 0; k < 230 && !done; k++)
                {
                    float3 q = at + rd * t;
                    if (any(q.xz < 0.0) || any(q.xz > SPAN) || q.y > CLOUD_HI || q.y < BASE_Y) break;
                    r = Relief(q.xz);
                    if (q.y < r.r)
                    {
                        float u = last, v = t;
                        [unroll] for (int j = 0; j < 5; j++) { float m = 0.5 * (u + v); float3 z = at + rd * m; if (z.y < Relief(z.xz).r) v = m; else u = m; }
                        q = at + rd * v;
                        if (wet) depth += v;
                        else if (!dipped) stop = t0 + v;
                        float3 keep = exp(-float3(0.095, 0.030, 0.017) * depth);
                        float3 sun = (_LightCol * 0.5 + _Ambient) * Relief(q.xz).a;
                        col += through * (Land(q, rd, v) * keep + (1.0 - keep) * float3(0.004, 0.060, 0.150) * sun);
                        done = true;
                        break;
                    }
                    if (!wet && !dipped && q.y < r.g)
                    {
                        float u = last, v = t;
                        [unroll] for (int j = 0; j < 5; j++) { float m = 0.5 * (u + v); float3 z = at + rd * m; if (z.y < Relief(z.xz).g) v = m; else u = m; }
                        q = at + rd * v;
                        stop = t0 + v;
                        r = Relief(q.xz);
                        float4 sl = _Slope.SampleLevel(sampler_LinearClamp, q.xz / SPAN, 0);
                        float deep = r.g - r.r;
                        float2 w = _Noise.SampleLevel(sampler_LinearRepeat, float3(q.xz / 74.0 + _T * 0.02, _T * 0.05), 0).ga
                                 + _Noise.SampleLevel(sampler_LinearRepeat, float3(q.zx / 31.0 - _T * 0.03, _T * 0.09), 0).ag - 1.0;
                        float calm = saturate(deep * 0.2) / (1.0 + stop * 0.0006);
                        float2 g = clamp(sl.zw, -1.5, 1.5) + w * 0.12 * calm;
                        float3 n = normalize(float3(-g.x, 1.0, -g.y));
                        float cosine = saturate(-dot(n, rd)), F = 0.02 + 0.98 * pow(1.0 - cosine, 5.0);
                        float2 uv = q.xz / SPAN;

                        // sea ice, then foam where water breaks on a shore or falls
                        float cold = saturate(_Matter.SampleLevel(sampler_LinearClamp, uv, 0).b);
                        float floes = _Noise.SampleLevel(sampler_LinearRepeat, float3(uv * 7.0, 0.2), 0).g;
                        float ice = smoothstep(0.35, 0.75, cold) * smoothstep(0.30, 0.38, floes);
                        float churn = _Noise.SampleLevel(sampler_LinearRepeat, float3(q.xz / 24.0, _T * 0.35), 0).b;
                        float foam = smoothstep(0.22, 0.8, length(sl.zw)) * smoothstep(0.25, 0.6, churn + 0.15);
                        float lap = 0.5 + 0.5 * sin(deep * 1.9 + _T * 1.8 + churn * 4.0);
                        foam = max(foam, smoothstep(3.2, 0.3, deep) * smoothstep(0.55, 0.9, lap) * smoothstep(1.5, 0.5, abs(r.g - _Sea)) * 0.85);
                        float white = saturate(max(foam * 0.85, ice));
                        float3 sun = _LightCol * saturate(dot(n, _Light)) * r.b + _Ambient + _Glow.SampleLevel(sampler_LinearClamp, uv, 0).rgb;
                        col += white * lerp(float3(0.70, 0.77, 0.81), float3(0.38, 0.47, 0.54) * (0.75 + 0.5 * churn), ice) * sun;
                        through *= 1.0 - white;

                        float3 up = reflect(rd, n);
                        col += through * F * Mirror(q, up);
                        float spark = saturate(dot(normalize(_Light - rd), n));
                        col += through * _LightCol * r.b * pow(spark, 600.0) * 1.3;
                        through *= 1.0 - F;
                        rd = refract(rd, n, 1.0 / 1.33);
                        rd = abs(rd) < 1e-5 ? 1e-5 : rd;
                        wet = dipped = true;
                        at = q;
                        t = last = 0.0;
                        t = 0.4;
                        continue;
                    }
                    if (wet && q.y > r.g + 0.5)
                    {
                        depth += t;                   // out through the surface from below, seen through the cut face
                        at = q;
                        t = last = 0.0;
                        wet = false;
                    }
                    last = t;
                    float gap = wet ? q.y - r.r : q.y - max(r.r, dipped ? r.r : r.g);
                    t += max(gap * 0.42, 0.45 + (t0 + t) * 0.0004);
                }
                if (!done)
                {
                    if (wet) depth += t;
                    float3 keep = exp(-float3(0.095, 0.030, 0.017) * depth);
                    col += through * (Heaven(rd) * keep + (1.0 - keep) * float3(0.004, 0.060, 0.150) * (_LightCol * 0.5 + _Ambient));
                }

                col += Sparks(ro, first, stop);
                float4 thin = Vapour(ro, first, t0, stop, grain);
                float4 thick = Clouds(ro, first, t0, stop, grain);
                bool above = ro.y > CLOUD_LO;
                col = above ? (col * thin.a + thin.rgb) * thick.a + thick.rgb : (col * thick.a + thick.rgb) * thin.a + thin.rgb;
                return half4(min(col, 40.0), 1.0);
            }
            ENDHLSL
        }
    }
}
