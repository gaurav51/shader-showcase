// A hypercube turning in four dimensions. Its 16 corners are rotated in 4D planes and projected to
// 3D by dividing by distance along w, so the inner cube turns inside out through the outer one.
// Nothing is marched: the glow of each of the 32 edges comes from the exact closest distance between
// the view ray and a segment, and the 24 faces are ray/quad hits shaded as soap film.
// Two fainter echoes a moment in the past give the edges an after-image.
Shader "VfxShowcase/BeyondTesseract"
{
    Properties
    {
        [HDR] _Near ("Near in 4D", Color) = (0.25, 1.4, 3.0, 1)
        [HDR] _Far ("Far in 4D", Color) = (2.6, 0.30, 1.7, 1)
        _EdgeWidth ("Edge Width", Range(0.001, 0.03)) = 0.0042
        _Film ("Face Film", Range(0, 2)) = 1
        _Speed ("Speed", Float) = 1
        _Intensity ("Intensity", Float) = 1
        _TimeOffset ("Time Offset (s)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off ZTest Always Cull Front

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex OrbVert
            #pragma fragment frag
            #include "BeyondCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Near, _Far;
                float _EdgeWidth, _Film, _Speed, _Intensity, _TimeOffset;
            CBUFFER_END

            // xyz = projected corner, w = its 4D depth remapped to 0..1
            float4 Corner(uint i, float2x2 xw, float2x2 zw, float2x2 yw, float2x2 xz)
            {
                float4 v = float4(i & 1u ? 1 : -1, i & 2u ? 1 : -1, i & 4u ? 1 : -1, i & 8u ? 1 : -1);
                v.xw = mul(xw, v.xw);
                v.zw = mul(zw, v.zw);
                v.yw = mul(yw, v.yw);
                v.xz = mul(xz, v.xz);
                return float4(v.xyz * 0.92 / (3.0 - v.w), v.w * 0.25 + 0.5);
            }

            // x = distance between ray and segment, y = position along the segment, z = ray parameter
            float3 RaySegment(float3 ro, float3 rd, float3 a, float3 b)
            {
                float3 u = b - a, w = a - ro;
                float uu = dot(u, u), ud = dot(u, rd), uw = dot(u, w), dw = dot(rd, w);
                float s = saturate((ud * dw - uw) / max(uu - ud * ud, 1e-5));
                float t = max(dot(a + u * s - ro, rd), 0.0);
                return float3(length(a + u * s - ro - rd * t), s, t);
            }

            half4 frag(OrbVaryings i) : SV_Target
            {
                float3 ro = i.ro, rd = normalize(i.toFrag);
                float t0, t1;
                if (!OrbSpan(ro, rd, i.positionCS, t0, t1)) return 0;
                float time = (_Time.y + _TimeOffset) * _Speed;
                float3 col = 0;
                float4 P[16];

                [loop] for (int e = 2; e >= 0; e--)       // echoes first, so P ends up holding "now"
                {
                    float t = time - e * 0.11;
                    float2x2 xw = Rot2(t * 0.55), zw = Rot2(t * 0.37 + 0.6), yw = Rot2(0.5 * sin(t * 0.23)), xz = Rot2(t * 0.16);
                    [unroll] for (uint n = 0; n < 16; n++) P[n] = Corner(n, xw, zw, yw, xz);
                    float weight = e == 0 ? 1.0 : 0.16 / e;
                    [loop] for (uint a = 0; a < 16; a++)
                    [loop] for (uint axis = 0; axis < 4; axis++)
                    {
                        uint bit = 1u << axis;
                        if (a & bit) continue;
                        float4 A = P[a], B = P[a | bit];
                        float3 h = RaySegment(ro, rd, A.xyz, B.xyz);
                        float depth4 = lerp(A.w, B.w, h.y);
                        float w = _EdgeWidth * lerp(0.6, 1.7, depth4);
                        float core = exp(-h.x * h.x / (w * w));
                        float halo = pow(w * w / (h.x * h.x + w * w * 2.0), 1.35);
                        float x = frac(time * 0.35 + Hash11(a * 4.0 + bit)) * 1.6 - 0.3 - h.y;   // runs off both ends
                        float pulse = exp(-x * x * 220.0);
                        float3 c = lerp(_Far.rgb, _Near.rgb, smoothstep(0.2, 0.8, depth4));
                        col += (c * (core * 0.75 + halo * 0.40) + (c + 1.0) * pulse * (core * 1.5 + halo * 0.8)) * weight * step(h.z, t1);
                    }
                    if (e == 0)
                    {
                        [loop] for (uint n = 0; n < 16; n++)       // hot corners
                        {
                            float3 v = P[n].xyz - ro;
                            float s = dot(v, rd);
                            float d2 = dot(v, v) - s * s;
                            col += lerp(_Far.rgb, _Near.rgb, P[n].w) * 0.00007 / (d2 + 0.00012) * step(s, t1);
                        }
                    }
                }

                // faces: pick the two axes a face spans; the other two bits choose which of its four copies
                [loop] for (uint u = 0; u < 3; u++)
                [loop] for (uint w = u + 1; w < 4; w++)
                [loop] for (uint base = 0; base < 16; base++)
                {
                    uint ax = 1u << u, ay = 1u << w;
                    if (base & (ax | ay)) continue;
                    float3 a = P[base].xyz, b = P[base | ax].xyz, c = P[base | ax | ay].xyz, d = P[base | ay].xyz;
                    float3 n = cross(c - a, d - b);
                    float len = length(n);
                    if (len < 1e-4) continue;
                    n /= len;
                    float t = dot(a - ro, n) / dot(rd, n);
                    if (t < 0.0 || t > t1) continue;
                    float3 p = ro + rd * t;
                    float4 s = float4(dot(cross(b - a, p - a), n), dot(cross(c - b, p - b), n), dot(cross(d - c, p - c), n), dot(cross(a - d, p - d), n));
                    if (any(s < 0.0)) continue;
                    s /= float4(length(b - a), length(c - b), length(d - c), length(a - d)) + 1e-4;
                    float rim = exp(-min(min(s.x, s.y), min(s.z, s.w)) * 16.0);
                    float fres = 1.0 - abs(dot(n, rd));
                    float film = fres * 1.6 + 0.5 * ValueNoise3D(p * 5.0 + time * 0.3) + P[base].w;
                    col += Spectrum(film) * (0.012 + 0.16 * pow(fres, 3.0) + 0.12 * rim) * _Film;
                }

                // a small knot of light at the centre
                float3 near = ro - rd * dot(ro, rd);
                float d = length(near);
                float wisps = Ridged3D(near * 9.0 + time * 0.8, 3.0);
                col += lerp(_Near.rgb, 1.5, 0.3) * (0.0016 / (d * d + 0.003) * (0.2 + wisps)) * smoothstep(0.9, 0.2, d) * step(-dot(ro, rd), t1);
                return half4(col * _Intensity * smoothstep(1.0, 0.8, d), 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
