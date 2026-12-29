Shader "Sunchaser/Sky"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "SunchaserCommon.hlsl"

            struct V2F { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            V2F vert(float3 v : POSITION) { V2F o; o.pos = TransformObjectToHClip(v); o.dir = v; return o; }

            float N(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_ScDetail, sampler_ScDetail, uv, 0).b; }

            float Cloud(float2 p, float t)
            {
                p += (N(p * 0.09) - 0.5) * 0.9;
                return N(p * float2(0.035, 0.12) + t * 0.0016) * 0.62 + N(p * float2(0.11, 0.31) - t * 0.002) * 0.26 + N(p * float2(0.4, 0.8)) * 0.12;
            }

            float Stars(float3 d, float scale, float density)
            {
                float3 a = abs(d);
                float2 uv = a.y > max(a.x, a.z) ? d.xz / a.y : (a.x > a.z ? d.zy / a.x + 3.0 : d.xy / a.z + 7.0);
                uv *= scale;
                float2 id = floor(uv);
                float h = ScHash(id);
                float2 c = float2(ScHash(id + 17.7), ScHash(id + 5.1)) * 0.7 + 0.15;
                float s = smoothstep(0.075, 0.0, length(frac(uv) - c));
                return s * step(1.0 - density, h) * (0.5 + 0.5 * sin(_Time.y * (1.0 + 3.0 * h) + h * 90.0)) * (0.35 + 2.2 * frac(h * 57.0));
            }

            half4 frag(V2F i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 col = ScSkyBase(float3(d.x, max(d.y, 0.0), d.z));
                float up = saturate(d.y);
                float mu = dot(d, _ScSunDir.xyz);

                // Oversized sun with heat-haze bands near its foot.
                float day = 1.0 - _ScNight;
                float ang = acos(clamp(mu, -1.0, 1.0));
                float wob = (N(float2(d.y * 9.0, _Time.y * 0.03)) - 0.5) * 0.008 * saturate(1.0 - up * 5.0);
                float disc = smoothstep(0.0905, 0.0865, ang + wob);
                float rel = (d.y - _ScSunDir.y) / 0.09;
                float3 sun = lerp(_ScGlow.rgb * 1.7, _ScSunCol.rgb * 2.6, smoothstep(-1.0, 0.7, rel));
                col = lerp(col, sun, disc * day);
                col += _ScGlow.rgb * exp(-max(ang - 0.088, 0.0) * 21.0) * 0.55 * day * (1.0 - disc);

                if (d.y > 0.0)
                {
                    float2 p = d.xz / (d.y + 0.11);
                    float c = Cloud(p, _Time.y);
                    float cover = smoothstep(0.5, 0.72, c) * smoothstep(0.0, 0.10, d.y);
                    float edge = smoothstep(0.5, 0.58, c) - smoothstep(0.58, 0.74, c);
                    float near = pow(saturate(mu), 5.0);
                    float3 body = lerp(ScSkyBase(d) * 0.86 + _ScShade.rgb * 0.10, _ScGlow.rgb * 0.95, near * 0.55);
                    col = lerp(col, body, cover * 0.62 * (1.0 - disc * 0.45));
                    col += _ScSunCol.rgb * edge * (0.10 + 0.75 * near) * day * (1.0 - disc) * smoothstep(0.0, 0.1, d.y) * 0.6;

                    float n = _ScNight * smoothstep(0.02, 0.3, d.y) * (1.0 - cover * 0.8);
                    float band = exp(-pow(dot(d, normalize(float3(0.65, 0.55, -0.3))) * 3.0, 2.0));
                    float milky = band * smoothstep(0.35, 0.8, N(d.xz * 0.6 + d.y * 0.3)) ;
                    col += n * (Stars(d, 46.0, 0.16) + Stars(d, 105.0, 0.10 + 0.25 * band) * 0.8) * float3(0.85, 0.93, 1.1) * 1.6;
                    col += n * milky * float3(0.10, 0.13, 0.26);

                    // Aurora: vertical curtains hanging off a drifting line, woken by the flock.
                    float a = _ScAurora * _ScNight;
                    if (a > 0.01)
                    {
                        float3 au = 0;
                        [loop] for (int k = 0; k < 18; k++)
                        {
                            float hgt = 0.8 + k * 0.085;
                            float2 q = d.xz / (d.y + 0.08) * hgt;
                            float w = q.y - 1.9 + 0.75 * sin(q.x * 0.7 + _Time.y * 0.10) + 0.35 * sin(q.x * 1.9 - _Time.y * 0.17);
                            float ray = 0.45 + 0.8 * N(float2(q.x * 0.21 + _Time.y * 0.006, 0.3));
                            float f = k / 17.0;
                            au += exp(-w * w * 26.0) * ray * lerp(float3(0.10, 1.0, 0.62), float3(0.62, 0.22, 1.0), f) * exp(-f * 2.1);
                        }
                        col += au * a * 0.34 * smoothstep(0.02, 0.2, d.y);
                    }
                }
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
