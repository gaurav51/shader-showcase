// Strange World I: the supercell. A rotating thunderstorm on an open plain, marched as a volume:
// a striated tower that flares into an anvil overhead, and a funnel wandering down to a skirt of
// dust. The noise is sampled in a frame turned by time plus log(radius), which gives spiral bands
// that rotate forever without winding up. Light comes from the clear strip under the storm, and
// lightning goes off inside the cloud and, now and then, strikes the ground.
Shader "StrangeWorlds/Supercell"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Distance ("Storm Distance", Float) = 13
        _Base ("Cloud Base Height", Float) = 2.6
        _Top ("Cloud Top Height", Float) = 9.2
        [HDR] _Horizon ("Horizon Light", Color) = (1.25, 0.72, 0.34, 1)
        [HDR] _Bolt ("Lightning", Color) = (1.5, 1.7, 2.6, 1)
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
                float _Base;
                float _Top;
                half4 _Horizon;
                half4 _Bolt;
            CBUFFER_END

            // x = strength of the flash, y = random number for this strike
            float2 Flash()
            {
                float t = AL_TIME * 0.45;
                float id = floor(t), f = frac(t);
                float h = Hash12(float2(id, 7.0));
                float env = exp(-f * 7.0) + 0.6 * exp(-abs(f - 0.22) * 30.0);
                return float2(env * step(0.35, h) + AL_PULSE * 1.5, Hash12(float2(id, 3.0)));
            }

            float2 FunnelAxis(float y)
            {
                return float2(sin(y * 0.9 + AL_TIME * 0.25) * 0.45, cos(y * 0.7 + AL_TIME * 0.2) * 0.3) * saturate(1.3 - y / _Base);
            }

            // x = cloud density, y = ground dust density
            float2 Storm(float3 p, bool detail)
            {
                float3 q = p - float3(0.0, 0.0, _Distance);
                float r = length(q.xz);
                float h = p.y - _Base;
                float2 f = q.xz - FunnelAxis(p.y);
                float fr = length(f);
                float up = saturate(p.y / _Base);
                float fR = 0.34 + 0.22 * up + 1.6 * pow(up, 4.0);

                // clear air: no noise value could make cloud, funnel or dust here
                float flare = smoothstep(3.0, 5.2, h);
                if (min(4.4 + h * 0.55 + flare * 22.0 - r, h * 1.6) < -1.8 && fr > fR + 0.3 && (p.y > 1.5 || fr + p.y * 1.1 > 3.4)) return 0;

                float3 s = q;
                s.xz = mul(Rot2(AL_TIME * 0.22 + 1.7 * log(r + 0.6)), q.xz);
                float3 sp = s * float3(0.6, 0.95, 0.6);
                float n = detail ? Fbm3(sp) : Noise3(sp) * 0.62 + 0.16;

                float R = 4.0 + h * 0.55 + 0.4 * sin(h * 4.5 + n * 3.0) + flare * (13.0 + n * 9.0);
                float cloud = saturate((min(R - r, h * 1.6) + (n - 0.5) * 3.8) * 0.9);

                float funnel = saturate((fR - fr + (n - 0.5) * 0.45) * 6.0) * step(p.y, _Base + 0.8);
                cloud = max(cloud, funnel);

                float dust = saturate((1.9 - fr - p.y * 1.1 + (n - 0.5) * 3.0) * 1.4) * smoothstep(1.5, 0.2, p.y);
                return float2(cloud, dust);
            }

            float3 Sky(float3 rd)
            {
                float up = saturate(rd.y);
                float3 c = lerp(_Horizon.rgb, float3(0.10, 0.17, 0.20), 1.0 - exp(-up * 7.0));
                float az = atan2(rd.x, rd.z);
                c *= 0.55 + 0.75 * exp(-pow((az + 0.55) * 1.3, 2.0));
                // rain shafts hanging from the right of the storm
                float shaft = smoothstep(0.25, 0.7, az) * smoothstep(1.7, 1.0, az);
                float streak = 0.75 + 0.25 * Noise3(float3(az * 60.0 + rd.y * 12.0, rd.y * 3.0 + AL_TIME * 0.7, 1.0));
                return lerp(c, float3(0.09, 0.12, 0.13), shaft * streak * 0.85);
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float3 ro = float3(0.0, 0.35, 0.0);
                float2 flash = Flash();
                float3 strike = float3((flash.y - 0.5) * 7.0, _Base + 2.2, _Distance - 2.5);
                float3 L = normalize(float3(-0.55, 0.12, 0.35));

                float3 col = Sky(rd);
                float tEnd = 30.0;
                if (rd.y < 0.0)
                {
                    // open grassland, lit by the horizon and by each flash
                    float t = ro.y / max(-rd.y, 1e-4);
                    float3 p = ro + rd * t;
                    float g = Noise3(float3(p.xz * 1.5, 0.0)) * 0.4 + Noise3(float3(p.xz * float2(60.0, 22.0), 2.0)) * 0.6;
                    float3 ground = lerp(float3(0.05, 0.045, 0.02), float3(0.17, 0.17, 0.06), g) * (0.5 + _Horizon.rgb * 0.7);
                    ground += float3(0.35, 0.4, 0.6) * flash.x * g * exp(-length(p.xz - strike.xz) * 0.12) * 0.7;
                    col = lerp(Sky(normalize(float3(rd.x, 0.005, rd.z))), ground, exp(-t * 0.045));
                    tEnd = min(tEnd, t);
                }
                else
                {
                    tEnd = min(tEnd, (_Top - ro.y) / max(rd.y, 1e-4));

                    // cloud-to-ground bolt: a jagged line in azimuth against elevation
                    float az = atan2(rd.x, rd.z);
                    float baseEl = _Base / _Distance;
                    float el = rd.y / max(length(rd.xz), 1e-3);
                    float x0 = (flash.y > 0.5 ? 0.42 : -0.55) + flash.y * 0.12;
                    float jag = 0.0, amp = 0.05, fr = 14.0;
                    [unroll] for (int k = 0; k < 4; k++)
                    {
                        jag += (Noise3(float3(el * fr, flash.y * 91.0, k)) - 0.5) * amp;
                        amp *= 0.55; fr *= 2.3;
                    }
                    float dx = abs(az - x0 - jag);
                    float bolt = (exp(-dx * 900.0) * 9.0 + exp(-abs(az - x0) * 22.0) * 0.35) * smoothstep(baseEl * 1.6, baseEl * 1.2, el);
                    col += _Bolt.rgb * bolt * flash.x;
                }

                const int STEPS = 60;
                float t0 = 2.0;
                float dt = max(tEnd - t0, 0.0) / STEPS;
                float t = t0 + dt * Hash12(i.positionCS.xy + frac(AL_TIME) * 61.0);
                float trans = 1.0;
                float3 acc = 0;
                [loop] for (int s = 0; s < STEPS; s++)
                {
                    float3 p = ro + rd * t;
                    float2 d = Storm(p, true);
                    float dens = d.x + d.y * 0.7;
                    if (dens > 0.01)
                    {
                        float shade = saturate((d.x - Storm(p + L * 0.9, false).x) * 1.4 + 0.22);
                        float hgt = saturate((p.y - _Base) / (_Top - _Base));
                        float3 body = lerp(float3(0.018, 0.030, 0.032), float3(0.07, 0.10, 0.11), hgt);
                        float3 c = body + _Horizon.rgb * shade * lerp(0.38, 0.12, hgt);
                        c = lerp(c, float3(0.24, 0.15, 0.08), saturate(d.y - d.x));
                        float3 e = p - strike;
                        c += _Bolt.rgb * flash.x * exp(-dot(e, e) * 0.13) * 0.55;
                        float a = 1.0 - exp(-dens * dt * 1.7);
                        c = lerp(c, Sky(rd) * 0.6, 1.0 - exp(-t * 0.012));
                        acc += c * a * trans;
                        trans *= 1.0 - a;
                        if (trans < 0.02) break;
                    }
                    t += dt;
                }
                col = col * trans + acc;
                col += PulseRing(rd, float3(0, 0, 1)) * _Bolt.rgb * 0.15;
                return RealmOut(col * (1.0 + AL_TRIP * 0.3), _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
