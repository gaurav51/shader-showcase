// AI realm I: server heaven, where the GPUs rest. You float down an endless aisle of white server
// racks standing on clouds. Racks are domain-repeated boxes (rows every 6 units across, every 1.3
// along); the face of each rack is a grid of status LEDs, each blinking on its own hashed clock.
// A halo turns above every rack, light pours down from above through the haze, and everything
// fades into gold-white with distance.
Shader "AIAfterlife/Server Heaven"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Speed ("Float Speed", Float) = 0.9
        [HDR] _Led ("LED", Color) = (0.4, 2.6, 1.4, 1)
        [HDR] _LedAlt ("LED Alt", Color) = (0.6, 1.2, 2.8, 1)
        [HDR] _Halo ("Halo", Color) = (2.8, 2.2, 1.2, 1)
        _Heaven ("Heaven Haze", Color) = (1.0, 0.93, 0.82, 1)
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
                half4 _Led;
                half4 _LedAlt;
                half4 _Halo;
                half4 _Heaven;
            CBUFFER_END

            static const float CellX = 6.0;
            static const float CellZ = 1.3;
            static const float3 RackHalf = float3(0.9, 1.7, 0.6);
            static const float FloorY = -1.7;

            float Box(float3 p, float3 b)
            {
                float3 q = abs(p) - b;
                return length(max(q, 0.0)) + min(max(q.x, max(q.y, q.z)), 0.0);
            }

            // mat: 0 rack, 1 halo
            float Map(float3 p, out float mat)
            {
                float3 q = p;
                q.x = Mod1(p.x, CellX) - CellX * 0.5;   // racks at x = ±3, ±9 ..., aisle at 0
                q.z = Mod1(p.z, CellZ) - CellZ * 0.5;
                float rack = Box(q - float3(0, FloorY + RackHalf.y, 0), RackHalf) - 0.02;
                float3 hq = q - float3(0, FloorY + RackHalf.y * 2.0 + 0.45, 0);
                float halo = length(float2(length(hq.xz) - 0.36, hq.y)) - 0.025;
                mat = halo < rack ? 1.0 : 0.0;
                return min(rack, halo);
            }

            float MapD(float3 p) { float m; return Map(p, m); }

            float3 Normal(float3 p, float e)
            {
                const float2 k = float2(1, -1);
                return normalize(k.xyy * MapD(p + k.xyy * e) + k.yyx * MapD(p + k.yyx * e) +
                                 k.yxy * MapD(p + k.yxy * e) + k.xxx * MapD(p + k.xxx * e));
            }

            float3 Leds(float3 p, float3 n)
            {
                // the face that looks into the aisle
                if (abs(n.x) < 0.7) return 0;
                float2 cellId = float2(floor(p.x / CellX), floor(p.z / CellZ));
                float2 f = float2(Mod1(p.z, CellZ) - CellZ * 0.5, p.y - FloorY);
                // a rack is a stack of 1U servers; each server row has a strip of LEDs
                float rowH = 0.11;
                float row = floor(f.y / rowH);
                float ry = frac(f.y / rowH);
                float col = floor((f.x + 0.5) / 0.07);
                float cx = frac((f.x + 0.5) / 0.07);
                if (row < 1.0 || row > 29.0 || abs(f.x) > 0.48) return 0;
                float3 id = float3(cellId * 37.0 + float2(n.x > 0 ? 0 : 11, 0), row * 7.0 + col);
                float h = Hash13(id);
                float rate = 1.0 + h * 6.0;
                float on = step(0.45, Hash13(id + floor(AL_TIME * rate + h * 10.0)));
                float dotShape = exp(-(pow(cx - 0.5, 2.0) + pow(ry - 0.5, 2.0) * 0.6) * 80.0);
                float3 c = h < 0.75 ? _Led.rgb : (h < 0.93 ? _LedAlt.rgb : float3(2.8, 1.4, 0.3));
                float seam = smoothstep(0.03, 0.0, abs(ry - 0.02));
                return c * dotShape * on * (1.0 + AL_PULSE) - seam * 0.03;
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float3 ro = float3(0.0, 0.1 + sin(AL_TIME * 0.3) * 0.15, AL_TIME * _Speed);

                // heaven above: bright haze, sun shafts
                float3 sky = _Heaven.rgb * (0.55 + 0.45 * saturate(rd.y));
                float shafts = pow(saturate(rd.y), 3.0) * (0.6 + 0.4 * sin(atan2(rd.x, rd.z) * 14.0 + AL_TIME * 0.2));
                sky += _Halo.rgb * shafts * 0.12;
                float3 col = sky;

                // clouds underfoot
                if (rd.y < 0.0)
                {
                    float t = (FloorY - ro.y) / rd.y;
                    float3 p = ro + rd * t;
                    float c = Fbm3(float3(p.xz * 0.35, AL_TIME * 0.05));
                    float3 cloud = lerp(_Heaven.rgb * 0.55, _Heaven.rgb * 1.05, smoothstep(0.3, 0.75, c));
                    col = lerp(cloud, sky, 1.0 - exp(-t * 0.04));
                }

                float t = 0.02, mat = 0;
                bool hit = false;
                int steps = 0;
                float3 haloGlow = 0;
                [loop] for (steps = 0; steps < 110; steps++)
                {
                    float3 p = ro + rd * t;
                    float d = Map(p, mat);
                    if (mat > 0.5) haloGlow += _Halo.rgb * exp(-max(d, 0.0) * 30.0) * 0.012 * exp(-t * 0.05);
                    if (d < 0.0008 * t) { hit = true; break; }
                    t += d * 0.85;
                    if (t > 60.0 || p.y < FloorY - 0.2) break;
                }
                if (hit)
                {
                    float3 p = ro + rd * t;
                    float3 n = Normal(p, 0.001 + 0.0004 * t);
                    float ao = saturate(1.0 - steps / 110.0);
                    float3 sc;
                    if (mat > 0.5)
                    {
                        sc = _Halo.rgb * 1.4;
                    }
                    else
                    {
                        float top = saturate(n.y);
                        float diff = 0.45 + 0.55 * saturate(dot(n, normalize(float3(0.2, 1.0, 0.1))));
                        float hgt = saturate((p.y - FloorY) / (RackHalf.y * 2.0));
                        float3 body = float3(0.9, 0.9, 0.93) * diff * (0.55 + 0.45 * hgt) * ao;
                        body *= 0.6;
                        body += _Heaven.rgb * top * 0.3;
                        sc = body + Leds(p, n);
                        // vents: thin horizontal grooves catching the light
                        sc *= 0.92 + 0.08 * step(0.5, frac((p.y - FloorY) / 0.11));
                    }
                    col = lerp(sc, _Heaven.rgb * (0.8 + 0.2 * saturate(rd.y + 0.5)), 1.0 - exp(-t * 0.055));
                }
                col += haloGlow;

                // drifting motes of light
                float3 g = rd * 40.0 + float3(0, AL_TIME * 0.4, -AL_TIME * 0.6);
                float mh = Hash13(floor(g));
                col += _Halo.rgb * step(0.96, mh) * exp(-dot(frac(g) - 0.5, frac(g) - 0.5) * 120.0) * 0.5;

                col += PulseRing(rd, float3(0, 0, 1)) * _Led.rgb * 0.4;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
