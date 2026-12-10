// Bardo III: the five wisdom lights. In the Bardo of reality (chonyi bardo) the text describes the
// peaceful days: each day the light of one wisdom family dawns, dazzling and almost frightening,
// while beside it a soft, dull light of one of the six realms of rebirth tries to lure you away.
//   day 1  blue light (centre)          with the dull white light of the gods
//   day 2  white light (east)           with the dull smoky light of the hells
//   day 3  yellow light (south)         with the dull blue light of humans
//   day 4  red light (west)             with the dull yellow light of hungry ghosts
//   day 5  green light (north)          with the dull red light of the jealous gods
//   day 6  all five lights together     with all six dull lights, the dull green of animals too
// The lights stream from a mandala: an outer ring of five-coloured fire, a vajra ring, a ring of
// lotus petals, a square palace with four gates and four coloured quarters, and a lotus at the
// centre. That centre holds the whole mandala again, smaller, four levels deep. No deities are
// drawn: only their lights. Six small lamps at the bottom count the days.
Shader "Bardo/Wisdom Lights"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _RealmAge ("Realm Age (set by AfterlifeRig)", Float) = 0
        _DaySeconds ("Seconds Per Day", Float) = 10
        _Size ("Mandala Size", Float) = 0.55
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Background" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Skybox" }
        Cull Front
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertRealm
            #pragma fragment frag
            #include "AfterlifeCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Fade;
                float _RealmAge;
                float _DaySeconds;
                float _Size;
            CBUFFER_END

            // centre, east, south, west, north
            static const float3 Wisdom[5] =
            {
                float3(0.15, 0.4, 1.0), float3(1.0, 1.0, 1.0), float3(1.0, 0.8, 0.15), float3(1.0, 0.2, 0.12), float3(0.15, 0.9, 0.35)
            };
            // where each family sits in mandala space (east is at the bottom)
            static const float2 Seat[5] = { float2(0, 0), float2(0, -0.34), float2(-0.34, 0), float2(0, 0.34), float2(0.34, 0) };
            // dull lights: gods, hells, humans, hungry ghosts, jealous gods, animals
            static const float3 Dull[6] =
            {
                float3(0.55, 0.55, 0.58), float3(0.22, 0.2, 0.22), float3(0.25, 0.32, 0.5),
                float3(0.5, 0.45, 0.22), float3(0.5, 0.24, 0.22), float3(0.24, 0.42, 0.28)
            };

            static float s_Hi[5];

            int Quarter(float2 q)
            {
                if (abs(q.x) > abs(q.y)) return q.x < 0.0 ? 2 : 4;   // south (left), north (right)
                return q.y < 0.0 ? 1 : 3;                             // east (bottom), west (top)
            }

            float Lit(int fam) { return 0.35 + 0.55 * s_Hi[fam]; }

            // returns colour and coverage of the mandala at q (radius 1)
            float4 Mandala(float2 q)
            {
                float3 col = 0;
                float lit = 1.0;
                [loop] for (int lvl = 0; lvl < 4; lvl++)
                {
                    float r = length(q);
                    float a = atan2(q.y, q.x);
                    if (r > 1.0) return float4(col, lvl == 0 ? 0.0 : 1.0);
                    if (r > 0.92)
                    {
                        // ring of five-coloured fire, turning slowly
                        float u = a / TAU * 5.0 + AL_TIME * 0.02;
                        int idx = (int)floor(frac(u) * 5.0);
                        float fl = Fbm3(float3(a * 6.0, r * 20.0 - AL_TIME * 1.5, lvl));
                        float tongue = smoothstep(0.2, 0.9, fl + (1.0 - (r - 0.92) / 0.08) * 0.6);
                        return float4(Wisdom[idx] * tongue * 1.1 * lit, 1.0);
                    }
                    if (r > 0.86)
                    {
                        float dots = smoothstep(0.35, 0.2, length(float2(frac(a / TAU * 64.0) - 0.5, (r - 0.89) * 20.0)));
                        return float4(lerp(float3(0.35, 0.25, 0.08), float3(1.2, 0.95, 0.5), dots) * lit, 1.0);
                    }
                    if (r > 0.76)
                    {
                        float pa = frac(a / TAU * 32.0) - 0.5;
                        float pr = (r - 0.76) / 0.1;
                        float petal = smoothstep(0.05, 0.0, abs(pa) - 0.45 * sin(pr * 3.14159));
                        float3 pc = lerp(float3(0.9, 0.35, 0.4), float3(1.0, 0.85, 0.85), pr);
                        return float4(lerp(float3(0.06, 0.03, 0.05), pc * 0.8, petal) * lit, 1.0);
                    }
                    // the palace: walls, gates and four coloured quarters
                    float2 aq = abs(q);
                    float box = max(aq.x, aq.y);
                    float gateAlong = min(aq.x, aq.y);
                    bool gate = gateAlong < 0.08 && box < 0.66 && box > 0.5;
                    bool wall = box > 0.5 && box < 0.56;
                    int fam = Quarter(q);
                    float hiF = Lit(fam);
                    if (gate || wall)
                    {
                        float3 wc = Wisdom[fam] * 0.8 + 0.1;
                        float bands = 0.75 + 0.25 * step(0.5, frac(box * 60.0));
                        return float4(wc * bands * hiF * lit, 1.0);
                    }
                    if (box >= 0.56) return float4(float3(0.04, 0.03, 0.08) * lit, 1.0);   // the courtyard
                    if (r > 0.22)
                    {
                        // the palace floor: four coloured triangles with a fine grid
                        float grid = 0.85 + 0.15 * step(0.92, frac(q.x * 30.0)) + 0.15 * step(0.92, frac(q.y * 30.0));
                        float diag = smoothstep(0.0, 0.01, abs(aq.x - aq.y));
                        return float4(Wisdom[fam] * 0.45 * grid * diag * hiF * lit + 0.02, 1.0);
                    }
                    if (r > 0.14)
                    {
                        // an eight-petal lotus around the centre
                        float pa = frac(a / TAU * 8.0) - 0.5;
                        float pr = (r - 0.14) / 0.08;
                        float petal = smoothstep(0.05, 0.0, abs(pa) - 0.45 * sin(pr * 3.14159));
                        return float4(lerp(Wisdom[0] * 0.3, float3(1.0, 0.9, 0.95), petal * 0.8) * Lit(0) * lit, 1.0);
                    }
                    // the centre holds the whole mandala again
                    q /= 0.14;
                    q = mul(Rot2(0.3926991), q);
                    lit *= 0.95;
                }
                return float4(Wisdom[0] * 2.0 * Lit(0), 1.0);
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float age = fmod(max(_RealmAge, 0.0), _DaySeconds * 6.0);
                int day = (int)floor(age / _DaySeconds);
                float lt = age - day * _DaySeconds;
                float env = smoothstep(0.5, 2.5, lt) * (1.0 - smoothstep(_DaySeconds - 1.5, _DaySeconds, lt));
                [unroll] for (int f = 0; f < 5; f++) s_Hi[f] = (day == f || day == 5) ? env : 0.0;

                // deep space with stars
                float3 col = lerp(float3(0.01, 0.01, 0.04), float3(0.05, 0.03, 0.1), saturate(1.0 - abs(rd.y)));
                col += Stars(rd, 160.0) * 0.6;

                if (rd.z > 0.05)
                {
                    float2 uv = rd.xy / rd.z / _Size;
                    float4 m = Mandala(uv);
                    col = lerp(col, m.rgb, m.a);
                    col += float3(0.3, 0.25, 0.4) * exp(-max(length(uv) - 1.0, 0.0) * 6.0) * 0.08 * (1.0 - m.a);

                    // the dazzling lights stream toward you
                    [unroll] for (int fam = 0; fam < 5; fam++)
                    {
                        if (s_Hi[fam] <= 0.001) continue;
                        float2 d = uv - Seat[fam];
                        float dl = length(d);
                        float rays = pow(saturate(0.5 + 0.5 * cos(atan2(d.y, d.x) * 36.0 + Noise3(float3(d * 3.0, AL_TIME)) * 3.0)), 6.0);
                        float strength = s_Hi[fam] * (day == 5 ? 0.3 : 0.7);
                        col += Wisdom[fam] * strength * (exp(-dl * 9.0) * 1.0 + rays * exp(-dl * 1.2) * 0.55 * (1.0 - m.a * 0.6) + exp(-dl * 1.8) * 0.12);
                    }
                }

                // the soft dull lights, low and to the side, gently beckoning
                [unroll] for (int k = 0; k < 6; k++)
                {
                    float on = day == 5 ? env : (k == day ? env : 0.0);
                    if (on <= 0.001) continue;
                    float az = day == 5 ? (-0.95 + k * 0.38) : -0.75;
                    float el = day == 5 ? -0.32 : -0.18;
                    float3 c = normalize(float3(sin(az) * cos(el), sin(el), cos(az) * cos(el)));
                    float a = acos(clamp(dot(rd, c), -1.0, 1.0));
                    float breathe = 0.75 + 0.25 * sin(AL_TIME * 1.3 + k);
                    col += Dull[k] * (exp(-a * a * 260.0) * 0.9 + exp(-a * 9.0) * 0.12) * on * breathe;
                }

                // six lamps counting the days
                if (rd.z > 0.2)
                {
                    float2 uv2 = rd.xy / rd.z;
                    [unroll] for (int k = 0; k < 6; k++)
                    {
                        float d = length(uv2 - float2(-0.175 + k * 0.07, -0.4));
                        float3 c = k < 5 ? Wisdom[min(k, 4)] : float3(1.0, 0.9, 0.8);
                        col += c * exp(-d * d * 30000.0) * (k <= day ? 0.9 : 0.12);
                    }
                }

                col += PulseRing(rd, float3(0, 0, 1)) * float3(1.0, 1.0, 1.2) * 0.4;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
