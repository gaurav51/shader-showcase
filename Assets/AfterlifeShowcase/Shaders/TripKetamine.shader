// Trip V: ketamine, the K-hole. Dissociation: detached, slowed, drifting backward away from
// yourself through a vast cold void. Wireframe cubes (box-frame distance fields, each cell turned
// its own way) hang in the fog at every distance as the view slowly recedes. Ahead a tesseract,
// a 4D hypercube, rotates in the xw and yw planes and is projected into 3D, its 32 edges drawn as
// glowing lines by ray-to-segment distance. It is drawn twice, slightly apart (double vision), and
// the whole void gently stretches and slows.
Shader "Psychedelics/Ketamine"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Drift ("Backward Drift", Float) = 0.35
        _Cell ("Lattice Cell", Float) = 6
        [HDR] _Wire ("Wire", Color) = (0.9, 1.4, 2.2, 1)
        [HDR] _Tesseract ("Tesseract", Color) = (1.6, 2.2, 2.8, 1)
        _Void ("Void", Color) = (0.05, 0.06, 0.09, 1)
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
                float _Drift;
                float _Cell;
                half4 _Wire;
                half4 _Tesseract;
                half4 _Void;
            CBUFFER_END

            float BoxFrame(float3 p, float3 b, float e)
            {
                p = abs(p) - b;
                float3 q = abs(p + e) - e;
                return min(min(
                    length(max(float3(p.x, q.y, q.z), 0.0)) + min(max(p.x, max(q.y, q.z)), 0.0),
                    length(max(float3(q.x, p.y, q.z), 0.0)) + min(max(q.x, max(p.y, q.z)), 0.0)),
                    length(max(float3(q.x, q.y, p.z), 0.0)) + min(max(q.x, max(q.y, p.z)), 0.0));
            }

            float Map(float3 p)
            {
                float3 id = floor(p / _Cell);
                float3 q = p - (id + 0.5) * _Cell;
                float h = Hash13(id);
                q.xy = mul(Rot2(h * 6.0 + AL_TIME * 0.05 * (h - 0.5)), q.xy);
                q.yz = mul(Rot2(h * 4.0), q.yz);
                float s = 0.6 + h * 1.1;
                return BoxFrame(q, float3(s, s, s), 0.02);
            }

            // distance from the ray (origin 0, dir rd) to segment ab; z = ray depth at the closest point
            float RaySegment(float3 rd, float3 a, float3 b, out float depth)
            {
                float3 ba = b - a;
                float3 oa = -a;
                float bb = dot(ba, ba), bd = dot(ba, rd), od = dot(oa, rd), ob = dot(oa, ba);
                float denom = bb - bd * bd;
                float s = saturate((ob - bd * od) / max(denom, 1e-5));
                float3 pt = a + ba * s;
                depth = max(dot(pt, rd), 0.0);
                return length(cross(rd, pt));
            }

            float3 Project(float4 v)
            {
                float w = 1.0 / (2.6 - v.w);
                return v.xyz * w * 2.2;
            }

            float Tesseract(float3 rd, float3 centre, float t)
            {
                float2x2 rxw = Rot2(t * 0.31);
                float2x2 ryw = Rot2(t * 0.23);
                float2x2 rzw = Rot2(t * 0.17);
                float glow = 0.0;
                [loop] for (int i = 0; i < 16; i++)
                {
                    float4 v = float4((i & 1) ? 1 : -1, (i & 2) ? 1 : -1, (i & 4) ? 1 : -1, (i & 8) ? 1 : -1) * 0.5;
                    v.xw = mul(rxw, v.xw); v.yw = mul(ryw, v.yw); v.zw = mul(rzw, v.zw);
                    float3 a = Project(v) + centre;
                    [unroll] for (int b = 0; b < 4; b++)
                    {
                        int j = i ^ (1 << b);
                        if (j < i) continue;
                        float4 u = float4((j & 1) ? 1 : -1, (j & 2) ? 1 : -1, (j & 4) ? 1 : -1, (j & 8) ? 1 : -1) * 0.5;
                        u.xw = mul(rxw, u.xw); u.yw = mul(ryw, u.yw); u.zw = mul(rzw, u.zw);
                        float3 c = Project(u) + centre;
                        float depth;
                        float d = RaySegment(rd, a, c, depth);
                        glow += exp(-d * 260.0) + exp(-d * 30.0) * 0.08;
                    }
                }
                return glow;
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                // the void stretches: a slow breathing of the field of view
                float stretch = 1.0 + 0.08 * sin(AL_TIME * 0.21) * (0.5 + AL_TRIP);
                float3 rdw = normalize(float3(rd.xy * stretch, rd.z));
                float slowT = AL_TIME * 0.6;
                float3 ro = float3(0.0, 0.0, -slowT * _Drift * 4.0);

                float3 col = _Void.rgb * (0.7 + 0.3 * rdw.y);
                float t = 0.05;
                float glow = 0;
                [loop] for (int s = 0; s < 90; s++)
                {
                    float3 p = ro + rdw * t;
                    float d = Map(p);
                    glow += exp(-max(d, 0.0) * 40.0) * exp(-t * 0.05);
                    if (d < 0.001 * t) break;
                    t += d * 0.9;
                    if (t > 70.0) break;
                }
                col += _Wire.rgb * glow * 0.02;

                // the tesseract, seen double
                float3 centre = float3(0, 0, 4.0);
                float sep = 0.04 + 0.03 * sin(AL_TIME * 0.4) + AL_TRIP * 0.04 + AL_PULSE * 0.08;
                float3 rdL = normalize(rd + float3(sep, 0, 0) * 0.25);
                float3 rdR = normalize(rd - float3(sep, 0, 0) * 0.25);
                float tg1 = Tesseract(rdL, centre, slowT);
                float tg2 = Tesseract(rdR, centre, slowT + 0.15);
                col += _Tesseract.rgb * tg1 * 0.6 + _Tesseract.rgb * float3(1.0, 0.7, 1.3) * tg2 * 0.35;

                // grain of dissociation: faint static and a slow pulse of the void
                col *= 0.85 + 0.15 * sin(AL_TIME * 0.3);
                col += (Hash12(i.positionCS.xy + frac(AL_TIME) * 100.0) - 0.5) * 0.02;
                col += PulseRing(rd, float3(0, 0, 1)) * _Tesseract.rgb * 0.3;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
