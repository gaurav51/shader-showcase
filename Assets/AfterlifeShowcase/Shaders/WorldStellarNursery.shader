// Strange World VI: the stellar nursery. Towering pillars of cold dust inside a glowing nebula,
// marched as a volume. Each pillar is a bent, tapering column roughened by noise. A young cluster
// above erodes them: short shadow marches toward it leave the far sides black, and gas facing it is
// ionised into a bright skin. Newborn stars burn through the dust at the tips, and foreground
// stars carry the cross-shaped spikes of a space telescope.
Shader "StrangeWorlds/Stellar Nursery"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Dust ("Dust", Color) = (0.42, 0.22, 0.13, 1)
        [HDR] _Skin ("Ionised Skin", Color) = (1.5, 0.95, 0.50, 1)
        [HDR] _GasNear ("Gas Near Cluster", Color) = (0.35, 1.05, 1.25, 1)
        [HDR] _GasFar ("Gas Far", Color) = (0.85, 0.25, 0.40, 1)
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
                half4 _Dust;
                half4 _Skin;
                half4 _GasNear;
                half4 _GasFar;
            CBUFFER_END

            static const float3 CLUSTER = float3(4.2, 6.8, 11.0);

            // one pillar: foot position, height, radius, lean. Positive inside.
            float Pillar(float3 p, float3 foot, float height, float radius, float lean)
            {
                float h = (p.y - foot.y) / height;
                float2 axis = foot.xz + float2(lean * h * h + sin(h * 5.0 + foot.x) * 0.28, cos(h * 4.0 + foot.x) * 0.25);
                float r = radius * (1.15 - 0.55 * h) + 0.16 * sin(h * 11.0 + foot.x * 3.0);
                float cap = (1.0 - h) * height;
                return min(r - length(p.xz - axis), cap);
            }

            static float gSkip;      // how far the last sample was from any dust

            float Dust(float3 p, bool detail)
            {
                float d = Pillar(p, float3(-2.7, -6.0, 9.5), 9.6, 1.25, 0.9);
                d = max(d, Pillar(p, float3(0.7, -6.0, 11.0), 7.6, 1.00, 0.6));
                d = max(d, Pillar(p, float3(3.3, -6.0, 9.0), 5.4, 0.80, -0.3));
                d = max(d, (-4.9 - p.y + 0.5 * sin(p.x * 0.9)) * 0.8);                                           // the cloud they rise from
                gSkip = -1.15 - d;
                if (gSkip > 0.0) return 0.0;                                                // too far out for noise to reach
                float3 q = p * float3(1.0, 0.62, 1.0) + float3(0.0, -AL_TIME * 0.02, 0.0);
                float n = detail ? Fbm3(q * 1.5) + 0.12 * (Noise3(q * 6.5) - 0.5) : Noise3(q * 1.5) * 0.6 + 0.17;
                return saturate((d + (n - 0.47) * 2.3) * 1.5);
            }

            float3 Spikes(float3 rd, float3 dir, float size, float3 tint)
            {
                float3 r = normalize(cross(float3(0, 1, 0), dir)), u = cross(dir, r);
                if (dot(rd, dir) < 0.0) return 0;
                float2 q = float2(dot(rd, r), dot(rd, u)) / size;
                float core = 0.02 / (dot(q, q) + 0.006);
                float cross4 = exp(-abs(q.x) * 28.0) * exp(-abs(q.y) * 1.8) + exp(-abs(q.y) * 28.0) * exp(-abs(q.x) * 1.8);
                return tint * (min(core, 4.0) * exp(-length(q) * 2.0) + cross4 * 0.9);
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float sway = sin(AL_TIME * 0.05) * 1.4;
                float3 ro = float3(sway, 0.3, 0.0);
                rd.xz = mul(Rot2(sway * 0.085), rd.xz);

                // the glowing gas behind
                float3 q = rd * 2.0 + float3(0.0, 0.0, AL_TIME * 0.006);
                float w = Fbm3(q);
                float n = Fbm3(q * 1.6 + w * 2.2);
                float3 toC = normalize(CLUSTER - ro);
                float near = saturate(dot(rd, toC) * 0.5 + 0.5);
                float3 bg = lerp(_GasFar.rgb, _GasNear.rgb, saturate(n * 1.3 - 0.35 + pow(near, 5.0) * 0.45));
                bg *= (0.10 + n * n * 1.3) * (0.35 + 1.0 * pow(near, 3.0));
                bg *= 1.0 - 0.6 * smoothstep(0.50, 0.68, Fbm3(q * 2.7 + 5.0));             // dark lanes
                bg += (Stars(rd, 230.0) + Stars(rd, 110.0)) * 0.8;
                [unroll] for (int k = 0; k < 5; k++)                                      // the cluster itself
                {
                    float3 o = float3(Hash12(float2(k, 1)), Hash12(float2(k, 2)), Hash12(float2(k, 3))) - 0.5;
                    bg += Spikes(rd, normalize(toC + o * 0.32), 0.10 + 0.07 * Hash12(float2(k, 4)), float3(0.9, 1.1, 1.6));
                }

                const int STEPS = 64;
                float t0 = 6.0, dt = 8.0 / STEPS;
                float t = t0 + dt * Hash12(i.positionCS.xy + frac(AL_TIME) * 61.0);
                float trans = 1.0;
                float3 acc = 0;
                [loop] for (int s = 0; s < STEPS; s++)
                {
                    float3 p = ro + rd * t;
                    float d = Dust(p, true);
                    float gap = gSkip;
                    if (d > 0.01)
                    {
                        float3 L = normalize(CLUSTER - p);
                        float sh = Dust(p + L * 0.40, false) * 0.9 + Dust(p + L * 1.3, false) * 1.6;
                        float light = exp(-sh * 1.9);
                        float skin = light * (1.0 - d);                                   // thin gas facing the cluster
                        float front = length(p - CLUSTER) - AL_PULSE_AGE * 9.0 - 3.0;     // a click sends a light echo
                        float echo = exp(-front * front * 0.8) * AL_PULSE * 4.0;
                        float3 c = _Dust.rgb * (0.07 + light * 0.75) + _Skin.rgb * skin * (0.5 + AL_TRIP * 0.4) + _GasNear.rgb * echo * (0.3 + light);
                        float a = 1.0 - exp(-d * dt * 5.0);
                        acc += c * a * trans;
                        trans *= 1.0 - a;
                        if (trans < 0.03) break;
                    }
                    t += max(dt, gap * 0.6);
                    if (t > t0 + 8.0) break;
                }
                float3 col = bg * trans + acc;

                // newborn stars near the tips, reddened by the dust they are still inside
                float tw = 0.85 + 0.15 * sin(AL_TIME * 1.7);
                col += Spikes(rd, normalize(float3(-1.95, 2.75, 9.0) - ro), 0.085, float3(1.8, 0.75, 0.40)) * tw;
                col += Spikes(rd, normalize(float3(1.35, 0.85, 10.4) - ro), 0.060, float3(1.8, 0.60, 0.45));
                col += Spikes(rd, normalize(float3(3.05, -1.25, 8.5) - ro), 0.045, float3(1.6, 0.90, 0.60)) * tw;
                // foreground stars
                col += Spikes(rd, normalize(float3(-0.75, 0.42, 1.0)), 0.11, float3(0.8, 1.0, 1.5));
                col += Spikes(rd, normalize(float3(0.80, -0.12, 1.0)), 0.07, float3(1.4, 1.1, 0.8));
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
