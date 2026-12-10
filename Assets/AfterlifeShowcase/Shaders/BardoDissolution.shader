// Bardo I: the dissolution. The Bardo Thodol tradition describes dying as the elements dissolving
// one into the next, each with an inner sign, followed by three visions and then the clear light.
// This realm plays all eight in order, six seconds each:
//   1 earth into water: a mirage, the ground turns to shimmering water
//   2 water into fire: smoke fills everything
//   3 fire into air: sparks, like fireflies in the dark
//   4 air into consciousness: a single butter-lamp flame, sputtering
//   5 the white appearance: a moonlit white sky descends from above
//   6 the red increase: a copper-red glow rises from below
//   7 the black near-attainment: deep darkness
//   8 the clear light: a point of light dawns and opens into clear, luminous space
// Eight small lamps at the bottom mark the stages as they pass.
Shader "Bardo/Dissolution"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _RealmAge ("Realm Age (set by AfterlifeRig)", Float) = 0
        _StageSeconds ("Seconds Per Stage", Float) = 6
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
                float _StageSeconds;
            CBUFFER_END

            float3 DuskSky(float y)
            {
                float3 c = lerp(float3(0.95, 0.68, 0.38), float3(0.3, 0.42, 0.68), saturate(y * 2.5));
                return c + float3(1.0, 0.6, 0.3) * exp(-abs(y) * 30.0) * 0.3;
            }

            // 1: earth dissolves into water, the mirage
            float3 StageEarth(float3 rd, float k)
            {
                float3 w = rd * 18.0 + float3(0.0, -AL_TIME * 1.5, AL_TIME * 0.3);
                float wob = (Noise3(w) - 0.5) * (0.004 + 0.025 * k);
                float y = rd.y + wob;
                float3 col = DuskSky(y);
                if (y < 0.0)
                {
                    float2 gp = rd.xz / max(-y, 0.02);
                    float dunes = Fbm3(float3(gp * 0.15, 0.5));
                    float3 earth = lerp(float3(0.42, 0.28, 0.14), float3(0.78, 0.56, 0.3), dunes);
                    earth = lerp(earth, DuskSky(0.02) * 0.8, 1.0 - exp(y * 12.0));        // haze toward the horizon
                    float level = -0.02 - 0.45 * k * k;                                   // the water spreads toward you
                    float mirage = smoothstep(level - 0.04, level + 0.04, y);
                    float shimmer = (Noise3(float3(gp * 0.6, AL_TIME * 1.2)) - 0.5) * 0.08;
                    float3 water = DuskSky(-y + shimmer) * float3(0.75, 0.85, 1.0);
                    col = lerp(earth, water, mirage);
                }
                return col * (1.0 - 0.35 * k);
            }

            // 2: water dissolves into fire, smoke
            float3 StageSmoke(float3 rd, float k)
            {
                float3 p = rd * 2.5 + float3(0.0, -AL_TIME * 0.25, 0.0);
                float3 q = float3(Fbm3(p + 1.3), Fbm3(p + 4.1), Fbm3(p + 7.7));
                float sm = Fbm3(p + q * 1.6);
                float dens = smoothstep(0.42 - 0.3 * k, 0.85, sm);
                float3 base = lerp(float3(0.18, 0.22, 0.3), float3(0.08, 0.08, 0.09), k);
                float3 col = lerp(base, float3(0.55, 0.55, 0.57), dens * (0.35 + 0.55 * k));
                col += float3(0.6, 0.22, 0.06) * exp(-max(rd.y + 0.35, 0.0) * 4.0) * 0.18 * k;
                return col;
            }

            // 3: fire dissolves into air, sparks like fireflies
            float3 StageSparks(float3 rd, float k)
            {
                float3 col = float3(0.03, 0.012, 0.01) * (1.0 - k * 0.5);
                [unroll] for (int l = 0; l < 3; l++)
                {
                    float sc = 26.0 + l * 14.0;
                    float3 g = rd * sc;
                    g.y -= AL_TIME * (0.9 + 0.5 * l);
                    g.x += sin(g.y * 0.7 + l * 2.0 + AL_TIME * 0.6) * 0.4;
                    float3 cell = floor(g);
                    float h = Hash13(cell + l * 17.0);
                    float3 o = float3(Hash13(cell + 1.7), Hash13(cell + 3.1), Hash13(cell + 5.3)) - 0.5;
                    float d = length(frac(g) - 0.5 - o * 0.6);
                    float flick = 0.5 + 0.5 * sin(AL_TIME * (5.0 + h * 9.0) + h * 40.0);
                    float on = step(0.93 - 0.1 * (1.0 - k), h);
                    col += on * exp(-d * d * 220.0) * flick * lerp(float3(2.4, 0.5, 0.1), float3(2.6, 1.6, 0.4), frac(h * 7.3)) * (1.0 - 0.6 * k);
                }
                return col;
            }

            // 4: air dissolves into consciousness, the butter lamp
            float3 StageLamp(float3 rd, float k)
            {
                float3 col = float3(0.008, 0.006, 0.005);
                if (rd.z <= 0.05) return col;
                float2 q = rd.xy / rd.z - float2(0.0, -0.06);
                float sputter = 1.0 - smoothstep(0.55, 1.0, k) * (0.75 + 0.25 * sin(AL_TIME * 23.0));
                float2 f = q;
                f.x += sin(f.y * 30.0 - AL_TIME * 9.0) * 0.008 * saturate(f.y * 8.0);
                f.y -= 0.06;
                float stretch = f.y > 0.0 ? 0.55 : 1.5;
                float body = length(float2(f.x * 2.6, f.y * stretch));
                float flame = smoothstep(0.12, 0.0, body);
                float core = smoothstep(0.06, 0.0, length(float2(f.x * 2.6, (f.y + 0.02) * stretch)));
                float blueBase = exp(-pow(length(float2(f.x * 2.0, (f.y + 0.07) * 3.0)) * 20.0, 2.0));
                col += (float3(2.2, 0.8, 0.2) * flame + float3(2.6, 2.2, 1.4) * core + float3(0.2, 0.4, 1.4) * blueBase * 0.5) * sputter;
                col += float3(1.0, 0.55, 0.2) * exp(-length(q) * 7.0) * 0.25 * sputter;
                // the lamp bowl
                float2 b = q - float2(0.0, -0.035);
                float bowl = smoothstep(0.004, 0.0, length(float2(b.x / 0.09, b.y / 0.03)) - 1.0) * step(b.y, 0.0);
                col = lerp(col, float3(0.5, 0.36, 0.12) * (0.3 + 0.7 * sputter), bowl);
                return col;
            }

            // 5: the white appearance, a moonlit sky descending
            float3 StageWhite(float3 rd, float k)
            {
                float b = 0.9 - 1.6 * k;
                float veil = Fbm3(rd * 3.0 + float3(0.0, AL_TIME * 0.05, 0.0));
                float w = smoothstep(b - 0.35, b + 0.1, rd.y + (veil - 0.5) * 0.25);
                float3 night = float3(0.01, 0.012, 0.03);
                return lerp(night, float3(0.78, 0.82, 0.95) * (0.75 + 0.25 * veil), w);
            }

            // 6: the red increase, a copper glow rising
            float3 StageRed(float3 rd, float k)
            {
                float b = -0.9 + 1.8 * k;
                float veil = Fbm3(rd * 3.0 + float3(0.0, -AL_TIME * 0.06, 0.0));
                float r = smoothstep(b + 0.35, b - 0.1, rd.y + (veil - 0.5) * 0.25);
                float3 white = float3(0.78, 0.82, 0.95) * (0.6 - 0.4 * k);
                return lerp(white, float3(1.0, 0.32, 0.12) * (0.6 + 0.5 * veil), r);
            }

            // 7: the black near-attainment
            float3 StageBlack(float3 rd, float k)
            {
                float veil = Fbm3(rd * 2.0 + AL_TIME * 0.03);
                float3 col = float3(0.6, 0.18, 0.07) * veil * pow(saturate(1.0 - k * 1.6), 3.0);
                float a = acos(clamp(rd.z, -1.0, 1.0));
                col += float3(0.9, 0.95, 1.0) * exp(-a * 90.0) * pow(k, 4.0) * 1.5;   // the clear light about to dawn
                return col + 0.002;
            }

            // 8: the clear light
            float3 StageClear(float3 rd, float k)
            {
                float a = acos(clamp(rd.z, -1.0, 1.0));
                float rad = 0.02 + k * k * 3.4;
                float inside = smoothstep(rad + 0.05, rad - 0.05, a);
                float3 lum = lerp(float3(1.0, 0.98, 0.94), float3(0.7, 0.8, 0.95), saturate(a * 0.4)) * 0.95;
                lum += Spectrum(Fbm3(rd * 1.5 + AL_TIME * 0.02) * 1.5) * 0.06;
                float3 col = lerp(float3(0.004, 0.004, 0.006), lum, inside);
                col += Spectrum(a * 2.0 - AL_TIME * 0.2) * exp(-abs(a - rad) * 18.0) * 0.35 * (1.0 - inside * 0.5);
                return col;
            }

            float3 Stage(int s, float3 rd, float k)
            {
                float3 c;
                [branch] if (s == 0) c = StageEarth(rd, k);
                else if (s == 1) c = StageSmoke(rd, k);
                else if (s == 2) c = StageSparks(rd, k);
                else if (s == 3) c = StageLamp(rd, k);
                else if (s == 4) c = StageWhite(rd, k);
                else if (s == 5) c = StageRed(rd, k);
                else if (s == 6) c = StageBlack(rd, k);
                else c = StageClear(rd, k);
                return c;
            }

            static const float3 StageColours[8] =
            {
                float3(1.0, 0.75, 0.3), float3(0.4, 0.6, 1.0), float3(1.0, 0.35, 0.1), float3(0.5, 1.0, 0.6),
                float3(1.0, 1.0, 1.0), float3(1.0, 0.25, 0.15), float3(0.35, 0.3, 0.5), float3(0.9, 0.95, 1.0)
            };

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float age = fmod(max(_RealmAge, 0.0), _StageSeconds * 8.0);
                float x = age / _StageSeconds;
                int s = (int)floor(x);
                float f = frac(x);
                float blend = smoothstep(0.8, 1.0, f);
                float3 col = Stage(s, rd, f);
                [branch] if (blend > 0.001) col = lerp(col, Stage(s == 7 ? 0 : s + 1, rd, 0.0), blend);

                // eight lamps marking the stages
                if (rd.z > 0.2)
                {
                    float2 uv = rd.xy / rd.z;
                    [unroll] for (int k = 0; k < 8; k++)
                    {
                        float d = length(uv - float2(-0.245 + k * 0.07, -0.4));
                        float lit = k <= s ? 1.0 : 0.15;
                        col += StageColours[k] * exp(-d * d * 30000.0) * lit * 0.9 + StageColours[k] * exp(-d * 60.0) * lit * 0.03;
                    }
                }

                col += PulseRing(rd, float3(0, 0, 1)) * float3(1.2, 1.1, 1.0) * 0.4;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
