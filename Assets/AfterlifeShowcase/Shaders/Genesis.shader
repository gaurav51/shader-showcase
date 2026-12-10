// Realm XIX: Genesis, many souls making a new universe. Told on the realm's own 46 s clock:
//  0-14 s  souls of every colour stream in from all around you, spiralling toward one point ahead,
//          flattening into a glowing disk as they fall (each soul a point with a short trail);
// 14-17 s  the disk collapses into a single blinding point that beats like a heart;
//    17 s  the big bang: a white flash;
//  17-46 s an expanding shell of light sweeps out and past you, and inside it the new universe
//          forms: a cosmic web of filaments (ridged noise in comoving coordinates, so structure
//          stretches as space expands), nebula colour, newborn stars, and spiral galaxies that
//          ignite and drift apart. Then it fades, and the souls gather again.
Shader "Afterlife/Genesis"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _RealmAge ("Realm Age (set by AfterlifeRig)", Float) = 0
        _Souls ("Soul Count", Range(8, 64)) = 48
        [HDR] _Bang ("Big Bang", Color) = (3.0, 2.8, 2.6, 1)
        [HDR] _Web ("Cosmic Web", Color) = (1.2, 0.8, 2.4, 1)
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
                float _Souls;
                half4 _Bang;
                half4 _Web;
            CBUFFER_END

            static const float3 C = float3(0.0, 0.0, 10.0);
            static const float Loop = 46.0;
            static const float Bang = 17.0;

            float PointGlow(float3 rd, float3 q, float k)
            {
                float along = dot(rd, q);
                if (along <= 0.0) return 0.0;
                return exp(-length(cross(rd, q)) / length(q) * k);
            }

            // where soul j is at convergence progress e (0 = far away, 1 = at the centre)
            float3 SoulPos(float j, float e)
            {
                float th0 = Hash12(float2(j, 1.0)) * TAU;
                float r0 = 12.0 + Hash12(float2(j, 2.0)) * 16.0;
                float y0 = (Hash12(float2(j, 3.0)) - 0.5) * 22.0;
                float r = r0 * pow(max(1.0 - e, 0.0), 1.5) + 0.05;
                float th = th0 + 7.0 * e * e + e * 2.0;
                float y = y0 * pow(max(1.0 - e, 0.0), 2.2);
                float3 local = float3(cos(th) * r, y, sin(th) * r);
                local.yz = mul(Rot2(0.45), local.yz);                 // the disk is tilted toward you
                return C + local;
            }

            float3 Galaxy(float3 rd, float3 G, float3 n, float size, float seed, float twist)
            {
                float denom = dot(rd, n);
                if (abs(denom) < 1e-4) return 0;
                float t = dot(G, n) / denom;
                if (t <= 0.0) return 0;
                float3 p = rd * t - G;
                float3 ax = normalize(cross(n, float3(0.3, 1.0, 0.2)));
                float3 ay = cross(n, ax);
                float2 q = float2(dot(p, ax), dot(p, ay)) / size;
                float r = length(q);
                if (r > 1.6) return 0;
                float th = atan2(q.y, q.x);
                float arms = pow(0.5 + 0.5 * cos(2.0 * th - log(r + 0.05) * 3.2 * twist + AL_TIME * 0.2), 4.0);
                float disk = exp(-r * 2.6);
                float dust = 0.7 + 0.3 * Noise3(float3(q * 8.0, seed));
                float3 tint = Palette(seed, float3(0.75, 0.65, 0.75), float3(0.3, 0.25, 0.35), float3(1, 1, 1), float3(0.0, 0.2, 0.5));
                return tint * (disk * (0.35 + arms * 1.2) * dust * 0.8 + float3(1.2, 1.0, 0.8) * exp(-r * 18.0) * 1.5);
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float age = fmod(max(_RealmAge, 0.0), Loop);
                float3 col = float3(0.004, 0.003, 0.012);
                float before = 1.0 - step(Bang, age);

                // ----- the souls gather -----
                if (age < Bang + 0.3)
                {
                    float gather = saturate(age / 14.0);
                    int n = (int)_Souls;
                    [loop] for (int j = 0; j < n; j++)
                    {
                        float stagger = Hash12(float2(j, 9.0)) * 0.25;
                        float e = saturate((gather - stagger) / (1.0 - stagger));
                        e = e * e * (3.0 - 2.0 * e);
                        float3 sc = Palette(Hash12(float2(j, 4.0)), float3(0.7, 0.6, 0.7), float3(0.35, 0.35, 0.35), float3(1, 1, 1), float3(0.0, 0.33, 0.67)) * 2.2;
                        [unroll] for (int k = 0; k < 4; k++)
                        {
                            float ek = max(e - k * 0.012, 0.0);
                            float3 q = SoulPos(j, ek);
                            float nearFade = smoothstep(5.0, 10.0, length(q));        // no smear when a soul brushes past you
                            col += sc * PointGlow(rd, q, k == 0 ? 220.0 : 380.0) * (k == 0 ? 1.0 : 0.5 / max(k, 1)) * before * nearFade;
                        }
                    }
                    // the disk they form
                    float3 nrm = float3(0, 1, 0);
                    nrm.yz = mul(Rot2(0.45), nrm.yz);
                    float denom = dot(rd, nrm);
                    denom = abs(denom) < 1e-4 ? 1e-4 : denom;
                    float t = dot(C, nrm) / denom;
                    if (t > 0.0)
                    {
                        float3 p = rd * t - C;
                        float r = length(p);
                        float diskOn = smoothstep(0.35, 0.8, gather) * (1.0 - smoothstep(14.0, 16.0, age));
                        float swirl = 0.6 + 0.4 * sin(atan2(p.z, p.x) * 3.0 - log(r + 0.1) * 6.0 + AL_TIME * 4.0);
                        col += Spectrum(r * 0.1 - AL_TIME * 0.1) * exp(-r * 0.5) * swirl * diskOn * 1.6;
                    }
                    // the singularity beats like a heart, brighter and brighter
                    float beat = pow(0.5 + 0.5 * sin(age * TAU * 1.2), 6.0);
                    float core = smoothstep(9.0, 16.5, age) * (0.6 + beat * 0.8);
                    col += _Bang.rgb * (PointGlow(rd, C, 260.0) * 2.0 + PointGlow(rd, C, 30.0) * 0.4) * core * before;
                }

                // ----- the big bang and the new universe -----
                float s = age - Bang;
                if (s > 0.0)
                {
                    float expand = 1.0 + s * 0.22;
                    float shellR = s * 3.2;
                    float dPerp = length(cross(rd, C));
                    float along = dot(rd, C);
                    float distC = length(C);
                    // the shell of light
                    float3 shell = 0;
                    if (shellR < distC)
                        shell = _Bang.rgb * exp(-abs(dPerp - shellR) * 3.0) * step(0.0, along) * (dPerp < shellR ? 1.0 : 0.5);
                    else
                        shell = _Bang.rgb * 0.25 * exp(-(shellR - distC) * 0.25);
                    col += shell * exp(-s * 0.12);

                    // cosmic web, marched through the young universe
                    float webOn = smoothstep(1.5, 8.0, s);
                    if (webOn > 0.0)
                    {
                        float3 acc = 0;
                        const int N = 18;
                        float tMax = 40.0;
                        float dt = tMax / N;
                        float t = Hash12(i.positionCS.xy) * dt;
                        [loop] for (int k = 0; k < N; k++)
                        {
                            float3 p = rd * t;
                            float3 q = (p - C) / expand;                     // comoving coordinates
                            float inside = smoothstep(shellR + 1.0, shellR - 2.0, length(p - C));
                            float n1 = Noise3(q * 0.35 + 7.0);
                            float n2 = Noise3(q * 0.8 + 3.0);
                            float fil = pow(saturate(1.0 - abs(n1 * 2.0 - 1.0)), 18.0) * 1.2 + pow(saturate(1.0 - abs(n2 * 2.0 - 1.0)), 24.0) * 0.6;
                            float3 hue = Palette(n1 + q.x * 0.02, float3(0.55, 0.45, 0.7), float3(0.4, 0.35, 0.35), float3(1, 1, 1), float3(0.6, 0.3, 0.1));
                            acc += hue * fil * inside * exp(-t * 0.04);
                            t += dt;
                        }
                        col += acc * dt * 0.06 * webOn * _Web.rgb;
                    }

                    // galaxies ignite and drift apart
                    float galOn = smoothstep(5.0, 11.0, s);
                    if (galOn > 0.0)
                    {
                        [loop] for (int g = 0; g < 14; g++)
                        {
                            float3 home = (float3(Hash12(float2(g, 1.3)), Hash12(float2(g, 2.7)), Hash12(float2(g, 4.1))) - 0.5) * float3(26.0, 14.0, 16.0);
                            float3 G = C + home * expand * 0.45;
                            float3 n = normalize(float3(Hash12(float2(g, 5.0)), Hash12(float2(g, 6.0)), Hash12(float2(g, 7.0))) - 0.5);
                            col += Galaxy(rd, G, n, 2.2 + Hash12(float2(g, 8.0)) * 2.5, g * 0.137, Hash12(float2(g, 3.3)) > 0.5 ? 1.0 : -1.0) * galOn * 1.6;
                        }
                    }
                    col += Stars(rd, 180.0) * smoothstep(3.0, 12.0, s) * 0.8;

                    // the flash itself
                    col += _Bang.rgb * exp(-s * s * 6.0) * 2.5;
                }

                // fade out before the souls gather again
                col *= 1.0 - smoothstep(Loop - 3.0, Loop, age) * 0.85;

                col += PulseRing(rd, normalize(C)) * _Bang.rgb * 0.3;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
