// Ray traces the tank. Each pixel's ray walks the density volume; where it meets the surface it
// splits: the reflection goes to the sky, the refraction carries on, and may cross in and out of
// the water several times. Water swallows red first, foam scatters white, jelly glows through.
Shader "SimShowcase/TankTrace"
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
            #include "TankCommon.hlsl"

            Texture2D<float4> _Caustics;
            float3 _EyeO, _EyeX, _EyeY, _EyeZ;       // camera in cells; X and Y reach the picture's edge
            float _Seed;

            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(uint id : SV_VertexID)
            {
                Varyings o;
                o.positionCS = GetFullScreenTriangleVertexPosition(id);
                o.uv = GetFullScreenTriangleTexCoord(id);
                return o;
            }

            float Hash(float2 p)
            {
                float3 q = frac(p.xyx * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float3 Sky(float3 d)
            {
                float up = saturate(d.y);
                float3 c = lerp(float3(0.10, 0.26, 0.58), float3(0.05, 0.10, 0.34), smoothstep(0.0, 0.42, up));
                c = lerp(c, float3(0.02, 0.04, 0.14), smoothstep(0.35, 1.0, up)) * 0.55;
                // a long soft window overhead, for the water to carry
                float2 w = d.xz / max(d.y, 0.05);
                c += float3(1.5, 1.6, 1.8) * smoothstep(0.62, 0.45, abs(w.x + 0.7)) * smoothstep(1.5, 1.2, abs(w.y - 0.3)) * smoothstep(0.1, 0.3, d.y) * 0.9;
                float s = saturate(dot(d, SUN_DIR));
                float west = saturate(dot(normalize(d.xz + 1e-4), normalize(SUN_DIR.xz)) * 0.5 + 0.5);
                c += float3(0.85, 0.34, 0.20) * west * west * exp(-up * 5.0) * 0.5;        // the last of the sunset
                c += float3(1.0, 0.8, 0.55) * (pow(s, 900.0) * 28.0 + pow(s, 24.0) * 0.35);
                return c;
            }

            float3 Floor(float3 p, float3 rd, float dist)
            {
                float2 q = p.xz;
                bool inside = all(q > BOX_MIN.xz) && all(q < BOX_MAX.xz);
                float size = inside ? 6.14 : 24.0;
                float2 g = (q - BOX_MIN.xz) / size;
                float2 cell = floor(g), e = abs(frac(g) - 0.5);
                float soft = 0.012 + dist * 0.00020;
                float line1 = smoothstep(0.485 - soft, 0.485 + soft, max(e.x, e.y));
                float h = Hash(cell + 7.0);
                float3 tile = inside ? lerp(float3(0.52, 0.70, 0.74), float3(0.72, 0.84, 0.85), h) : lerp(float3(0.055, 0.06, 0.085), float3(0.085, 0.09, 0.12), h);
                if (inside && h > 0.86) tile = float3(0.08, 0.34, 0.50);
                tile = lerp(tile, tile * 0.35, line1);
                float2 uv = (q - PATCH_MIN) / PATCH_SIZE;
                float2 edge = smoothstep(0.0, 0.03, uv) * smoothstep(1.0, 0.97, uv);
                float3 sun = lerp(1.0, _Caustics.SampleLevel(sampler_LinearClamp, uv, 0).rgb, edge.x * edge.y);
                float3 c = tile * (sun * float3(1.25, 1.02, 0.78) + float3(0.16, 0.20, 0.32));
                if (!inside) c += Sky(float3(rd.x, -rd.y, rd.z)) * (0.04 + 0.96 * pow(1.0 + rd.y, 5.0)) * (1.0 - line1);
                return lerp(Sky(normalize(float3(rd.x, 0.02, rd.z))), c, exp(-max(dist - 120.0, 0.0) * 0.0045));
            }

            float3 World(float3 ro, float3 rd)
            {
                float3 c = Sky(rd);
                if (rd.y < -1e-3)
                {
                    float t = (FLOOR_Y - ro.y) / rd.y;
                    c = Floor(ro + rd * t, rd, t + length(ro - _EyeO));
                }
                return c;
            }

            float3 Jelly(float3 p, float3 rd)
            {
                const float e = 0.8;
                float3 n = -normalize(float3(Vol(p + float3(e, 0, 0)).g - Vol(p - float3(e, 0, 0)).g,
                                             Vol(p + float3(0, e, 0)).g - Vol(p - float3(0, e, 0)).g,
                                             Vol(p + float3(0, 0, e)).g - Vol(p - float3(0, 0, e)).g) + 1e-5);
                float4 v = Vol(p - n * 0.6);
                float3 base = Hue(v.b / max(v.g, 1e-3));
                base *= lerp(1.0, 0.02, smoothstep(0.35, 0.65, v.a / max(v.g, 1e-3)));
                float thin = 1.0 - saturate(Vol(p + SUN_DIR * 4.0).g * 0.6 + Vol(p + SUN_DIR * 9.0).g * 0.4);
                float wrap = saturate(dot(n, SUN_DIR) * 0.65 + 0.35);
                float rim = pow(1.0 - saturate(dot(n, -rd)), 3.0);
                float3 c = base * (wrap * (0.35 + 0.65 * thin) * float3(1.35, 1.12, 0.90) + float3(0.20, 0.24, 0.34) * (0.6 + 0.4 * n.y));
                c += base * base * thin * 0.22;                                  // light soaking through
                float3 r = reflect(rd, n);
                c += Sky(r.y < 0.0 ? float3(r.x, -r.y * 0.2, r.z) : r) * (0.04 + 0.5 * rim) * 0.6;
                c += pow(saturate(dot(r, SUN_DIR)), 90.0) * 1.6;
                return c;
            }

            // glass: a faint sheen, brighter along the edges
            float3 Glass(float3 p, float3 rd)
            {
                float3 lo = abs(p - BOX_MIN), hi = abs(BOX_MAX - p);
                float3 d = min(lo, hi);
                float a = min(d.x, min(d.y, d.z)), c = max(d.x, max(d.y, d.z)), b = d.x + d.y + d.z - a - c;
                float edge = smoothstep(0.42, 0.18, b);
                float3 n = a == d.x ? float3(1, 0, 0) : a == d.y ? float3(0, 1, 0) : float3(0, 0, 1);
                float f = 0.03 + 0.6 * pow(1.0 - abs(dot(n, rd)), 5.0);
                float3 r = reflect(rd, n);
                return (a == d.y ? 0.0 : f * Sky(float3(r.x, abs(r.y), r.z)) * 0.5) + edge * float3(0.35, 0.50, 0.60) * 0.8;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 s = i.uv * 2.0 - 1.0;
                float3 rd = normalize(_EyeZ + _EyeX * s.x + _EyeY * s.y);
                float3 ro = _EyeO;
                float3 col = 0, through = 1.0;

                float2 box = HitBox(ro, rd);
                if (box.x > box.y || box.y < 0.0) return half4(World(ro, rd), 1.0);
                if (box.x > 0.0) col += Glass(ro + rd * box.x, rd);

                const float dt = 0.62;
                float3 p = ro + rd * (max(box.x, 0.0) + 0.02);
                bool wet = false;
                int crossings = 0;
                bool done = false;
                float jitter = Hash(i.positionCS.xy + _Seed);
                float stride = dt * (0.35 + 0.65 * jitter);

                [loop] for (int k = 0; k < 330; k++)
                {
                    if (!InBox(p))
                    {
                        col += through * World(p, rd);
                        done = true;
                        break;
                    }
                    float4 v = Vol(p);
                    float amount = v.r + v.g;

                    if (v.g > 0.42 && v.g > v.r)
                    {
                        float3 lo = p - rd * stride, hi = p;
                        [unroll] for (int b = 0; b < 4; b++) { float3 m = (lo + hi) * 0.5; if (Vol(m).g > 0.42) hi = m; else lo = m; }
                        col += through * Jelly(hi, rd);
                        done = true;
                        break;
                    }

                    if ((amount > SURFACE) != wet)
                    {
                        float3 lo = k == 0 ? p : p - rd * stride, hi = p;
                        [unroll] for (int b = 0; b < 4; b++) { float3 m = (lo + hi) * 0.5; if ((Wet(m) > SURFACE) == wet) lo = m; else hi = m; }
                        p = hi;
                        float3 n = WetNormal(p);
                        if (dot(n, rd) > 0.0) n = -n;
                        float c = saturate(-dot(n, rd));
                        float eta = wet ? IOR : 1.0 / IOR;
                        float3 bent = refract(rd, n, eta);
                        float3 r = reflect(rd, n);
                        bool trapped = dot(bent, bent) < 0.5;
                        float cc = wet ? sqrt(saturate(1.0 - eta * eta * (1.0 - c * c))) : c;
                        float F = trapped ? (crossings < 5 ? 1.0 : 0.0) : 0.02 + 0.98 * pow(1.0 - cc, 5.0);
                        crossings++;
                        if (trapped && crossings < 6) rd = r;                    // the mirror under the surface
                        else
                        {
                            if (!wet) col += through * F * (r.y > 0.0 ? Sky(r) : World(p, r));
                            through *= 1.0 - F;
                            if (!trapped) rd = bent;
                            wet = !wet;
                        }
                        if (crossings > 7) break;
                        p += rd * 0.25;
                        stride = 0.25;
                        continue;
                    }

                    stride = wet ? dt : (amount < 0.002 ? dt * 1.7 : dt);
                    if (wet)
                    {
                        // red goes first, and a little blue-green light comes back from the depth
                        float3 keep = exp(-float3(0.034, 0.0075, 0.0052) * stride);
                        col += through * (1.0 - keep) * float3(0.02, 0.30, 0.36) * 0.55;
                        through *= keep;
                        float white = 1.0 - exp(-v.a * 0.30 * stride);
                        col += through * white * float3(0.95, 0.93, 0.92);
                        through *= 1.0 - white;
                    }
                    else if (amount > 0.012)
                    {
                        float mist = 1.0 - exp(-(amount * 0.06 + v.a * 0.22) * stride);      // spray too fine to have a surface
                        col += through * mist * float3(1.0, 0.95, 0.92);
                        through *= 1.0 - mist;
                    }
                    if (max(through.r, max(through.g, through.b)) < 0.02) { done = true; break; }
                    p += rd * stride;
                }
                if (!done) col += through * World(p, rd);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
