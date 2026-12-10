// Trip IV: mescaline, the desert sun mandala. Vivid, saturated colour and bold geometry laid
// over the world. You skim over dunes (sharp-crested ridges from |sin| of a wind-warped
// coordinate) whose sand glows in shifting desert colours. The low sun becomes a vast mandala:
// concentric rings of zigzags, stepped diamonds, dots and petals, each turning its own way, with
// rays of colour fanning across the sky and heat shimmer bending everything near the horizon.
Shader "Psychedelics/Mescaline"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Speed ("Glide Speed", Float) = 1.0
        _MandalaSize ("Mandala Size", Float) = 0.75
        [HDR] _Sun ("Sun", Color) = (3.0, 1.9, 0.9, 1)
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
                float _MandalaSize;
                half4 _Sun;
            CBUFFER_END

            float Dunes(float2 xz)
            {
                float2 w = xz + float2(Noise3(float3(xz * 0.08, 1.0)), Noise3(float3(xz * 0.08, 7.0))) * 6.0;
                float h = (1.0 - abs(sin(w.x * 0.25 + w.y * 0.08))) * 1.4;
                h += (1.0 - abs(sin(w.x * 0.6 - w.y * 0.3))) * 0.35;
                h += Noise3(float3(xz * 0.5, 3.0)) * 0.15;
                return h - 1.6;
            }

            float3 Mandala(float2 q)
            {
                float r = length(q) / _MandalaSize;
                float a = atan2(q.y, q.x);
                float3 col = 0;
                float alpha = 0;
                // ring layout: (inner radius, motif, segments)
                [unroll] for (int k = 0; k < 7; k++)
                {
                    float r0 = 0.12 + k * 0.125;
                    float r1 = r0 + 0.11;
                    float inRing = step(r0, r) * step(r, r1);
                    float u = (r - r0) / (r1 - r0);
                    float n = 6.0 + k * 6.0;
                    float spin = (k % 2 == 0 ? 1.0 : -1.0) * AL_TIME * (0.05 + k * 0.012) * (1.0 + AL_TRIP);
                    float s = frac((a + spin) / TAU * n);
                    float motif;
                    int m = k % 4;
                    if (m == 0) motif = step(abs(s - 0.5) * 2.0, u);                               // zigzag
                    else if (m == 1) motif = step(abs(s - 0.5) + abs(u - 0.5), 0.35);              // diamonds
                    else if (m == 2) motif = step(length(float2(s - 0.5, (u - 0.5) * 0.6)), 0.28); // dots
                    else motif = step(u, 0.5 + 0.5 * cos((s - 0.5) * PI * 1.6));                   // petals
                    float3 c1 = Palette(k * 0.19 + AL_TIME * 0.03, float3(0.6, 0.4, 0.45), float3(0.45, 0.4, 0.45), float3(1, 1, 1), float3(0.0, 0.25, 0.55));
                    float3 c2 = Palette(k * 0.19 + 0.5 + AL_TIME * 0.03, float3(0.6, 0.4, 0.45), float3(0.45, 0.4, 0.45), float3(1, 1, 1), float3(0.0, 0.25, 0.55));
                    float edge = smoothstep(0.08, 0.0, min(u, 1.0 - u));
                    col += inRing * (lerp(c2 * 0.5, c1 * 1.6, motif) + _Sun.rgb * edge * 0.4);
                    alpha += inRing;
                }
                // blazing centre
                col += _Sun.rgb * smoothstep(0.13, 0.0, r) * 2.0 * (1.0 + 0.2 * sin(AL_TIME * 3.0));
                alpha += smoothstep(0.13, 0.1, r);
                return col * saturate(alpha) + _Sun.rgb * exp(-max(r - 1.0, 0.0) * 3.0) * 0.15;
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                // heat shimmer near the horizon
                float shimmer = exp(-abs(rd.y) * 12.0);
                rd.y += (Noise3(float3(rd.xz * 60.0, AL_TIME * 3.0)) - 0.5) * 0.006 * shimmer * (1.0 + AL_TRIP);
                rd = normalize(rd);

                float3 ro = float3(sin(AL_TIME * 0.05) * 4.0, 0.0, AL_TIME * _Speed);
                ro.y = Dunes(ro.xz) + 1.1;

                float3 sunDir = normalize(float3(0.0, 0.16, 1.0));
                // sky: banded rays of colour fanning out from the sun
                float3 sky = lerp(float3(0.9, 0.35, 0.3), float3(0.2, 0.1, 0.45), saturate(rd.y * 1.8));
                float ra = atan2(rd.y - sunDir.y, rd.x);
                float rays = step(0.5, frac(ra / TAU * 24.0 + AL_TIME * 0.01));
                sky = lerp(sky, sky * float3(1.2, 0.8, 1.3), rays * 0.5 * saturate(rd.y * 4.0));
                float3 col = sky;
                if (rd.z > 0.0)
                {
                    float2 q = rd.xy / rd.z - sunDir.xy / sunDir.z;
                    col += Mandala(q) * (1.0 + AL_PULSE * 0.8);
                }

                // dunes
                float t = 0.05;
                bool hit = false;
                [loop] for (int s = 0; s < 110; s++)
                {
                    float3 p = ro + rd * t;
                    float dy = p.y - Dunes(p.xz);
                    if (dy < 0.002 * t) { hit = true; break; }
                    t += dy * 0.5 + 0.005 * t;
                    if (t > 70.0) break;
                }
                if (hit)
                {
                    float3 p = ro + rd * t;
                    float e = 0.03;
                    float3 n = normalize(float3(Dunes(p.xz - float2(e, 0)) - Dunes(p.xz + float2(e, 0)), 2.0 * e,
                                                Dunes(p.xz - float2(0, e)) - Dunes(p.xz + float2(0, e))));
                    float diff = saturate(dot(n, sunDir));
                    float ripples = 0.5 + 0.5 * sin(dot(p.xz, float2(3.0, 1.2)) + Noise3(p * 2.0) * 3.0);
                    float3 sandA = Palette(p.y * 0.3 + AL_TIME * 0.02, float3(0.75, 0.45, 0.35), float3(0.25, 0.25, 0.3), float3(1, 1, 1), float3(0.0, 0.1, 0.3));
                    float3 shade = float3(0.35, 0.12, 0.45);
                    col = lerp(shade, sandA * 1.3, diff) * (0.85 + ripples * 0.15);
                    col += _Sun.rgb * pow(saturate(dot(reflect(rd, n), sunDir)), 40.0) * 0.4;
                    // the mandala's colour bleeds onto the dunes
                    col += Spectrum(length(p.xz - ro.xz) * 0.05 - AL_TIME * 0.2) * exp(-abs(sin(length(p.xz - ro.xz) * 0.5 - AL_TIME))) * 0.15 * (0.5 + AL_TRIP);
                    col = lerp(col, sky, 1.0 - exp(-t * 0.025));
                }

                col += PulseRing(rd, sunDir) * _Sun.rgb * 0.4;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
