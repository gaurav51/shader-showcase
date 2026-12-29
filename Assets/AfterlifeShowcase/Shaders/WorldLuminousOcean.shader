// Strange World IV: the luminous ocean. Open water at night on a world with two moons. The surface
// is a sum of sharp waves, exp(sin(x) - 1), each octave turned, sped up and dragged along the slope
// of the ones before it, which bunches the small waves on the big crests as real wind does. It is
// traced as a height field, reflects the sky by Fresnel, and glowing plankton light up wherever
// the water is stirred: on the crests, in drifting blooms and in the ring from your click.
Shader "StrangeWorlds/Luminous Ocean"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Height ("Eye Height", Float) = 1.3
        _Swell ("Swell Height", Float) = 1.5
        [HDR] _Glow ("Plankton Glow", Color) = (0.10, 1.05, 1.25, 1)
        [HDR] _Moon ("Moonlight", Color) = (1.25, 1.2, 1.1, 1)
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
                float _Height;
                float _Swell;
                half4 _Glow;
                half4 _Moon;
            CBUFFER_END

            static const float3 MOON = float3(0.10, 0.30, 0.95);

            // 0..1 wave height
            float Waves(float2 p, int octaves)
            {
                float freq = 0.55, amp = 1.0, speed = 1.1, sum = 0.0, total = 0.0, a = 0.0;
                p += 40.0;
                [loop] for (int k = 0; k < octaves; k++)
                {
                    float2 d = float2(sin(a), cos(a));
                    float x = dot(d, p) * freq + AL_TIME * speed;
                    float w = exp(sin(x) - 1.0);
                    p -= d * w * cos(x) * amp * 0.38;
                    sum += w * amp;
                    total += amp;
                    amp *= 0.80;
                    freq *= 1.19;
                    speed *= 1.07;
                    a += 2.399;
                }
                return sum / total;
            }

            float3 Sky(float3 d, bool stars)
            {
                float up = saturate(d.y);
                float3 c = lerp(_Glow.rgb * float3(0.16, 0.10, 0.15), float3(0.010, 0.018, 0.060), 1.0 - exp(-up * 5.0));
                if (stars) c += (Stars(d, 210.0) + Stars(d, 90.0) * 0.8) * smoothstep(0.0, 0.2, d.y);

                // the galaxy, a tilted band
                float band = dot(d, normalize(float3(0.75, 0.45, -0.35)));
                float dust = Fbm3(d * 5.0);
                c += lerp(float3(0.20, 0.16, 0.34), float3(0.42, 0.26, 0.30), dust) * exp(-band * band * 22.0) * (dust * 1.3 - 0.2) * smoothstep(0.0, 0.3, d.y) * 0.8;

                // the great moon, then the small one
                float3 mn = normalize(MOON);
                float md = acos(clamp(dot(d, mn), -1.0, 1.0));
                float disc = smoothstep(0.172, 0.168, md);
                if (disc > 0.0)
                {
                    float3 r = normalize(cross(float3(0, 1, 0), mn));
                    float2 q = float2(dot(d, r), dot(d, cross(mn, r))) / 0.170;
                    float3 n = float3(q, -sqrt(saturate(1.0 - dot(q, q))));
                    float seas = Fbm3(n * 2.6 + 4.0), pits = Fbm3(n * 11.0);
                    float lit = saturate(dot(n, normalize(float3(-0.75, 0.35, -0.65))));
                    c = lerp(c, _Moon.rgb * lit * (0.45 + 0.75 * smoothstep(0.3, 0.65, seas) + (pits - 0.5) * 0.6), disc);
                }
                c += _Moon.rgb * exp(-md * 5.0) * 0.13 * (1.0 - disc * 0.9);
                float m2 = acos(clamp(dot(d, normalize(float3(-0.52, 0.42, 0.8))), -1.0, 1.0));
                c += float3(1.5, 0.75, 0.5) * (smoothstep(0.034, 0.031, m2) * 0.8 + exp(-m2 * 22.0) * 0.12);
                return c;
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float2 drift = float2(0.0, AL_TIME * 0.35);
                float3 ro = float3(drift.x, _Height + sin(AL_TIME * 0.5) * 0.18, drift.y);
                float3 col = Sky(rd, true);

                if (rd.y < -0.002)
                {
                    // march from the top of the waves to the bottom of the troughs
                    float t = (ro.y - 0.0) / -rd.y;
                    float tMax = (ro.y + _Swell) / -rd.y;
                    float3 p = ro + rd * t;
                    [loop] for (int s = 0; s < 72; s++)
                    {
                        float gap = p.y - (Waves(p.xz, 12) - 1.0) * _Swell;
                        if (gap < 0.002 * t || t > tMax) break;
                        t += gap;
                        p = ro + rd * t;
                    }

                    float e = 0.012 + t * 0.0012;
                    float h0 = Waves(p.xz, 26);
                    float hx = Waves(p.xz + float2(e, 0.0), 26);
                    float hz = Waves(p.xz + float2(0.0, e), 26);
                    float3 n = normalize(float3((h0 - hx) * _Swell, e, (h0 - hz) * _Swell));
                    n = normalize(lerp(n, float3(0, 1, 0), 0.85 * saturate(sqrt(t * 0.012))));   // calm the far water

                    float fres = 0.02 + 0.98 * pow(1.0 - saturate(dot(n, -rd)), 5.0);
                    float3 rf = reflect(rd, n);
                    rf.y = abs(rf.y);
                    float3 deep = float3(0.004, 0.022, 0.040) + _Glow.rgb * 0.025 * h0;
                    float3 water = deep + Sky(rf, false) * fres;
                    float spec = pow(saturate(dot(rf, normalize(MOON))), 260.0);
                    water += _Moon.rgb * spec * 1.6;

                    // plankton: glows where the water is stirred
                    float bloomPatch = smoothstep(0.42, 0.70, Fbm3(float3(p.xz * 0.16, AL_TIME * 0.04)));
                    float crest = pow(smoothstep(0.42, 0.85, h0), 1.6);
                    float specks = pow(Noise3(float3(p.xz * 26.0, AL_TIME * 0.8)), 5.0) * exp(-t * 0.10);
                    float ring = length(p.xz - ro.xz - float2(0.0, 3.0)) - AL_PULSE_AGE * 5.0;
                    float stirred = crest * (0.06 + bloomPatch * 0.9) + specks * (0.4 + bloomPatch * 2.5);
                    stirred += exp(-ring * ring * 1.5) * AL_PULSE * 3.0;
                    water += _Glow.rgb * stirred * (0.8 + AL_TRIP * 1.2);

                    col = lerp(water, Sky(normalize(float3(rd.x, 0.004, rd.z)), false), 1.0 - exp(-t * 0.018));
                }

                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
