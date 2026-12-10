// Cinema IV: the iridescent veil. A vast oily, rainbow membrane stands across a misty marsh, rippling
// like a soap film. Its colour is real thin-film interference: light reflected from the film's two
// faces interferes, and with a thickness that flows (fbm) each wavelength (650, 530, 450 nm) is
// reinforced or cancelled at a different angle. Through the veil, light is refracted and warped
// onto a mutated garden: crystal growths built from small folded fractals (abs, sort, rotate,
// scale), each one a different pastel, glittering in the haze. Soap-film bubbles drift in front.
Shader "InfiniteCinema/Iridescent Veil"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _VeilRadius ("Veil Dome Radius", Float) = 26
        _VeilDistance ("Veil Distance", Float) = 8
        _Thickness ("Film Thickness (nm)", Float) = 420
        _Mist ("Mist", Color) = (0.45, 0.5, 0.5, 1)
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
                float _VeilRadius;
                float _VeilDistance;
                float _Thickness;
                half4 _Mist;
            CBUFFER_END

            static const float GroundY = -1.8;

            float3 ThinFilm(float thicknessNm, float cosT)
            {
                const float n = 1.33;
                float3 lambda = float3(650.0, 530.0, 450.0);
                float phase = 4.0 * PI * n * thicknessNm * cosT;
                return 0.5 + 0.5 * cos(phase / lambda + PI);
            }

            float SphereHit(float3 ro, float3 rd, float3 c, float r, out float tFar)
            {
                float3 oc = ro - c;
                float b = dot(oc, rd);
                float cc = dot(oc, oc) - r * r;
                float h = b * b - cc;
                tFar = -1.0;
                if (h < 0.0) return -1.0;
                h = sqrt(h);
                tFar = -b + h;
                return -b - h;
            }

            float Crystal(float3 p, float seed, out float trap)
            {
                trap = 1e5;
                float s = 1.0;
                p.xz = mul(Rot2(seed * 6.0 + AL_TIME * 0.05), p.xz);
                [unroll] for (int k = 0; k < 5; k++)
                {
                    p = abs(p);
                    if (p.x < p.y) p.xy = p.yx;
                    if (p.x < p.z) p.xz = p.zx;
                    p.xy = mul(Rot2(0.3 + seed * 0.4), p.xy);
                    p = p * 1.7 - float3(0.9, 0.35, 0.25) * 0.7;
                    s *= 1.7;
                    trap = min(trap, length(p));
                }
                float3 b = abs(p) - float3(0.9, 0.08, 0.08);
                return (length(max(b, 0.0)) + min(max(b.x, max(b.y, b.z)), 0.0)) / s;
            }

            // the garden beyond the veil; mat: 0 ground, 1 crystal
            float Garden(float3 p, out float mat, out float hue, out float trap)
            {
                float ground = p.y - GroundY - 0.25 * Noise3(float3(p.xz * 0.3, 0.0));
                float2 cell = floor(p.xz / 5.0);
                float h = Hash12(cell);
                float3 q = p;
                q.xz = (frac(p.xz / 5.0) - 0.5) * 5.0 + (float2(Hash12(cell + 2.0), Hash12(cell + 5.0)) - 0.5) * 1.5;
                q.y -= GroundY + 0.8 + h * 0.8;
                float size = 0.8 + h * 1.0;
                float c = Crystal(q / size, h, trap) * size;
                mat = c < ground ? 1.0 : 0.0;
                hue = h;
                return min(ground, c);
            }

            float GardenD(float3 p) { float m, h, t; return Garden(p, m, h, t); }

            float3 GardenNormal(float3 p, float e)
            {
                const float2 k = float2(1, -1);
                return normalize(k.xyy * GardenD(p + k.xyy * e) + k.yyx * GardenD(p + k.yyx * e) +
                                 k.yxy * GardenD(p + k.yxy * e) + k.xxx * GardenD(p + k.xxx * e));
            }

            float3 Sky(float3 rd, bool inside)
            {
                float3 c = inside ? lerp(float3(0.75, 0.62, 0.85), float3(0.45, 0.75, 0.8), saturate(rd.y * 2.0 + 0.3))
                                  : lerp(_Mist.rgb, float3(0.32, 0.36, 0.4), saturate(rd.y * 2.0));
                return c * (inside ? 0.8 : 0.7);
            }

            float3 Beyond(float3 ro, float3 rd)
            {
                float3 col = Sky(rd, true);
                float t = 0.05, mat = 0, hue = 0, trap = 0;
                bool hit = false;
                int steps = 0;
                [loop] for (steps = 0; steps < 90; steps++)
                {
                    float3 p = ro + rd * t;
                    float d = Garden(p, mat, hue, trap);
                    if (d < 0.001 * t) { hit = true; break; }
                    t += d * 0.8;
                    if (t > 60.0) break;
                }
                if (hit)
                {
                    float3 p = ro + rd * t;
                    float3 n = GardenNormal(p, 0.001 + 0.0005 * t);
                    float ao = saturate(1.0 - steps / 90.0);
                    float diff = saturate(dot(n, normalize(float3(0.3, 1.0, -0.4)))) * 0.6 + 0.4;
                    if (mat > 0.5)
                    {
                        float3 pastel = Palette(hue + trap * 0.15 + AL_TIME * 0.02, float3(0.7, 0.68, 0.75), float3(0.3, 0.3, 0.3), float3(1, 1, 1), float3(0.0, 0.33, 0.67));
                        float fres = pow(1.0 - saturate(dot(n, -rd)), 3.0);
                        float glint = step(0.985, Hash13(floor(p * 40.0))) * (0.5 + 0.5 * sin(AL_TIME * 6.0 + hue * 40.0));
                        col = pastel * diff * ao + ThinFilm(_Thickness * (0.6 + trap * 0.3), saturate(dot(n, -rd))) * fres * 0.8 + glint * 1.5;
                    }
                    else
                    {
                        float lichen = Fbm3(float3(p.xz * 0.8, 1.0));
                        col = lerp(float3(0.22, 0.24, 0.2), Palette(lichen + 0.3, float3(0.55, 0.5, 0.55), float3(0.3, 0.3, 0.3), float3(1, 1, 1), float3(0.0, 0.33, 0.67)) * 0.6, smoothstep(0.45, 0.7, lichen)) * diff * ao;
                    }
                    col = lerp(col, Sky(rd, true) * 0.9, 1.0 - exp(-t * 0.05));
                }
                return col;
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float3 ro = float3(sin(AL_TIME * 0.04) * 1.5, 0.0, sin(AL_TIME * 0.05) * 1.2);   // hover before the veil, never through it
                float3 vc = float3(0.0, GroundY, _VeilDistance + _VeilRadius);

                // the near world: misty marsh
                float3 col = Sky(rd, false);
                if (rd.y < 0.0)
                {
                    float tg = (GroundY - ro.y) / rd.y;
                    float3 gp = ro + rd * tg;
                    float water = smoothstep(0.45, 0.55, Noise3(float3(gp.xz * 0.25, 2.0)));
                    float3 g = lerp(float3(0.12, 0.14, 0.1), Sky(reflect(rd, float3(0, 1, 0)), false) * 0.7, water);
                    col = lerp(g, _Mist.rgb * 0.8, 1.0 - exp(-tg * 0.05));
                }

                // the veil
                float tFar;
                float tv = SphereHit(ro, rd, vc, _VeilRadius, tFar);
                if (tv > 0.0)
                {
                    float3 p = ro + rd * tv;
                    float3 n = normalize(p - vc);
                    // ripples tilt the normal
                    float3 w = p * 0.12 + float3(0, AL_TIME * 0.15, AL_TIME * 0.05);
                    float3 rip = float3(Noise3(w), Noise3(w + 7.3), Noise3(w + 13.1)) - 0.5;
                    n = normalize(n + rip * (0.18 + AL_TRIP * 0.2));
                    float cosT = saturate(dot(n, -rd));
                    float thick = _Thickness * (0.4 + Fbm3(p * 0.12 + float3(0, -AL_TIME * 0.05, 0)) * 1.6);
                    float3 film = ThinFilm(thick, cosT);
                    float R = 0.18 + 0.6 * pow(1.0 - cosT, 4.0);
                    // through the veil, light is bent and warped
                    float3 rr = refract(rd, n, 0.93);
                    rr = normalize(rr + rip * 0.15);
                    float3 beyond = Beyond(p + rr * 0.5, rr);
                    float3 behind = lerp(col, beyond, smoothstep(0.0, 1.0, tv * 0.5));
                    col = behind * (1.0 - R * 0.6) + film * R * 1.4 * (1.0 + AL_PULSE);
                    // the veil fades into the mist where it is far away
                    col = lerp(col, _Mist.rgb * 0.8, (1.0 - exp(-tv * 0.01)) * 0.5);
                }

                // soap-film bubbles drifting by
                [unroll] for (int b = 0; b < 6; b++)
                {
                    float h = Hash12(float2(b, 4.0));
                    float3 c = float3(sin(AL_TIME * 0.11 + b * 1.7) * 3.0, frac(AL_TIME * 0.02 + h) * 4.0 - 1.5, 3.5 + b * 0.8);
                    float r = 0.25 + h * 0.35;
                    float tb;
                    float t0 = SphereHit(ro, rd, ro + c, r, tb);
                    if (t0 > 0.0)
                    {
                        float3 n = normalize(ro + rd * t0 - (ro + c));
                        float cosT = saturate(dot(n, -rd));
                        float3 film = ThinFilm(_Thickness * (0.7 + 0.6 * Noise3(n * 3.0 + AL_TIME * 0.3)), cosT);
                        col = col * 0.92 + film * (0.08 + 0.7 * pow(1.0 - cosT, 3.0));
                    }
                }

                col += PulseRing(rd, float3(0, 0, 1)) * float3(1.2, 1.2, 1.4) * 0.4;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
