// Realm II: the soul. A ray-marched Mandelbulb (spherical-coordinate power iteration with an
// analytic distance estimate) hangs in a nebula, slowly turning while its power breathes, so the
// whole form keeps re-growing its petals. Orbit traps colour it with iridescence, glowing veins
// burn where the orbit stays tight, and a halo, light streaks and the pulse ring surround it.
Shader "Afterlife/Mandelbulb Soul"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Distance ("Distance", Float) = 2.6
        _Power ("Power", Float) = 8
        [HDR] _VeinColor ("Vein Colour", Color) = (3.0, 1.2, 0.5, 1)
        [HDR] _HaloColor ("Halo Colour", Color) = (0.7, 0.5, 2.2, 1)
        [HDR] _NebulaA ("Nebula A", Color) = (0.35, 0.08, 0.45, 1)
        [HDR] _NebulaB ("Nebula B", Color) = (0.04, 0.22, 0.4, 1)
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
                float _Power;
                half4 _VeinColor;
                half4 _HaloColor;
                half4 _NebulaA;
                half4 _NebulaB;
            CBUFFER_END

            static float s_Power;

            float MapBulb(float3 p, out float4 trap)
            {
                float3 w = p;
                float m = dot(w, w);
                trap = float4(abs(w), m);
                float dz = 1.0;
                [loop] for (int i = 0; i < 5; i++)
                {
                    float r = sqrt(m) + 1e-6;
                    dz = s_Power * pow(r, s_Power - 1.0) * dz + 1.0;
                    float th = s_Power * acos(clamp(w.y / r, -1.0, 1.0));
                    float ph = s_Power * atan2(w.x, w.z);
                    float rp = pow(r, s_Power);
                    float st, ct, sp, cp;
                    sincos(th, st, ct);
                    sincos(ph, sp, cp);
                    w = p + rp * float3(st * sp, ct, st * cp);
                    m = dot(w, w);
                    trap = min(trap, float4(abs(w), m));
                    if (m > 256.0) break;
                }
                return 0.25 * log(m) * sqrt(m) / dz;
            }

            float3 BulbNormal(float3 p, float e)
            {
                float4 t;
                const float2 k = float2(1, -1);
                return normalize(k.xyy * MapBulb(p + k.xyy * e, t) + k.yyx * MapBulb(p + k.yyx * e, t) +
                                 k.yxy * MapBulb(p + k.yxy * e, t) + k.xxx * MapBulb(p + k.xxx * e, t));
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                s_Power = _Power + sin(AL_TIME * 0.23) * 1.2 + AL_TRIP * 1.0 + AL_PULSE * 0.9;

                float3 centre = float3(0, 0, _Distance);
                float scale = 1.0 + 0.035 * sin(AL_TIME * 0.9) + AL_PULSE * 0.08;
                float3x3 rot;
                {
                    float2x2 ry = Rot2(AL_TIME * 0.12);
                    float2x2 rx = Rot2(sin(AL_TIME * 0.07) * 0.5 + 0.3);
                    // yaw then pitch, applied to points in bulb space
                    rot = float3x3(ry[0][0], 0, ry[0][1], 0, 1, 0, ry[1][0], 0, ry[1][1]);
                    rot = mul(float3x3(1, 0, 0, 0, rx[0][0], rx[0][1], 0, rx[1][0], rx[1][1]), rot);
                }

                // ---------- background: nebula, stars, halo, streaks ----------
                float3 nq = rd * 2.2 + float3(0, 0, AL_TIME * 0.03);
                float n1 = Fbm3(nq + Fbm3(nq * 1.7 + AL_TIME * 0.02) * 1.5);
                float3 col = lerp(_NebulaB.rgb, _NebulaA.rgb, smoothstep(0.3, 0.75, n1)) * smoothstep(0.25, 0.8, n1) * 1.2;
                col += Stars(rd, 70.0);
                float3 axis = normalize(centre);
                float h = length(cross(rd, centre)); // closest approach of the ray to the centre
                float along = dot(rd, centre);
                float halo = along > 0.0 ? exp(-max(h - 1.0 * scale, 0.0) * 2.6) : 0.0;
                float ang = atan2(rd.y, rd.x);
                float streak = pow(saturate(0.5 + 0.5 * sin(ang * 21.0 + AL_TIME * 0.3) * sin(ang * 9.0 - AL_TIME * 0.5)), 6.0);
                col += _HaloColor.rgb * halo * (0.35 + streak * 0.9 + AL_PULSE * 1.5);

                // ---------- march the bulb inside its bounding sphere ----------
                float br = 1.2 * scale;
                float disc = along * along - (dot(centre, centre) - br * br);
                if (disc > 0.0)
                {
                    float sq = sqrt(disc);
                    float t = max(along - sq, 0.0);
                    float tFar = along + sq;
                    float4 trap = 0;
                    float minD = 1e5, d = 1.0;
                    bool hit = false;
                    int steps = 0;
                    [loop] for (steps = 0; steps < 120; steps++)
                    {
                        float3 p = mul(rot, rd * t - centre) / scale;
                        d = MapBulb(p, trap) * scale;
                        minD = min(minD, d);
                        if (d < 0.0004 * t) { hit = true; break; }
                        t += d * 0.85;
                        if (t > tFar) break;
                    }

                    if (hit)
                    {
                        float3 p = mul(rot, rd * t - centre) / scale;
                        float3 n = BulbNormal(p, 0.0004 * t);
                        float3 rdl = mul(rot, rd);
                        float4 tr;
                        MapBulb(p, tr);
                        float ao = saturate(pow(saturate(tr.w), 0.6) * 1.2);
                        float3 alb = Spectrum(tr.w * 0.8 + tr.y * 0.5 + AL_TIME * 0.05 * (1.0 + AL_TRIP));
                        alb = lerp(alb, float3(0.95, 0.9, 1.0), saturate(tr.x * 0.6));
                        float3 L = normalize(mul(rot, float3(0.6, 0.8, -0.5)));
                        float diff = saturate(dot(n, L));
                        float back = saturate(dot(n, -L)) * 0.25;
                        float rim = pow(1.0 - saturate(dot(n, -rdl)), 3.0);
                        float spec = pow(saturate(dot(reflect(rdl, n), L)), 32.0);
                        float veins = exp(-tr.w * 7.0) * (0.6 + 0.4 * sin(AL_TIME * 2.0 + tr.y * 20.0));
                        col = alb * (0.12 + diff * 0.95 + back) * ao;
                        col += spec * 0.8 * ao + rim * _HaloColor.rgb * 1.3;
                        col += _VeinColor.rgb * veins * (1.0 + AL_PULSE * 2.0);
                    }
                    else
                    {
                        col += _HaloColor.rgb * exp(-minD * 18.0) * 0.6;
                    }
                }

                col += PulseRing(rd, axis) * _HaloColor.rgb * 0.6;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
