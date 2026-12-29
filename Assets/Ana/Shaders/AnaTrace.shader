Shader "Hidden/Ana/Trace"
{
    Properties { _MainTex ("", 2D) = "black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass // 0: the world
        {
            Name "World"
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 4.5
            #include "AnaWorld.hlsl"
            float4 frag(v2f_img i) : SV_Target
            {
                float2 s = i.uv * 2.0 - 1.0 + _Lens.zw;
                float4 rd = normalize(_Fwd + _Right * (s.x * _Lens.x) + _Up * (s.y * _Lens.y));
                float t; float3 c = World(_Eye, rd, t);
                return float4(clamp(c, 0.0, 40.0), t);
            }
            ENDHLSL
        }

        Pass // 1: beyond. The Hopf fibration: every point of a sphere becomes a circle, and no two circles ever meet.
        {
            Name "Beyond"
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 4.5
            #include "UnityCG.cginc"
            float4 _Lens; float4x4 _Turn4; float4x4 _Cam; float _T, _Open;
            static const float TAU = 6.28318;

            float Fibres(float3 p, out float3 id, out float flow)
            {
                float k = 1.0 + dot(p, p);
                float4 s = mul(_Turn4, float4(2.0 * p, k - 2.0) / k);
                float3 h = float3(2.0 * (s.x * s.z + s.y * s.w), 2.0 * (s.y * s.z - s.x * s.w), dot(s.xy, s.xy) - dot(s.zw, s.zw));
                float th = acos(clamp(h.z, -0.9999, 0.9999)), ph = atan2(h.y, h.x);
                float best = 1e5; id = 0; flow = 0;
                int near = (int)round(th / 3.14159 * 6.0 - 0.5);
                for (int i = max(near - 1, 0); i <= min(near + 1, 5); i++)
                {
                    float lat = (i + 0.5) / 6.0 * 3.14159 + 0.10 * sin(_T * 0.31 + i * 1.7), n = max(3.0, floor(15.0 * sin(lat)));
                    float a = ph + _T * 0.07 * ((i & 1) ? 1.0 : -1.0), c = round(a / TAU * n);
                    float da = a - c * TAU / n;
                    float d = length(float2(th - lat, 2.0 * asin(clamp(sin(da * 0.5) * sqrt(max(sin(th) * sin(lat), 0.0)), -1.0, 1.0))));
                    if (d < best) { best = d; id = float3(lat, c / n, i); }
                }
                flow = atan2(s.y, s.x) + atan2(s.w, s.z);
                return (best * 0.5 - 0.0135 * _Open) * k * 0.5;
            }

            float3 Tint(float3 id) { float k = id.x / 3.14159 + 0.10 * sin(TAU * id.y); return lerp(lerp(float3(1.0, 0.50, 0.16), float3(0.95, 0.20, 0.55), saturate(k * 2.0)), float3(0.16, 0.62, 1.0), saturate(k * 2.0 - 0.9)); }

            float4 frag(v2f_img i) : SV_Target
            {
                float2 u = i.uv * 2.0 - 1.0 + _Lens.zw;
                float3 rd = normalize(mul((float3x3)_Cam, float3(u.x * _Lens.x, u.y * _Lens.y, 1.0)));
                float3 ro = _Cam._m03_m13_m23;
                float3 col = float3(0.010, 0.006, 0.026) + 0.03 * float3(0.3, 0.1, 0.5) * pow(1.0 - abs(rd.y), 3.0), glow = 0, id, best = 0; float t = 0.02, flow, end = 60.0;
                for (int k = 0; k < 130 && t < end; k++)
                {
                    float d = Fibres(ro + rd * t, id, flow);
                    float pulse = pow(0.5 + 0.5 * sin(flow * 1.0 + id.y * 40.0 - _T * 1.6), 14.0);
                    glow += Tint(id) * (0.006 + 0.05 * pulse) * min(d, 0.5) / (0.0006 + d * d * 9.0) * 0.045 * exp(-t * 0.10);
                    if (d < 0.0009 * t + 0.0004)
                    {
                        float3 p = ro + rd * t, i2; float f2, e = 0.0015 * (1.0 + t);
                        float3 n = normalize(float3(Fibres(p + float3(e, 0, 0), i2, f2), Fibres(p + float3(0, e, 0), i2, f2), Fibres(p + float3(0, 0, e), i2, f2)) - d + 1e-6);
                        float rim = pow(1.0 - saturate(-dot(n, rd)), 3.0);
                        float3 c = Tint(id);
                        float lit = 0.5 + 0.5 * dot(n, normalize(float3(0.4, 0.8, -0.3)));
                        best = c * (0.05 + 0.40 * lit * lit) + rim * (0.35 + 0.65 * c) * 0.7 + c * pulse * 4.0 + pow(saturate(dot(reflect(rd, n), normalize(float3(0.4, 0.8, -0.3)))), 40.0);
                        col = lerp(col, best, exp(-t * 0.16)); break;
                    }
                    t += d * 0.62;
                }
                return float4(min(col + glow, 40.0), 900.0);
            }
            ENDHLSL
        }

        Pass // 2: temporal upscaling. Each frame traces different points; history gathers them into a larger, sharper picture
        {
            Name "Resolve"
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 4.5
            #include "UnityCG.cginc"
            sampler2D _MainTex, _History; float4 _MainTex_TexelSize;
            float4 _Eye, _Right, _Up, _Fwd, _Lens, _Eye0, _Right0, _Up0, _Fwd0, _Size; float _Keep;
            float3 Squash(float3 c) { return c / (1.0 + max(c.r, max(c.g, c.b))); }
            float3 Expand(float3 c) { return c / max(1.0 - max(c.r, max(c.g, c.b)), 0.02); }
            float4 frag(v2f_img i) : SV_Target
            {
                // the traced point nearest to this pixel, and how far away it really was once jitter is counted
                float2 cell = (floor((i.uv - _Lens.zw * 0.5) * _MainTex_TexelSize.zw) + 0.5) * _MainTex_TexelSize.xy, miss = (i.uv - cell - _Lens.zw * 0.5) * _Size.xy;
                float trust = exp(-0.9 * dot(miss, miss));
                float4 c0 = tex2D(_MainTex, cell); float3 c = Squash(c0.rgb), lo = c, hi = c, m = 0, v = 0; float tz = c0.a;
                for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++)
                {
                    float4 s = tex2D(_MainTex, cell + float2(x, y) * _MainTex_TexelSize.xy); float3 q = Squash(s.rgb);
                    m += q; v += q * q; tz = min(tz, s.a);
                }
                m /= 9.0; v = sqrt(max(v / 9.0 - m * m, 0.0)); lo = m - v * 1.25; hi = m + v * 1.25;
                float2 s = i.uv * 2.0 - 1.0;
                float4 P = _Eye + normalize(_Fwd + _Right * (s.x * _Lens.x) + _Up * (s.y * _Lens.y)) * tz - _Eye0;
                float z = dot(P, _Fwd0); float2 uv = float2(dot(P, _Right0) / _Lens.x, dot(P, _Up0) / _Lens.y) / max(z, 0.01) * 0.5 + 0.5;
                bool seen = z > 0.01 && all(uv > 0.0) && all(uv < 1.0) && _Keep > 0.0;
                float keep = 1.0 - (1.0 - _Keep) * lerp(0.12, 1.6, trust);
                if (!seen) { keep = 0.0; c = Squash(tex2D(_MainTex, i.uv).rgb); }
                float3 h = clamp(Squash(tex2Dlod(_History, float4(uv, 0, 0)).rgb), lo, hi);
                return float4(Expand(lerp(c, h, keep)), c0.a);
            }
            ENDHLSL
        }
    }
}
