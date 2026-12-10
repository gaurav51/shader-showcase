// Trip VI: ayahuasca, the serpent jungle. Night in the rainforest, where people often report great
// serpents, vines and glowing geometric song-patterns. Here the dark sky is woven with maze-like
// line patterns (stepped crosses and meanders from a folded grid, a nod to Amazonian textile
// geometry, not a copy of any design) that light up as if sung. Giant serpents, tubes swept along
// sine paths, coil through a forest of vines, their scales drawn with a hex pattern that shimmers
// in emerald and gold, and fireflies drift between the leaves.
Shader "Psychedelics/Ayahuasca"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Speed ("Drift Speed", Float) = 0.5
        [HDR] _Song ("Song Pattern", Color) = (0.6, 2.4, 1.6, 1)
        [HDR] _Scale ("Serpent Scales", Color) = (0.4, 1.6, 0.7, 1)
        [HDR] _Gold ("Gold", Color) = (2.6, 1.8, 0.5, 1)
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
                half4 _Song;
                half4 _Scale;
                half4 _Gold;
            CBUFFER_END

            // maze-like geometric line pattern on a grid
            float SongPattern(float2 uv)
            {
                float2 id = floor(uv);
                float2 f = frac(uv) - 0.5;
                float h = Hash12(id);
                // stepped cross / meander motif chosen per cell, mirrored
                float2 a = abs(f);
                float stepCross = min(max(a.x, a.y * 3.0), max(a.x * 3.0, a.y));
                float ring = abs(max(a.x, a.y) - 0.38);
                float meander = h > 0.5 ? abs(f.x + f.y * (h > 0.75 ? 1.0 : -1.0)) : abs(a.x - 0.25);
                float d = min(min(abs(stepCross - 0.22), ring), meander);
                return d;
            }

            float Serpent(float3 p, float k, out float u, out float v)
            {
                // a coil swept along z
                float ph = p.z * 0.35 + k * 2.1 + AL_TIME * 0.6;
                float3 c = float3(sin(ph) * (2.2 + k * 0.6) + (k - 1.0) * 2.5, cos(ph * 0.7 + k) * 1.2 + 0.4, p.z);
                float3 q = p - c;
                u = p.z;
                v = atan2(q.y, q.x);
                float r = 0.42 - 0.06 * k;
                return (length(q.xy) - r) * 0.6;
            }

            float Vines(float3 p)
            {
                float2 cell = float2(7.0, 7.0);
                float2 id = floor(p.xz / cell);
                float h = Hash12(id);
                float2 q = p.xz - (id + 0.5) * cell;
                q += float2(sin(p.y * 0.8 + h * 6.0), cos(p.y * 0.7 + h * 4.0)) * 0.35;
                return length(q) - (0.04 + h * 0.05);
            }

            float Map(float3 p, out float mat, out float u, out float v)
            {
                float d = 1e5;
                mat = 0; u = 0; v = 0;
                [unroll] for (int k = 0; k < 3; k++)
                {
                    float uu, vv;
                    float s = Serpent(p, k, uu, vv);
                    if (s < d) { d = s; mat = 1 + k; u = uu; v = vv; }
                }
                float vine = Vines(p);
                if (vine < d) { d = vine; mat = 0; }
                return d;
            }

            float MapD(float3 p) { float m, u, v; return Map(p, m, u, v); }

            float3 Normal(float3 p, float e)
            {
                const float2 k = float2(1, -1);
                return normalize(k.xyy * MapD(p + k.xyy * e) + k.yyx * MapD(p + k.yyx * e) +
                                 k.yxy * MapD(p + k.yxy * e) + k.xxx * MapD(p + k.xxx * e));
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float3 ro = float3(0.0, 0.2, AL_TIME * _Speed);

                // ----- the singing sky -----
                float2 sp = float2(atan2(rd.x, rd.z) / PI * 8.0, rd.y / max(1.0 - abs(rd.y) * 0.6, 0.2) * 8.0);
                float2 warp = float2(sin(sp.y * 0.5 + AL_TIME * 0.4), cos(sp.x * 0.4 - AL_TIME * 0.3)) * (0.15 + AL_TRIP * 0.35);
                float pd = SongPattern(sp + warp);
                float sing = 0.5 + 0.5 * sin(length(sp) * 0.6 - AL_TIME * 2.0);
                float3 col = float3(0.01, 0.02, 0.03) + float3(0.03, 0.0, 0.05) * saturate(rd.y);
                float3 songCol = lerp(_Song.rgb, _Gold.rgb, 0.5 + 0.5 * sin(sp.x * 0.3 + AL_TIME * 0.2));
                col += songCol * exp(-pd * 40.0) * (0.15 + sing * 0.55) * (1.0 + AL_PULSE);

                // ----- jungle march -----
                float t = 0.05, mat = 0, u = 0, v = 0;
                bool hit = false;
                int steps = 0;
                [loop] for (steps = 0; steps < 110; steps++)
                {
                    float3 p = ro + rd * t;
                    float d = Map(p, mat, u, v);
                    if (d < 0.001 * t) { hit = true; break; }
                    t += d * 0.8;
                    if (t > 30.0) break;
                }
                if (hit)
                {
                    float3 p = ro + rd * t;
                    float3 n = Normal(p, 0.001 + 0.0006 * t);
                    float ao = saturate(1.0 - steps / 110.0);
                    float rim = pow(1.0 - saturate(dot(n, -rd)), 3.0);
                    float diff = saturate(dot(n, normalize(float3(0.2, 1.0, -0.3)))) * 0.5 + 0.15;
                    float3 sc;
                    if (mat < 0.5)
                    {
                        sc = float3(0.02, 0.08, 0.04) * diff + _Song.rgb * rim * 0.12;
                        // glowing nodes climbing the vines
                        float node = pow(0.5 + 0.5 * sin(p.y * 4.0 - AL_TIME * 2.5 + p.x), 20.0);
                        sc += _Gold.rgb * node * 0.12;
                    }
                    else
                    {
                        // hex scales
                        float2 su = float2(u * 6.0, v * 2.4);
                        float2 r = float2(1.0, 1.732);
                        float2 h = r * 0.5;
                        float2 a = fmod(abs(su), r) - h;
                        float2 b = fmod(abs(su - h), r) - h;
                        float2 g = dot(a, a) < dot(b, b) ? a : b;
                        float edge = smoothstep(0.42, 0.5, max(abs(g.x), dot(abs(g), normalize(float2(1, 1.732)))));
                        float shimmer = 0.5 + 0.5 * sin(u * 1.5 - AL_TIME * 3.0 + mat * 2.0);
                        float3 body = lerp(_Scale.rgb, _Gold.rgb, shimmer * 0.5) * (0.35 + 0.65 * diff);
                        float belly = smoothstep(0.3, -0.6, sin(v));
                        body = lerp(body, _Gold.rgb * 0.5, belly * 0.5);
                        sc = body * (1.0 - edge * 0.7) * ao + songCol * edge * shimmer * 0.6 + rim * _Song.rgb * 0.5;
                        // a diamond chain pattern along the back
                        float diamond = abs(frac(u * 0.8) - 0.5) + abs(sin(v) * 0.6);
                        sc += _Gold.rgb * smoothstep(0.32, 0.28, diamond) * 0.4;
                    }
                    col = lerp(sc, float3(0.01, 0.03, 0.03), 1.0 - exp(-t * 0.1));
                }

                // fireflies
                float3 g = rd * 30.0 + float3(sin(AL_TIME * 0.3), AL_TIME * 0.2, -AL_TIME * 0.5);
                float fh = Hash13(floor(g));
                float blink = 0.5 + 0.5 * sin(AL_TIME * 3.0 + fh * 40.0);
                col += _Gold.rgb * step(0.96, fh) * exp(-dot(frac(g) - 0.5, frac(g) - 0.5) * 150.0) * blink * 0.8;

                col += PulseRing(rd, float3(0, 0, 1)) * _Song.rgb * 0.4;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
