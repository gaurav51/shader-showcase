// AI realm III: the embedding galaxy, where every word is a star. Meanings gather into clusters:
// seven cluster directions, each a coloured nebula (fbm-shaped glow), with stars whose density and
// colour come from how close they lie to each cluster. Three star shells turn at different speeds
// for parallax. Analogies hang between clusters as parallelograms of arrows (the famous
// a - b + c = d of word vectors: two parallel offsets). A nearest-neighbour search sweeps through:
// a query star sends out a ring, and every star inside it lights up.
Shader "AIAfterlife/Embedding Galaxy"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Spin ("Spin", Float) = 0.02
        _StarDensity ("Star Density", Range(0, 1)) = 0.8
        [HDR] _Query ("Query", Color) = (3.0, 2.6, 1.8, 1)
        [HDR] _Arrow ("Analogy Arrows", Color) = (1.8, 2.2, 3.0, 1)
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
                float _Spin;
                float _StarDensity;
                half4 _Query;
                half4 _Arrow;
            CBUFFER_END

            static const int Clusters = 7;

            float3 ClusterDir(int k)
            {
                float3 v = float3(Hash12(float2(k, 1.3)), Hash12(float2(k, 5.1)), Hash12(float2(k, 9.7))) * 2.0 - 1.0;
                v.z = abs(v.z) * 1.6 + 0.2;          // keep most meaning in front of you
                v.y *= 0.7;
                return normalize(v);
            }

            float3 ClusterColor(int k) { return Spectrum(k / 7.0 + 0.05); }

            // weight of each cluster at a direction; returns total weight and blended colour
            float ClusterField(float3 d, out float3 colour)
            {
                float total = 0;
                colour = 0;
                [unroll] for (int k = 0; k < Clusters; k++)
                {
                    float w = exp(-(1.0 - dot(d, ClusterDir(k))) * 11.0);
                    total += w;
                    colour += ClusterColor(k) * w;
                }
                colour /= max(total, 1e-4);
                return total;
            }

            float SegDist(float3 rd, float3 a, float3 b, out float s)
            {
                float3 ba = b - a, oa = -a;
                float bb = dot(ba, ba), bd = dot(ba, rd), od = dot(oa, rd), ob = dot(oa, ba);
                s = saturate((ob - bd * od) / max(bb - bd * bd, 1e-5));
                float3 pt = a + ba * s;
                return length(cross(rd, pt)) / length(pt);
            }

            float Arrow(float3 rd, float3 a, float3 b)
            {
                float s;
                float d = SegDist(rd, a, b, s);
                float shaft = exp(-d * 380.0);
                // a bright head and light flowing along the shaft
                float headGlow = exp(-length(cross(rd, normalize(b))) * 500.0) * step(0.0, dot(rd, b));
                float flow = 0.5 + 0.5 * sin(s * 30.0 - AL_TIME * 6.0);
                return shaft * (0.5 + 0.5 * flow) + headGlow * 1.5;
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd0 = normalize(i.viewDirWS);
                float3 col = float3(0.004, 0.006, 0.018);

                // ----- nebulae -----
                float3 rd = rd0;
                rd.xz = mul(Rot2(AL_TIME * _Spin), rd.xz);
                float3 neb = 0;
                [unroll] for (int k = 0; k < Clusters; k++)
                {
                    float3 c = ClusterDir(k);
                    float a = 1.0 - dot(rd, c);
                    float shape = Fbm3(rd * 5.0 + k * 3.7 + AL_TIME * 0.01);
                    neb += ClusterColor(k) * exp(-a * 14.0) * (0.25 + shape * 0.6);
                }
                col += neb * 0.45;

                // ----- word stars, three shells -----
                float3 starCol = 0;
                float3 query = ClusterDir(int(Mod1(floor(AL_TIME / 6.0), 7.0)));
                query = normalize(query + float3(sin(AL_TIME * 0.3), cos(AL_TIME * 0.23), 0) * 0.08);
                float searchR = frac(AL_TIME / 6.0) * 0.35;
                [unroll] for (int l = 0; l < 3; l++)
                {
                    float3 d = rd0;
                    d.xz = mul(Rot2(AL_TIME * _Spin * (1.0 + l * 0.6)), d.xz);
                    float scale = 38.0 + l * 30.0;
                    float3 g = d * scale + l * 17.0;
                    float3 cell = floor(g);
                    float h = Hash13(cell);
                    float3 o = float3(Hash13(cell + 1.7), Hash13(cell + 3.1), Hash13(cell + 5.3)) - 0.5;
                    float3 starDir = normalize((cell + 0.5 + o * 0.6) / scale);
                    starDir.xz = mul(Rot2(-AL_TIME * _Spin * l * 0.6), starDir.xz);   // back into the nebula frame
                    float3 cc;
                    float w = ClusterField(starDir, cc);
                    float p = _StarDensity * (0.04 + saturate(w) * 0.9);
                    if (h < p)
                    {
                        float dd = length(frac(g) - 0.5 - o * 0.6);
                        float bright = 0.5 + Hash13(cell + 9.1);
                        float twinkle = 0.75 + 0.25 * sin(AL_TIME * (1.5 + h * 9.0) + h * 50.0);
                        // inside the nearest-neighbour ring: lit up
                        float ang = acos(clamp(dot(starDir, query), -1.0, 1.0));
                        float found = smoothstep(searchR + 0.01, searchR - 0.01, ang) * (1.0 - frac(AL_TIME / 6.0) * 0.5);
                        float3 c = lerp(float3(0.8, 0.85, 1.0), cc * 1.4, saturate(w * 1.5));
                        starCol += c * exp(-dd * dd * (90.0 + l * 60.0)) * bright * twinkle * (1.0 + found * 2.5) * 1.4;
                        starCol += _Query.rgb * exp(-dd * dd * 40.0) * found * 0.15;
                    }
                }
                col += starCol;

                // ----- the query star and its search ring -----
                float qa = acos(clamp(dot(rd, query), -1.0, 1.0));
                col += _Query.rgb * (exp(-qa * 300.0) * 2.0 + exp(-qa * 30.0) * 0.1);
                col += _Query.rgb * exp(-abs(qa - searchR) * 250.0) * 0.5 * (1.0 - frac(AL_TIME / 6.0));

                // ----- analogies: two parallel offsets between two clusters -----
                [unroll] for (int a2 = 0; a2 < 3; a2++)
                {
                    float3 A = ClusterDir(a2 * 2);
                    float3 B = ClusterDir(a2 * 2 + 1);
                    float3 side = normalize(cross(A, float3(0, 1, 0))) * 0.07;
                    float3 offset = B - A;
                    float3 p1 = A + side, p2 = A - side;
                    float3 q1 = p1 + offset, q2 = p2 + offset;
                    float pulse = 0.6 + 0.4 * sin(AL_TIME * 0.8 + a2 * 2.0);
                    float g = Arrow(rd, p1, q1) + Arrow(rd, p2, q2);
                    float s;
                    float side1 = exp(-SegDist(rd, p1, p2, s) * 500.0) * step(0.5, frac(s * 6.0));   // dashed ends
                    float side2 = exp(-SegDist(rd, q1, q2, s) * 500.0) * step(0.5, frac(s * 6.0));
                    col += _Arrow.rgb * (g * 0.5 + (side1 + side2) * 0.35) * pulse;
                }

                col += PulseRing(rd0, float3(0, 0, 1)) * _Query.rgb * 0.4;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
