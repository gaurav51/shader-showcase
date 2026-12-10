// Realm XXII: endless expansion, the big freeze. Dark energy pushes space apart faster and faster.
// On the realm's own 50 s clock the scale factor grows as exp(k t^1.6), an expansion that keeps
// accelerating. A faint comoving grid shows space itself: its cells stretch and fly outward ever
// faster. Galaxies stay where they are on the sky (uniform expansion keeps directions fixed) but
// recede: each shrinks, dims and is redshifted toward deep red, then slips past the cosmic horizon
// and is gone. The afterglow of the early universe fades. Only our own galaxy, bound by gravity,
// stays, ageing alone in the dark as its stars burn out. Then darkness, and the cycle restarts.
Shader "Afterlife/Endless Expansion"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _RealmAge ("Realm Age (set by AfterlifeRig)", Float) = 0
        _Loop ("Seconds Per Cycle", Float) = 50
        _DarkEnergy ("Dark Energy (k)", Float) = 0.0072
        _Horizon ("Cosmic Horizon", Float) = 140
        [HDR] _Grid ("Space Grid", Color) = (0.3, 0.6, 1.4, 1)
        [HDR] _Home ("Home Galaxy", Color) = (2.4, 1.9, 1.3, 1)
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
                float _Loop;
                float _DarkEnergy;
                float _Horizon;
                half4 _Grid;
                half4 _Home;
            CBUFFER_END

            float3 Galaxy(float3 rd, float3 G, float3 n, float size, float seed)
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
                float arms = pow(saturate(0.5 + 0.5 * cos(2.0 * th - log(r + 0.05) * 3.2 + seed * 6.0)), 4.0);
                float disk = exp(-r * 2.6);
                float3 tint = Palette(seed, float3(0.75, 0.7, 0.8), float3(0.25, 0.2, 0.3), float3(1, 1, 1), float3(0.0, 0.2, 0.5));
                return tint * (disk * (0.35 + arms * 1.1) * 0.9 + float3(1.2, 1.0, 0.8) * exp(-r * 16.0) * 1.4);
            }

            float3 Redshift(float3 c, float z)
            {
                float lum = dot(c, float3(0.3, 0.55, 0.15));
                float s = saturate(z / 4.0);
                float3 red = lum * float3(1.6, 0.35, 0.12);
                return lerp(c, red, s) * (1.0 - smoothstep(4.0, 12.0, z) * 0.7);
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float age = fmod(max(_RealmAge, 0.0), _Loop);
                float a = exp(_DarkEnergy * pow(max(age, 1e-4), 1.6));            // scale factor
                float z = a - 1.0;
                float3 col = 0;

                // ----- the fading afterglow of the early universe -----
                float cmb = Fbm3(rd * 4.0) * 0.05 + 0.015;
                col += Redshift(float3(0.5, 0.45, 0.7), z * 2.0) * cmb / a;

                // ----- the comoving grid: space itself stretching -----
                float L = 7.0 * a;
                float3 gridGlow = 0;
                {
                    const int N = 28;
                    float tMax = 70.0;
                    float dt = tMax / N;
                    float t = Hash12(i.positionCS.xy) * dt + 0.5;
                    [loop] for (int s = 0; s < N; s++)
                    {
                        float3 p = rd * t + L * 0.5;
                        float3 f = abs(frac(p / L) - 0.5) * L;          // distance to the cell's mid-planes, per axis
                        float3 e = 0.5 * L - f;                         // distance to the cell walls
                        float edge = min(min(length(e.xy), length(e.yz)), length(e.xz));
                        gridGlow += exp(-edge * 6.0) * exp(-t * 0.05);
                        t += dt;
                    }
                    gridGlow *= dt;
                }
                col += _Grid.rgb * gridGlow * 0.05 * smoothstep(0.0, 3.0, age) / sqrt(a) * (1.0 - smoothstep(30.0, 44.0, age));

                // ----- distant galaxies: receding, reddening, crossing the horizon -----
                [loop] for (int g = 0; g < 32; g++)
                {
                    float3 dir = normalize(float3(Hash12(float2(g, 1.1)), Hash12(float2(g, 2.2)), Hash12(float2(g, 3.3))) * 2.0 - 1.0 + float3(0, 0, 0.6));
                    float d0 = 9.0 + Hash12(float2(g, 4.4)) * 34.0;
                    float dist = d0 * a;
                    float vis = smoothstep(_Horizon, _Horizon * 0.6, dist);
                    if (vis <= 0.0) continue;
                    float3 G = dir * dist;
                    float3 n = normalize(float3(Hash12(float2(g, 5.5)), Hash12(float2(g, 6.6)), Hash12(float2(g, 7.7))) - 0.5);
                    float3 gc = Galaxy(rd, G, n, 1.4 + Hash12(float2(g, 8.8)) * 1.8, g * 0.173);
                    col += Redshift(gc, z) * vis / sqrt(a);
                }

                // ----- distant stars of the cosmic web, thinning out -----
                col += Redshift(Stars(rd, 160.0), z) * smoothstep(_Horizon, _Horizon * 0.4, 30.0 * a) * 0.6;

                // ----- home: our galaxy, bound by gravity, growing old -----
                float3 homeDir = normalize(float3(0.25, -0.12, 1.0));
                float ha = acos(clamp(dot(rd, homeDir), -1.0, 1.0));
                float2 hq = float2(dot(rd, normalize(cross(homeDir, float3(0, 1, 0)))), dot(rd, float3(0, 1, 0)) - homeDir.y);
                float ellip = exp(-length(hq / float2(0.16, 0.09)) * 2.2);
                float old = smoothstep(0.0, 46.0, age);
                float3 homeCol = lerp(_Home.rgb, float3(1.8, 0.5, 0.25), old);            // blue stars die first
                col += homeCol * (ellip * 0.6 + exp(-ha * 60.0) * 0.8) * (1.0 - old * 0.85);
                // its remaining stars flicker out one by one
                float3 sg = rd * 140.0;
                float3 sc = floor(sg);
                float sh = Hash13(sc);
                float near = exp(-ha * 9.0);
                float alive = step(old, sh * 0.95);
                col += homeCol * step(0.9, sh) * alive * exp(-dot(frac(sg) - 0.5, frac(sg) - 0.5) * 80.0) * near * 1.2;

                // darkness, then the cycle begins again
                col *= 1.0 - smoothstep(_Loop - 5.0, _Loop - 1.0, age) * 0.9;

                col += PulseRing(rd, homeDir) * _Grid.rgb * 0.3;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
