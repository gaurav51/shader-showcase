// Realm XVI: the lake of fire. You drift low over a burning lake inside an endless cavern. The lake
// is a crust of cooling rock (fbm) split by glowing cracks and flowing slowly; the cavern roof is a
// heightfield hung with stalactites (cones in hashed cells), lit red from below. Towering fire
// whirls rise from the lake: each is ray-marched as volumetric fire, a column whose fbm density is
// twisted around its axis and coloured by a blackbody ramp, so you see inside the flame. Embers
// and ash fill the air.
Shader "Afterlife/Lake Of Fire"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Speed ("Drift Speed", Float) = 0.7
        _Roof ("Cavern Roof Height", Float) = 22
        [HDR] _Fire ("Fire", Color) = (3.0, 1.0, 0.2, 1)
        _Crust ("Crust", Color) = (0.06, 0.03, 0.03, 1)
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
                float _Speed;
                float _Roof;
                half4 _Fire;
                half4 _Crust;
            CBUFFER_END

            float3 Blackbody(float x)
            {
                x = saturate(x);
                return float3(1.0, 0.22, 0.03) * x * 1.2 + float3(1.0, 0.7, 0.25) * pow(x, 3.0) * 2.0 + float3(0.6, 0.7, 1.0) * pow(x, 8.0) * 2.0;
            }

            float RoofY(float2 xz)
            {
                float2 cell = floor(xz / 2.6);
                float2 f = xz - (cell + 0.5) * 2.6;
                float h = Hash12(cell);
                float2 o = (float2(Hash12(cell + 3.3), Hash12(cell + 7.1)) - 0.5) * 1.2;
                float cone = pow(saturate(1.0 - length(f - o) / (0.6 + h * 0.7)), 2.0) * (2.0 + h * 9.0);
                return _Roof - cone - Noise3(float3(xz * 0.3, 1.0)) * 2.0;
            }

            float3 LakeColor(float2 xz, out float heat)
            {
                float2 flow = xz * 0.35 + float2(AL_TIME * 0.04, AL_TIME * 0.02);
                float n = Fbm3(float3(flow, AL_TIME * 0.03));
                float n2 = Fbm3(float3(flow * 3.0 + 7.0, AL_TIME * 0.06));
                float crack = smoothstep(0.06, 0.0, abs(n - 0.5)) + smoothstep(0.04, 0.0, abs(n2 - 0.5)) * 0.6;
                float pool = smoothstep(0.62, 0.75, n);
                heat = saturate(crack + pool);
                float3 crust = _Crust.rgb * (0.6 + n2);
                return crust + Blackbody(heat * (0.75 + 0.25 * sin(AL_TIME * 2.0 + n * 20.0))) * _Fire.rgb * 0.45;
            }

            // volumetric fire whirl centred at c (on the lake), radius R
            float3 FireWhirl(float3 ro, float3 rd, float3 c, float R, float seed, float tMax, inout float trans)
            {
                // intersect the bounding cylinder
                float2 oc = ro.xz - c.xz;
                float b = dot(oc, rd.xz), a = dot(rd.xz, rd.xz), cc = dot(oc, oc) - R * R;
                float disc = b * b - a * cc;
                if (disc < 0.0) return 0;
                float sq = sqrt(disc);
                float t0 = max((-b - sq) / a, 0.0), t1 = min((-b + sq) / a, tMax);
                if (t1 <= t0) return 0;
                float3 acc = 0;
                const int N = 26;
                float dt = (t1 - t0) / N;
                float t = t0 + Hash12(rd.xy * 300.0 + seed) * dt;
                [loop] for (int s = 0; s < N; s++)
                {
                    float3 p = ro + rd * t;
                    float y = p.y - c.y;
                    if (y > 0.0 && y < _Roof)
                    {
                        float2 q = p.xz - c.xz;
                        float twist = y * 0.45 - AL_TIME * 1.6;
                        q = mul(Rot2(twist), q);
                        float radius = R * (0.35 + 0.55 * (y / _Roof)) * (0.8 + 0.2 * sin(y * 0.7 + AL_TIME + seed));
                        float r = length(q) / radius;
                        float n = Fbm3(float3(q * 1.3, y * 0.5 - AL_TIME * 1.8 + seed));
                        float dens = saturate((1.0 - r) * 1.6 + (n - 0.5) * 1.4) * smoothstep(_Roof, _Roof * 0.5, y);
                        float heat = dens * (1.0 - y / _Roof * 0.6);
                        acc += Blackbody(heat) * _Fire.rgb * 0.5 * dens * dt * trans;
                        trans *= exp(-dens * dt * 0.25);
                    }
                    t += dt;
                }
                return acc;
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float3 ro = float3(sin(AL_TIME * 0.07) * 1.5, 2.2, AL_TIME * _Speed);

                float3 col = float3(0.1, 0.015, 0.005);
                float tHit = 80.0;

                // ----- the lake -----
                if (rd.y < 0.0)
                {
                    float t = -ro.y / rd.y;
                    float3 p = ro + rd * t;
                    float heat;
                    float3 lake = LakeColor(p.xz, heat);
                    col = lerp(lake, float3(0.22, 0.04, 0.01), 1.0 - exp(-t * 0.035));
                    tHit = t;
                }
                else
                {
                    // ----- the cavern roof -----
                    float t = (_Roof - 9.0 - ro.y) / rd.y;
                    bool hit = false;
                    [loop] for (int s = 0; s < 70; s++)
                    {
                        float3 p = ro + rd * t;
                        float dy = RoofY(p.xz) - p.y;
                        if (dy < 0.01 * t) { hit = true; break; }
                        t += dy * 0.5;
                        if (t > 80.0) break;
                    }
                    if (hit)
                    {
                        float3 p = ro + rd * t;
                        float heat;
                        LakeColor(p.xz, heat);
                        float under = 0.4 + 0.6 * Noise3(p * 0.8);
                        col = _Crust.rgb * 0.8 * under + _Fire.rgb * 0.06 * (1.0 + heat) * smoothstep(_Roof, _Roof - 9.0, p.y);
                        col = lerp(col, float3(0.22, 0.04, 0.01), 1.0 - exp(-t * 0.035));
                        tHit = t;
                    }
                }

                // ----- fire whirls, three per 36 units of lake -----
                float trans = 1.0;
                float3 fire = 0;
                float seg = floor(ro.z / 36.0);
                [unroll] for (int k = 0; k < 2; k++)
                {
                    float sid = seg + k;
                    [unroll] for (int j = 0; j < 3; j++)
                    {
                        float h = Hash12(float2(sid, j));
                        float3 c = float3((j - 1.0) * 11.0 + (h - 0.5) * 5.0, 0.0, sid * 36.0 + 12.0 + j * 8.0 + h * 6.0);
                        fire += FireWhirl(ro, rd, c, 4.5 + h * 2.0, h * 31.0, tHit, trans);
                    }
                }
                col = col * trans + fire;

                // ----- embers and ash -----
                float3 g = rd * 26.0 + float3(sin(AL_TIME * 0.5), -AL_TIME * 1.1, -AL_TIME * 0.3);
                float3 cell = floor(g);
                float eh = Hash13(cell);
                float d = length(frac(g) - 0.5);
                col += Blackbody(0.7 + eh * 0.3) * step(0.94, eh) * exp(-d * d * 160.0) * 0.7;
                col += float3(0.25, 0.22, 0.22) * step(0.9, Hash13(cell + 5.0)) * exp(-d * d * 300.0) * 0.12;

                col += PulseRing(rd, float3(0, 0, 1)) * _Fire.rgb * 0.4;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
