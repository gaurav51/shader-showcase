// The life of a star in eighteen seconds: a giant swells, its core collapses, it detonates and the
// remnant blows out into glowing filaments, then the gas falls back and the star relights.
// The remnant is ray-marched in coordinates divided by the blast radius, so its noise expands with
// the shell instead of sliding through it. Hue follows temperature: blue-white, gold, then the
// teal and crimson of oxygen and hydrogen. Two flat blast rings race ahead on tilted planes.
Shader "VfxShowcase/BeyondSupernova"
{
    Properties
    {
        [HDR] _Star ("Star", Color) = (0.55, 0.95, 2.6, 1)
        [HDR] _Inner ("Inner Gas", Color) = (0.05, 0.95, 1.25, 1)
        [HDR] _Mid ("Filaments", Color) = (1.9, 0.85, 0.22, 1)
        [HDR] _Outer ("Outer Gas", Color) = (1.7, 0.12, 0.34, 1)
        _Intensity ("Intensity", Float) = 1
        _TimeOffset ("Time Offset (s)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off ZTest Always Cull Front

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex OrbVert
            #pragma fragment frag
            #include "BeyondCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Star, _Inner, _Mid, _Outer;
                float _Intensity;
                float _TimeOffset;
            CBUFFER_END

            #define LOOP 18.0
            // tilts the noise lattice off the axes, so its cells never line up with the silhouette
            static const float3x3 TURN = float3x3(0.36, 0.48, -0.8, -0.8, 0.60, 0.0, 0.48, 0.64, 0.60);
            #define COLLAPSE 4.6
            #define BANG 5.8

            half4 frag(OrbVaryings i) : SV_Target
            {
                float3 ro = i.ro, rd = normalize(i.toFrag);
                float t0, t1;
                if (!OrbSpan(ro, rd, i.positionCS, t0, t1)) return 0;

                float time = _Time.y + _TimeOffset;
                float t = fmod(time, LOOP);
                float seed = floor(time / LOOP) * 7.3;
                float age = t - BANG;
                bool blown = age > 0.0;

                float tc = -dot(ro, rd);                     // closest approach to the centre
                float3 near = ro + rd * tc;
                float d = length(near);
                float edge = smoothstep(1.0, 0.65, d);
                float clear = step(max(tc, 0.0), t1);        // is the centre in front of the scene?
                float3 col = 0;
                float alpha = 0;

                // ---- star, before the bang
                float grow = smoothstep(0.0, 1.6, t);
                float crush = smoothstep(COLLAPSE, BANG, t);
                float rs = 0.17 * grow * (1.0 + 0.22 * smoothstep(1.5, COLLAPSE, t) + 0.015 * sin(t * 9.0)) * (1.0 - 0.93 * crush * crush);
                if (!blown && rs > 0.002)
                {
                    float h = rs * rs - d * d;
                    float3 dir = near / max(d, 1e-4);
                    float flow = lerp(-0.35, 2.2, crush);    // corona streams out, then is sucked in
                    float rays = Fbm3D(dir * 4.5 + float3(0, 0, d * 5.0 + t * flow));
                    float heat = 1.0 + 5.0 * crush * crush;
                    float x = max(d - rs, 0.0) / rs;
                    float3 corona = _Star.rgb * (exp(-x * 3.0) * 0.45 + exp(-x * 0.8) * pow(rays * 1.5, 4.0) * 0.35);
                    corona += _Star.rgb * crush * pow(saturate(rays * 1.55), 6.0) * exp(-d * 5.0) * 0.7;
                    if (h > 0.0)
                    {
                        float3 n = (near - rd * sqrt(h)) / rs;
                        float2 cell = Voronoi3D(n * 7.0 + seed, t * 1.6);
                        float turb = Fbm3D(n * 3.5 + float3(0, t * 0.25, 0));
                        float limb = saturate(dot(n, -rd));
                        float lanes = smoothstep(0.0, 0.35, cell.y - cell.x);      // bright granules, dark lanes between
                        float3 face = lerp(_Star.rgb * 0.10, _Star.rgb * 0.75 + 0.15, (0.35 + 0.65 * lanes) * smoothstep(0.2, 0.75, turb));
                        col = face * (0.45 + 0.75 * limb) + _Star.rgb * pow(1.0 - limb, 3.0) * 0.8;
                        alpha = 1.0;
                    }
                    else col = corona;
                    col *= heat * edge * grow * clear;
                    alpha *= clear;
                }

                // ---- remnant, after it
                if (blown)
                {
                    float fade = 1.0 - smoothstep(8.6, 12.0, age);
                    float R = 0.90 * (1.0 - exp(-age * 0.62)) * lerp(0.82, 1.0, fade) + 0.02;
                    float hot = exp(-age * 0.75);
                    const int STEPS = 40;
                    float b0 = -dot(ro, rd), lim = R * 1.1;
                    float hh = lim * lim - d * d;
                    float trans = 1.0;
                    if (hh > 0.0)
                    {
                        float a = max(t0, b0 - sqrt(hh)), z = min(t1, b0 + sqrt(hh));
                        float dt = max(z - a, 0.0) / STEPS;
                        float s = a + dt * Dither(i.positionCS.xy);
                        [loop] for (int k = 0; k < STEPS; k++, s += dt)
                        {
                            float3 q = (ro + rd * s) / R;
                            float x = length(q);
                            float3 dir = q / max(x, 1e-3);
                            if (x > 1.08) continue;
                            float3 bq = mul(TURN, q) * 3.1 + seed;
                            float bulk = ValueNoise3D(bq) * 0.55 + ValueNoise3D(bq * 2.03 + 11.7) * 0.28 + ValueNoise3D(bq * 4.1 + 35.0) * 0.14;
                            float xs = x + (bulk - 0.48) * 0.62;                        // lumpy shell
                            float shell = exp(-pow((xs - 0.78) / 0.12, 2.0));
                            float body = smoothstep(0.95, 0.35, xs) * 0.22;
                            float dens = (shell + body) * smoothstep(1.08, 0.94, x);
                            if (dens < 0.01) continue;
                            // fingers: noise stretched along the radius
                            float3 fq = dir * 7.0 + float3(x * 2.0, bulk * 3.0, age * 0.05) + seed;
                            float fil = Ridged3D(fq, 5.0) + 0.7 * Ridged3D(fq * 2.3 + 5.0, 6.0);
                            float3 c = lerp(_Inner.rgb, _Mid.rgb, smoothstep(0.62, 0.80, xs));
                            c = lerp(c, _Outer.rgb, smoothstep(0.80, 0.96, xs));
                            c = lerp(c, float3(1.5, 1.7, 2.3), hot);
                            float e = dens * (0.05 + 2.2 * fil * fil) * (1.0 + 3.0 * hot);
                            float step_ = dt / R;
                            col += trans * c * e * step_ * 0.5 * fade;
                            trans *= exp(-dens * (0.25 + fil) * step_ * 0.8 * fade);
                        }
                    }
                    alpha = 1.0 - trans;

                    // blast rings
                    [unroll] for (int j = 0; j < 2; j++)
                    {
                        float3 n = j == 0 ? normalize(float3(0.25, 1.0, 0.30)) : normalize(float3(-0.75, 0.55, 0.45));
                        float tp = -dot(ro, n) / dot(rd, n);
                        float3 p = ro + rd * tp;
                        float rp = length(p), rr = 0.97 * (1.0 - exp(-age * (1.5 - 0.5 * j)));
                        float w = 0.006 + 0.012 * age * 0.2;
                        float lead = exp(-pow((rp - rr) / w, 2.0)) + 0.35 * smoothstep(rr - 0.30, rr, rp) * step(rp, rr) * Fbm2D(float2(atan2(p.x, p.z) * 5.0, rp * 3.0));
                        col += lerp(_Mid.rgb, _Star.rgb * 1.5, hot + 0.35) * lead * exp(-age * (0.45 + 0.3 * j)) * 0.9 * step(0.0, tp) * step(tp, t1);
                    }

                    // flash, spikes of light and the neutron star left behind
                    float3 dn = near / max(d, 1e-4);
                    float spikes = pow(saturate(Fbm3D(dn * 6.0 + seed) * 1.5), 5.0);
                    float flash = exp(-age * 2.6);
                    col += (float3(1.6, 1.9, 2.6) * flash * (0.05 / (d * d + 0.01) + spikes * 5.0 * exp(-d * 2.2))
                          + _Star.rgb * fade * (0.55 + 0.45 * sin(age * 14.0)) * 0.0006 / (d * d + 0.0002)) * edge * clear;
                }
                return half4(max(col, 0.0) * _Intensity, saturate(alpha));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
