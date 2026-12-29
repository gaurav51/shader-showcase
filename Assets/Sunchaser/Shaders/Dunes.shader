Shader "Sunchaser/Dunes"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+10" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "SunchaserCommon.hlsl"

            float4 _Level; // x cell size, yz ring centre, w 1 when a finer ring sits inside
            float4 _Inner; // xy centre of the finer ring

            struct V2F { float4 pos : SV_POSITION; float3 ws : TEXCOORD0; float2 local : TEXCOORD1; };

            V2F vert(float3 v : POSITION)
            {
                V2F o;
                float cell = _Level.x;
                float2 g = v.xz;
                // Geomorph: odd vertices slide onto the coarser ring's grid near the outer edge, so rings never crack.
                float m = saturate((max(abs(g.x), abs(g.y)) - 104.0) / 20.0);
                g -= frac(g * 0.5) * 2.0 * m;
                float2 p = _Level.yz + g * cell;
                float h = ScHeight(p);
                float2 inner = abs(p - _Inner.xy);
                if (_Level.w > 0.5 && max(inner.x, inner.y) < 62.0 * cell) h -= 0.35 * cell;
                o.ws = float3(p.x, h, p.y);
                o.local = (_Level.yz - _ScOrigin.xz) + g * cell;
                o.pos = TransformWorldToHClip(o.ws);
                return o;
            }

            float Glitter(float2 q, float3 v, float dist)
            {
                float lod = max(0.0, log2(dist / 7.0));
                float acc = 0.0;
                [unroll] for (int k = 0; k < 2; k++)
                {
                    float l = floor(lod) + k;
                    float2 c = q * 34.0 * exp2(-l);
                    float2 id = floor(c);
                    float2 f = frac(c) - 0.5;
                    float a = ScHash(id), b = ScHash(id + 71.3);
                    // Each grain has its own facet; it flashes as the view sweeps past it.
                    float3 facet = normalize(float3(a - 0.5, 0.55, b - 0.5));
                    float hit = pow(saturate(dot(facet, normalize(v + _ScSunDir.xyz))), 90.0);
                    float w = k == 0 ? 1.0 - frac(lod) : frac(lod);
                    acc += hit * smoothstep(0.34, 0.05, length(f)) * w;
                }
                return acc * exp(-dist * 0.012);
            }

            half4 frag(V2F i) : SV_Target
            {
                float3 toCam = _WorldSpaceCameraPos - i.ws;
                float dist = length(toCam);
                float3 V = toCam / dist;
                float3 L = _ScSunDir.xyz;

                float crest, e = max(0.2, dist * 0.0025);
                float h0 = ScHeightCrest(i.ws.xz, crest);
                float2 grad = float2(ScHeight(i.ws.xz + float2(e, 0)) - ScHeight(i.ws.xz - float2(e, 0)),
                                     ScHeight(i.ws.xz + float2(0, e)) - ScHeight(i.ws.xz - float2(0, e))) / (2.0 * e);
                float3 Nbig = normalize(float3(-grad.x, 1, -grad.y));

                // Wind ripples, two octaves.
                float4 d1 = SAMPLE_TEXTURE2D(_ScDetail, sampler_ScDetail, i.local / 8.0);
                float4 d2 = SAMPLE_TEXTURE2D(_ScDetail, sampler_ScDetail, i.local / 32.0);
                float4 d3 = SAMPLE_TEXTURE2D(_ScDetail, sampler_ScDetail, i.local / 128.0);
                float patchy = smoothstep(0.3, 0.65, d3.b);
                float2 slope = (d1.rg * 2.0 - 1.0) * 0.34 * lerp(0.35, 1.0, patchy) + (d2.rg * 2.0 - 1.0) * 0.16;

                // Grooves carved by the rays.
                float2 tuv = i.local / SC_TRAIL_SIZE;
                float2 away = abs(i.local - _ScTrailCenter.xz);
                float tmask = 1.0 - smoothstep(50.0, 61.0, max(away.x, away.y));
                float wake = 0.0;
                if (tmask > 0.0)
                {
                    float px = 1.0 / 1024.0;
                    float2 t0 = SAMPLE_TEXTURE2D_LOD(_ScTrailTex, sampler_ScTrailTex, tuv, 0).rg;
                    float tx = SAMPLE_TEXTURE2D_LOD(_ScTrailTex, sampler_ScTrailTex, tuv + float2(px, 0), 0).r;
                    float ty = SAMPLE_TEXTURE2D_LOD(_ScTrailTex, sampler_ScTrailTex, tuv + float2(0, px), 0).r;
                    slope = slope * (1.0 - saturate(abs(t0.r)) * tmask * 0.8) + float2(tx - t0.r, ty - t0.r) * 2.6 * tmask;
                    wake = t0.g * tmask;
                }
                float3 N = normalize(float3(-grad.x - slope.x, 1, -grad.y - slope.y));

                float shadow = 0.0;
                if (_ScNight < 0.98) shadow = ScDuneShadow(i.ws, dist * 0.01) * ScPillarShadow(i.ws);

                float ndl = dot(N, L);
                float lit = smoothstep(-0.12, 0.42, ndl) * shadow;
                float fill = 0.62 + 0.62 * dot(N, normalize(float3(-0.75, 0.40, -0.35))) + 0.18 * (d2.b - 0.5);
                float3 col = _ScShade.rgb * fill * lerp(0.82, 1.06, smoothstep(0.05, 0.75, crest));
                col = lerp(col, _ScLit.rgb * (0.86 + 0.3 * d2.b), lit);

                // Low sun skipping off the sand like water, broken up by the ripples.
                float3 H = normalize(V + L);
                float fres = pow(1.0 - saturate(dot(Nbig, V)), 4.0);
                float3 Ns = normalize(float3(N.x * 0.75, N.y, N.z * 0.75));
                float spec = pow(saturate(dot(Ns, H)), 46.0) * (0.35 + 1.6 * fres);
                col += _ScSunCol.rgb * spec * shadow * 0.9;
                col += _ScSunCol.rgb * Glitter(i.local, V, dist) * (0.25 + shadow) * 2.6 * (1.0 - _ScNight * 0.7);

                // Light bleeding through thin crests, and sheets of sand streaming off them.
                float back = pow(saturate(dot(-V, L)), 5.0);
                col += _ScGlow.rgb * smoothstep(0.72, 0.9, crest) * back * 0.5;
                float stream = SAMPLE_TEXTURE2D(_ScDetail, sampler_ScDetail, i.local * float2(0.011, 0.055) + float2(-_Time.y * 0.13, _Time.y * 0.05)).b;
                stream = smoothstep(0.52, 0.8, stream) * smoothstep(0.35, 0.85, crest) * exp(-dist * 0.004);
                col = lerp(col, lerp(_ScShade.rgb * 1.25, _ScLit.rgb * 1.15, 0.35 + 0.65 * shadow), stream * 0.6);

                float contact;
                float3 raylight = ScRayLight(i.ws, N, contact);
                col *= contact * ScElderShade(i.ws);
                col += raylight * (0.25 + _ScShade.rgb * 2.0);
                col += _ScLife.rgb * wake * wake * (0.35 + 1.3 * _ScNight);

                return half4(ScFog(col, i.ws, 1.0), 1);
            }
            ENDHLSL
        }
    }
}
