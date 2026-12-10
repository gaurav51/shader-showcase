// Cinema II: the folding city. You glide down a night street while the city bends reality. The city
// is domain-repeated blocks with hashed heights and lit windows; a mirror at the sky hangs a second
// city upside down overhead. On a slow cycle the world folds: the streets ahead curl up around you
// (space rotated about the street axis by an amount that grows with distance, so the far city
// becomes a tube) and kaleidoscopic folds (mirror, rotate, mirror) split the avenues into crossing
// copies of themselves. Then it all unfolds flat again.
Shader "InfiniteCinema/Folding City"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Speed ("Glide Speed", Float) = 3
        _Cell ("Block Size", Float) = 6
        _SkyMirror ("Mirror Height", Float) = 16
        [HDR] _WindowWarm ("Window Warm", Color) = (2.6, 1.7, 0.8, 1)
        [HDR] _WindowCool ("Window Cool", Color) = (0.8, 1.6, 2.6, 1)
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
                float _Cell;
                float _SkyMirror;
                half4 _WindowWarm;
                half4 _WindowCool;
            CBUFFER_END

            static float s_Fold, s_CamZ;

            float Box(float3 p, float3 b)
            {
                float3 q = abs(p) - b;
                return length(max(q, 0.0)) + min(max(q.x, max(q.y, q.z)), 0.0);
            }

            float3 Fold(float3 p)
            {
                // curl: rotate about the street axis (at mirror height / 2) by an angle growing with distance
                float ahead = max(p.z - s_CamZ, 0.0);
                float curl = s_Fold * 1.6 * smoothstep(6.0, 70.0, ahead);
                float2 c = float2(0.0, _SkyMirror * 0.5);
                p.xy = mul(Rot2(curl), p.xy - c) + c;
                // kaleidoscope: mirror, rotate, mirror
                // (pivoted on the camera, so the street you are on always stays clear)
                p.x = abs(p.x);
                p.z -= s_CamZ;
                p.xz = mul(Rot2(s_Fold * 0.35 * smoothstep(4.0, 30.0, abs(p.z))), p.xz);
                p.z += s_CamZ;
                p.x = abs(p.x);
                // a second city hanging from the sky
                p.y = _SkyMirror - abs(p.y - _SkyMirror);
                return p;
            }

            float City(float3 p, out float3 q, out float2 id, out float h)
            {
                id = floor(p.xz / _Cell);
                q = p;
                q.xz = (frac(p.xz / _Cell) - 0.5) * _Cell;
                h = Hash12(id);
                float H = 2.0 + h * h * 11.0;
                float2 hs = float2(1.9 + Hash12(id + 3.0) * 0.4, 1.8 + Hash12(id + 7.0) * 0.5);
                float b = Box(q - float3(0, H * 0.5, 0), float3(hs.x, H * 0.5, hs.y));
                float tier = Box(q - float3(0, H + 1.2, 0), float3(hs.x * 0.6, 1.2, hs.y * 0.6)) + step(h, 0.6) * 100.0;
                float ground = p.y;
                return min(min(b, tier), ground);
            }

            float Map(float3 p)
            {
                float3 q; float2 id; float h;
                return City(Fold(p), q, id, h);
            }

            float3 Normal(float3 p, float e)
            {
                const float2 k = float2(1, -1);
                return normalize(k.xyy * Map(p + k.xyy * e) + k.yyx * Map(p + k.yyx * e) +
                                 k.yxy * Map(p + k.yxy * e) + k.xxx * Map(p + k.xxx * e));
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                s_Fold = smoothstep(0.15, 0.85, 0.5 - 0.5 * cos(AL_TIME * 0.14)) * (0.8 + AL_TRIP * 0.4);
                s_CamZ = AL_TIME * _Speed;
                float3 ro = float3(0.0, 1.6, s_CamZ);     // the street runs along x = 0, a cell edge

                float3 sky = lerp(float3(0.12, 0.08, 0.2), float3(0.02, 0.03, 0.08), saturate(rd.y * 1.5 + 0.3));
                sky += float3(0.6, 0.25, 0.3) * exp(-abs(rd.y) * 8.0) * 0.4;
                float3 col = sky;
                float3 fogC = float3(0.1, 0.08, 0.18);

                float t = 0.05;
                bool hit = false;
                int steps = 0;
                [loop] for (steps = 0; steps < 140; steps++)
                {
                    float3 p = ro + rd * t;
                    float d = Map(p);
                    if (d < 0.0008 * t) { hit = true; break; }
                    t += d * 0.55;
                    if (t > 120.0) break;
                }
                if (hit)
                {
                    float3 p = ro + rd * t;
                    float3 n = Normal(p, 0.001 + 0.0005 * t);
                    float3 fp = Fold(p);
                    float3 q; float2 id; float h;
                    City(fp, q, id, h);
                    float ao = saturate(1.0 - steps / 140.0);
                    if (fp.y < 0.02)
                    {
                        // wet street with lane lines
                        float lane = smoothstep(0.06, 0.0, abs(abs(q.x) - _Cell * 0.5) - 0.02) * step(0.5, frac(fp.z * 0.25));
                        col = float3(0.03, 0.03, 0.05) + float3(1.4, 1.2, 0.8) * lane * 0.4;
                        col += _WindowWarm.rgb * 0.04 * Noise3(fp * 2.0);
                    }
                    else
                    {
                        // building faces with a grid of windows
                        float3 nl = abs(n);
                        float u = nl.x > nl.z ? fp.z : fp.x;
                        float2 w = float2(u / 0.55, fp.y / 0.75);
                        float2 wf = frac(w);
                        float2 wi = floor(w);
                        float pane = step(0.18, wf.x) * step(wf.x, 0.82) * step(0.2, wf.y) * step(wf.y, 0.8);
                        float lit = step(0.58, Hash13(float3(wi, id.x * 13.0 + id.y * 7.0)));
                        float3 wc = Hash13(float3(wi + 5.0, id.x)) > 0.7 ? _WindowCool.rgb : _WindowWarm.rgb;
                        float flick = 0.85 + 0.15 * sin(AL_TIME * 3.0 + Hash13(float3(wi, 9.0)) * 50.0);
                        col = float3(0.05, 0.05, 0.08) * (0.5 + 0.5 * ao) + wc * pane * lit * flick * 0.45;
                        col += float3(0.3, 0.2, 0.4) * pow(1.0 - saturate(dot(n, -rd)), 4.0) * 0.2;
                    }
                    col = lerp(col, fogC, 1.0 - exp(-t * 0.018));
                }

                col += PulseRing(rd, float3(0, 0, 1)) * _WindowWarm.rgb * 0.4;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
