Shader "Sunchaser/Stone"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "SunchaserCommon.hlsl"

            float4 _Stone; // x glyph glow, y 1 = bone, z seed

            struct A { float3 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V2F { float4 pos : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float3 os : TEXCOORD3; };

            V2F vert(A v)
            {
                V2F o;
                o.ws = TransformObjectToWorld(v.pos);
                o.n = TransformObjectToWorldNormal(v.n);
                o.uv = v.uv;
                o.os = v.pos * length(TransformObjectToWorldDir(float3(0, 1, 0), false));
                o.pos = TransformWorldToHClip(o.ws);
                return o;
            }

            half4 frag(V2F i) : SV_Target
            {
                float3 N = normalize(i.n), V = normalize(_WorldSpaceCameraPos - i.ws), L = _ScSunDir.xyz;
                float2 q = abs(N.y) > 0.7 ? i.os.xz : (abs(N.x) > abs(N.z) ? i.os.zy : i.os.xy);
                float n1 = SAMPLE_TEXTURE2D(_ScDetail, sampler_ScDetail, q / 23.0 + _Stone.z).b;
                float n2 = SAMPLE_TEXTURE2D(_ScDetail, sampler_ScDetail, q / float2(31.0, 4.0) + _Stone.z).b; // strata
                float3 stone = lerp(float3(0.10, 0.075, 0.085), float3(0.24, 0.18, 0.17), n1 * 0.6 + n2 * 0.6);
                stone = lerp(stone, float3(0.62, 0.55, 0.48) * (0.6 + 0.5 * n1), _Stone.y);
                N = normalize(N + (n1 - 0.5) * 0.5 * float3(1, 0.4, 1));

                float sh = _ScNight < 0.98 ? ScDuneShadow(i.ws, 1.0) : 0.0;
                float above = i.ws.y - ScHeight(i.ws.xz);
                float3 col = stone * ScFill() * (0.65 + 0.35 * N.y) * lerp(0.45, 1.0, saturate(above * 0.25));
                col += stone * _ScSunCol.rgb * saturate(dot(N, L)) * sh * 2.4;
                col += lerp(_ScGlow.rgb, _ScSunCol.rgb, 0.4) * pow(1.0 - saturate(dot(N, V)), 4.0) * (0.12 + 0.5 * saturate(dot(-V, L))) * sh;
                float c; col += ScRayLight(i.ws, N, c) * stone * 5.0;

                // Sand banked against the foot.
                float drift = smoothstep(1.6 + 2.5 * n1, 0.0, above) * saturate(N.y + 0.75);
                col = lerp(col, lerp(_ScShade.rgb, _ScLit.rgb, sh * saturate(dot(N, L) + 0.2)), drift * 0.85);

                // Carved glyph band.
                float2 g = i.uv * float2(1.0, 7.0);
                float2 id = floor(g), f = frac(g) - 0.5;
                float h = ScHash(id + 11.0);
                float mark = h < 0.35 ? abs(length(f) - 0.27) : (h < 0.7 ? min(abs(f.x), abs(abs(f.y) - 0.2)) + step(0.36, max(abs(f.x), abs(f.y))) : abs(abs(f.x) + abs(f.y) - 0.3));
                float band = step(2.0, id.y) * step(id.y, 4.0);
                float glyph = smoothstep(0.055, 0.025, mark) * band * (1.0 - _Stone.y);
                col *= 1.0 - glyph * 0.5;
                col += _ScLife.rgb * glyph * _Stone.x * (0.7 + 0.3 * sin(_Time.y * 2.0 + id.x));

                return half4(ScFog(col, i.ws, 1.0), 1);
            }
            ENDHLSL
        }
    }
}
