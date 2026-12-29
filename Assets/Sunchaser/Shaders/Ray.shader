Shader "Sunchaser/Ray"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "SunchaserCommon.hlsl"

            float4 _Anim;  // x flap phase, y flap amplitude, z dive tuck, w bank
            float4 _Skin;  // x glow, y fade-in 0..1, z hue shift, w elder

            struct A { float3 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float4 col : COLOR; };
            struct V2F { float4 pos : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float4 col : COLOR; };

            V2F vert(A v)
            {
                V2F o;
                float3 p = v.pos;
                float w = v.col.r, sgn = p.x < 0 ? -1.0 : 1.0;
                float ph = _Anim.x;
                float wave = sin(ph - w * 2.3 - v.uv.y * 0.6);
                float bend = pow(abs(w), 1.6);
                float dy = wave * _Anim.y * bend - _Anim.z * bend * 0.10 - _Anim.w * sgn * bend * 0.22 + 0.10 * bend;
                float dydx = sgn * (wave * _Anim.y * 1.6 * pow(abs(w), 0.6) - 2.3 * cos(ph - w * 2.3 - v.uv.y * 0.6) * _Anim.y * bend);
                p.y += dy;
                p.z -= _Anim.z * w * w * 0.62;
                p.x *= 1.0 - _Anim.z * 0.30 * w;
                float t = v.col.g;
                p.x += sin(ph * 0.7 - t * 4.2) * t * 0.22 + _Anim.w * t * t * 0.35;
                p.y += cos(ph * 0.55 - t * 3.0) * t * 0.10;
                float3 n = normalize(v.n + float3(-dydx * v.n.y, 0, 0));
                o.ws = TransformObjectToWorld(p * _Skin.y);
                o.n = TransformObjectToWorldNormal(n);
                o.uv = v.uv; o.col = v.col;
                o.pos = TransformWorldToHClip(o.ws);
                return o;
            }

            half4 frag(V2F i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 V = normalize(_WorldSpaceCameraPos - i.ws);
                float3 N = normalize(i.n);
                if (dot(N, V) < 0) N = -N;
                float3 L = _ScSunDir.xyz;
                float s = i.col.r, chord = i.uv.y;

                float3 back = lerp(float3(0.018, 0.045, 0.085), float3(0.05, 0.13, 0.19), smoothstep(0.1, 0.95, s));
                float mottling = SAMPLE_TEXTURE2D(_ScDetail, sampler_ScDetail, i.uv * float2(0.35, 0.22)).b;
                back *= 0.65 + 0.8 * mottling;
                float day = 1.0 - _ScNight;
                float3 col = back * (ScFill() + _ScSunCol.rgb * smoothstep(-0.1, 0.7, dot(N, L)) * 1.6);

                // Thin wings glow when the sun is behind them.
                float through = pow(saturate(dot(-V, L)), 3.0) * smoothstep(0.12, 0.85, s);
                col += _ScGlow.rgb * through * 0.24 * day;
                float rim = pow(1.0 - saturate(dot(N, V)), 3.0);
                col += lerp(_ScHorizon.rgb, _ScSunCol.rgb, 0.4) * rim * 0.45 * (0.25 + day);

                // Bioluminescent ribs, spine and spots.
                float rib = abs(frac(chord * 3.0 + s * 2.6 - 0.15) - 0.5) * 2.0;
                float fw = fwidth(chord * 3.0 + s * 2.6) * 2.5;
                float lines = smoothstep(0.90 - fw, 0.97, rib) * smoothstep(0.10, 0.22, s) * smoothstep(1.0, 0.7, s);
                float edge = smoothstep(0.07, 0.015, chord) * smoothstep(0.05, 0.3, s) + smoothstep(0.95, 0.99, s) * 0.6;
                float spine = smoothstep(0.022, 0.004, s) * (1.0 - i.col.g);
                float2 sp = float2(s * 9.0, chord * 6.0);
                float spots = smoothstep(0.24, 0.10, length(frac(sp) - 0.5)) * step(0.62, ScHash(floor(sp) + 3.0)) * smoothstep(0.85, 0.4, s);
                float pulse = 0.72 + 0.28 * sin(_Time.y * 2.4 - s * 5.0 + _Anim.x * 0.2);
                float g = saturate(lines * 0.75 + edge + spine * 0.8 + spots * 0.7);
                g = lerp(g, 0.55 + 0.45 * i.col.g, step(0.001, i.col.g) * 0.8);
                g = max(g, i.col.b * 0.45);
                float3 life = _ScLife.rgb;
                life = lerp(life, life.gbr * float3(1.1, 0.8, 1.0), _Skin.z);
                col += life * g * pulse * _Skin.x * 1.5;

                return half4(ScFog(col, i.ws, 0.8), 1);
            }
            ENDHLSL
        }
    }
}
