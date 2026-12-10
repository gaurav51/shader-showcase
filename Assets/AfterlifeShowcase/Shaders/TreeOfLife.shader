// Realm XII: the tree of life. A ray-marched fractal tree: one tapered branch, then the space is
// mirrored four ways, tilted, twisted and shrunk, so every branch grows four more, eight times
// over. The tips carry glowing blossoms (souls waiting to be born) whose near misses make soft
// halos. It stands in a still pool that mirrors it (a second march with y flipped) beneath a
// misty, starry dark with light breathing behind the crown.
Shader "Afterlife/Tree of Life"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Distance ("Distance", Float) = 7.5
        _Spread ("Branch Spread", Range(0.2, 1.0)) = 0.62
        [HDR] _Bark ("Bark", Color) = (0.35, 0.26, 0.22, 1)
        [HDR] _Blossom ("Blossom", Color) = (2.0, 1.1, 2.6, 1)
        [HDR] _Halo ("Halo", Color) = (0.5, 1.4, 1.6, 1)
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
                float _Distance;
                float _Spread;
                half4 _Bark;
                half4 _Blossom;
                half4 _Halo;
            CBUFFER_END

            static const float PoolY = -2.6;

            float Capsule(float3 p, float h, float r0, float r1)
            {
                float y = clamp(p.y / h, 0.0, 1.0);
                return length(p - float3(0, y * h, 0)) - lerp(r0, r1, y);
            }

            // returns distance; mat.x = 1 on blossoms, mat.y = blossom distance (for glow)
            float Tree(float3 p, out float2 mat)
            {
                p -= float3(0, PoolY, _Distance);
                p.xz = mul(Rot2(AL_TIME * 0.05), p.xz);
                float s = 1.0;
                float d = 1e5;
                float len = 1.9, r0 = 0.32, r1 = 0.22;
                float sway = sin(AL_TIME * 0.6) * 0.04 + AL_PULSE * 0.05;
                float spread = _Spread + AL_TRIP * 0.12;
                [loop] for (int i = 0; i < 7; i++)
                {
                    d = min(d, Capsule(p, len, r0, r1) / s);
                    p.y -= len;
                    p.xz = abs(p.xz);
                    p.xy = mul(Rot2(spread + sway), p.xy);
                    p.zy = mul(Rot2(spread - sway), p.zy);
                    p.xz = mul(Rot2(0.5 + i * 0.37), p.xz);
                    p *= 1.0 / 0.7;
                    s *= 1.0 / 0.7;
                }
                float blossom = (length(p - float3(0, 0.3, 0)) - 0.42) / s;
                mat = float2(blossom < d ? 1.0 : 0.0, blossom);
                return min(d, blossom);
            }

            float TreeD(float3 p) { float2 m; return Tree(p, m); }

            float3 Normal(float3 p, float e)
            {
                const float2 k = float2(1, -1);
                return normalize(k.xyy * TreeD(p + k.xyy * e) + k.yyx * TreeD(p + k.yyx * e) +
                                 k.yxy * TreeD(p + k.yxy * e) + k.xxx * TreeD(p + k.xxx * e));
            }

            float3 Backdrop(float3 rd)
            {
                float3 col = lerp(float3(0.02, 0.05, 0.07), float3(0.05, 0.02, 0.1), saturate(rd.y * 2.0));
                col += Stars(rd, 70.0) * 0.8;
                float3 crown = normalize(float3(0, 3.5, _Distance));
                float c = saturate(dot(rd, crown));
                col += _Halo.rgb * (pow(c, 30.0) * 0.8 + pow(c, 6.0) * 0.15) * (0.8 + 0.2 * sin(AL_TIME * 0.7));
                col += float3(0.1, 0.16, 0.2) * Fbm3(rd * 3.0 + AL_TIME * 0.03) * smoothstep(0.3, -0.1, rd.y);
                return col;
            }

            float3 MarchTree(float3 ro, float3 rd, int maxSteps, float maxT, out bool hit)
            {
                float t = 0.1;
                float glow = 0.0;
                float2 mat = 0;
                hit = false;
                int steps = 0;
                [loop] for (steps = 0; steps < maxSteps; steps++)
                {
                    float3 p = ro + rd * t;
                    float d = Tree(p, mat);
                    glow += exp(-max(mat.y, 0.0) * 40.0);
                    if (d < 0.0008 * t) { hit = true; break; }
                    t += d * 0.8;
                    if (t > maxT) break;
                }
                float3 col = Backdrop(rd);
                if (hit)
                {
                    float3 p = ro + rd * t;
                    float3 n = Normal(p, 0.0008 * t);
                    float ao = saturate(1.0 - steps / (float)maxSteps);
                    float3 L = normalize(float3(0, 3.5, _Distance) - p);
                    float diff = saturate(dot(n, L)) * 0.7 + 0.3;
                    if (mat.x > 0.5)
                    {
                        float hue = frac(p.y * 0.07 + p.x * 0.05 + AL_TIME * 0.03);
                        col = lerp(_Blossom.rgb, Spectrum(hue), 0.4 + AL_TRIP * 0.3) * (1.0 + AL_PULSE * 1.5);
                        col *= 0.8 + 0.3 * sin(AL_TIME * 2.0 + p.x * 5.0);
                    }
                    else
                    {
                        float bark = 0.7 + 0.3 * Noise3(p * float3(14.0, 3.0, 14.0));
                        col = _Bark.rgb * bark * diff * ao;
                        float sap = pow(0.5 + 0.5 * sin(p.y * 4.0 - AL_TIME * 3.0), 12.0);
                        col += _Halo.rgb * sap * 0.5 * ao;   // light climbing the branches
                        col += pow(1.0 - saturate(dot(n, -rd)), 4.0) * _Halo.rgb * 0.3;
                    }
                    col = lerp(col, Backdrop(rd), 1.0 - exp(-t * 0.02));
                }
                col += _Blossom.rgb * glow * 0.006;
                return col;
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float3 ro = float3(0, 0.2, 0);
                bool hit;
                float3 col;
                float tPool = rd.y < 0.0 ? (ro.y - PoolY) / -rd.y : 1e5;
                col = MarchTree(ro, rd, 110, min(tPool, _Distance + 10.0), hit);
                if (!hit && tPool < 60.0)
                {
                    // still pool: march the mirrored ray, then add ripples and a dark tint
                    float tp = (ro.y - PoolY) / -rd.y;
                    float3 pp = ro + rd * tp;
                    float2 rip = float2(Noise3(float3(pp.xz * 2.0, AL_TIME * 0.5)), Noise3(float3(pp.xz * 2.0 + 5.0, AL_TIME * 0.5))) - 0.5;
                    float3 rr = normalize(reflect(rd, float3(0, 1, 0)) + float3(rip.x, 0, rip.y) * 0.02);
                    col = MarchTree(pp + float3(0, 0.001, 0), rr, 70, _Distance + 10.0, hit) * 0.65;
                    col += _Halo.rgb * 0.03;
                    col = lerp(col, float3(0.01, 0.02, 0.03), 1.0 - exp(-tp * 0.05));
                }
                col += PulseRing(rd, normalize(float3(0, 0, 1))) * _Blossom.rgb * 0.4;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
