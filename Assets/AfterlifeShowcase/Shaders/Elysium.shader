// Realm XVII: Elysium, the fields of the blessed. You glide over soft golden hills in an endless
// late afternoon. Meadows (a heightfield of gentle sines and fbm) are speckled with flowers from
// hashed cells; rivers of liquid light wind along the valley floors and flow. In the sky, islands
// float with waterfalls of light pouring off their edges, a rainbow arcs 42 degrees from the point
// opposite the sun (where real rainbows sit), sun rays fan out, and lanterns of souls rise.
Shader "Afterlife/Elysium"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Speed ("Glide Speed", Float) = 0.9
        _Grass ("Meadow", Color) = (0.55, 0.62, 0.22, 1)
        [HDR] _Sun ("Sun", Color) = (3.0, 2.3, 1.4, 1)
        [HDR] _River ("River Of Light", Color) = (1.6, 2.2, 2.6, 1)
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
                half4 _Grass;
                half4 _Sun;
                half4 _River;
            CBUFFER_END

            static const float RiverLevel = -1.25;

            float Height(float2 xz)
            {
                float h = sin(xz.x * 0.18) * cos(xz.y * 0.15) * 1.6 + sin(xz.x * 0.41 + xz.y * 0.27) * 0.6;
                h += (Noise3(float3(xz * 0.35, 0.0)) - 0.5) * 0.6;
                return max(h, RiverLevel + (h - RiverLevel) * 0.15);   // flatten where the river lies
            }

            float3 Sky(float3 rd, float3 sunDir)
            {
                float sc = saturate(dot(rd, sunDir));
                float3 sky = lerp(float3(1.0, 0.78, 0.55), float3(0.45, 0.6, 0.95), saturate(rd.y * 1.8));
                sky *= 0.75;
                sky += _Sun.rgb * (pow(sc, 500.0) * 3.0 + pow(sc, 16.0) * 0.25);
                // sun rays
                float3 sp = rd - sunDir * dot(rd, sunDir);
                float ang = atan2(sp.y, sp.x);
                sky += _Sun.rgb * pow(sc, 6.0) * pow(0.5 + 0.5 * sin(ang * 22.0 + AL_TIME * 0.15), 6.0) * 0.12;
                // rainbow: 42 degrees from the antisolar point
                float anti = acos(clamp(dot(rd, -sunDir), -1.0, 1.0));
                float bow = (anti - 0.70) / 0.035;
                if (abs(bow) < 1.0 && rd.y > -0.02)
                    sky += Spectrum(bow * 0.5 + 0.5) * (1.0 - bow * bow) * 0.35 * smoothstep(-0.02, 0.1, rd.y);
                // clouds
                if (rd.y > 0.0)
                {
                    float2 cp = rd.xz / (rd.y + 0.1) * 0.6 + AL_TIME * 0.01;
                    float c = smoothstep(0.5, 0.8, Fbm3(float3(cp, 0.0)));
                    sky = lerp(sky, float3(1.15, 1.0, 0.9) * (0.7 + 0.5 * sc), c * 0.6);
                }
                return sky;
            }

            // floating islands drawn on the sky, with falls of light
            float3 Islands(float3 rd, float3 sky)
            {
                float az = atan2(rd.x, rd.z);
                float el = rd.y;
                float3 col = sky;
                [unroll] for (int k = 0; k < 4; k++)
                {
                    float ia = (k - 1.5) * 0.9 + sin(AL_TIME * 0.02 + k) * 0.05;
                    float ie = 0.25 + Hash12(float2(k, 2.0)) * 0.2 + sin(AL_TIME * 0.3 + k * 2.0) * 0.006;
                    float w = 0.12 + Hash12(float2(k, 5.0)) * 0.1;
                    float u = (az - ia) / w;
                    float v = (el - ie) / w;
                    float jag = Fbm3(float3(u * 3.0, k, 0.0));
                    float treeTop = step(0.6, Hash12(float2(floor(u * 9.0), k))) * smoothstep(0.16, 0.06, length(float2(frac(u * 9.0) - 0.5, (v - 0.1) * 6.0)));
                    float body = ((abs(u) < 1.0 && v < 0.08 && v > -(1.0 - u * u) * (0.9 + jag * 0.6)) || treeTop > 0.5) ? 1.0 : 0.0;
                    float grass = smoothstep(0.08, 0.04, v) * smoothstep(0.0, 0.04, v);
                    if (body > 0.5)
                    {
                        float strata = 0.85 + 0.15 * sin(v * 40.0 + jag * 6.0);
                        float3 rock = lerp(float3(0.32, 0.22, 0.2), float3(0.75, 0.58, 0.45), saturate(v + 1.0)) * strata;
                        float top = smoothstep(-0.12, 0.0, v);
                        col = lerp(rock, _Grass.rgb * 1.1 + float3(0.1, 0.08, 0.0), top);
                        // a few blossoming trees on top
                        float trees = step(0.6, Hash12(float2(floor(u * 9.0), k))) * smoothstep(0.16, 0.06, length(float2(frac(u * 9.0) - 0.5, (v - 0.1) * 6.0)));
                        col = lerp(col, float3(1.0, 0.75, 0.8), trees);
                        col = lerp(col, sky, 0.18);
                    }
                    // waterfall of light from the island's edge
                    float fx = abs(u - 0.55 + Hash12(float2(k, 9.0)) * 0.3);
                    if (fx < 0.08 && v < 0.0 && v > -2.5)
                    {
                        float stream = 0.5 + 0.5 * sin(v * 40.0 + AL_TIME * 8.0 + fx * 60.0);
                        col += _River.rgb * (1.0 - fx / 0.08) * (0.4 + 0.6 * stream) * smoothstep(-2.5, -0.5, v) * 0.5;
                    }
                }
                return col;
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float3 sunDir = normalize(float3(-0.35, 0.2, -1.0));   // behind you, so the rainbow arcs ahead
                float3 ro = float3(sin(AL_TIME * 0.05) * 3.0, 0.0, AL_TIME * _Speed);
                ro.y = Height(ro.xz) + 1.4;

                float3 sky = Sky(rd, sunDir);
                float3 col = Islands(rd, sky);

                float t = 0.05;
                bool hit = false;
                [loop] for (int s = 0; s < 110; s++)
                {
                    float3 p = ro + rd * t;
                    float dy = p.y - Height(p.xz);
                    if (dy < 0.002 * t) { hit = true; break; }
                    t += dy * 0.5;
                    if (t > 70.0) break;
                }
                if (hit)
                {
                    float3 p = ro + rd * t;
                    float e = 0.03;
                    float3 n = normalize(float3(Height(p.xz - float2(e, 0)) - Height(p.xz + float2(e, 0)), 2.0 * e,
                                                Height(p.xz - float2(0, e)) - Height(p.xz + float2(0, e))));
                    float diff = saturate(dot(n, sunDir));
                    float ripple = Noise3(float3(p.xz * 3.0, 0.0));
                    float3 meadow = lerp(_Grass.rgb * 0.5, _Grass.rgb * 1.2 + float3(0.25, 0.15, 0.0), diff) * (0.85 + 0.3 * ripple);
                    // flowers
                    float2 fc = floor(p.xz * 6.0);
                    float fh = Hash12(fc);
                    float2 ff = frac(p.xz * 6.0) - 0.5;
                    float flower = step(0.86, fh) * smoothstep(0.25, 0.1, length(ff)) * exp(-t * 0.08);
                    float3 petal = fh > 0.95 ? float3(1.2, 1.1, 1.0) : (fh > 0.91 ? float3(1.2, 0.55, 0.7) : float3(1.3, 0.95, 0.3));
                    col = lerp(meadow, petal, flower);
                    // river of light along the valley floor
                    float river = smoothstep(RiverLevel + 0.12, RiverLevel + 0.02, p.y);
                    if (river > 0.0)
                    {
                        float flow = 0.5 + 0.5 * sin(dot(p.xz, float2(0.3, 1.0)) * 3.0 - AL_TIME * 2.0 + Noise3(float3(p.xz, AL_TIME * 0.3)) * 4.0);
                        float3 water = _River.rgb * (0.18 + 0.22 * flow) + Sky(reflect(rd, float3(0, 1, 0)), sunDir) * 0.35;
                        col = lerp(col, water, river);
                    }
                    col = lerp(col, sky * 0.95 + float3(0.1, 0.08, 0.05), 1.0 - exp(-t * 0.035));
                }

                // lanterns of souls rising
                float3 g = rd * 22.0 + float3(0, -AL_TIME * 0.35, -AL_TIME * 0.2);
                float3 c = floor(g);
                float lh = Hash13(c);
                float ld = length(frac(g) - 0.5);
                col += _Sun.rgb * step(0.965, lh) * (exp(-ld * ld * 90.0) * 0.5 + exp(-ld * 14.0) * 0.06) * (0.7 + 0.3 * sin(AL_TIME * 2.0 + lh * 30.0));

                col += PulseRing(rd, sunDir) * _Sun.rgb * 0.3;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
