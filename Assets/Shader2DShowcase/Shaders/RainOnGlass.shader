// Rain on a window. Each grid cell may hold a drop: a spherical lens with a tapering trail,
// and the lens normal refracts the picture behind the glass. Dry glass is a cheap multi-tap
// blur; wet pixels see a sharp image. The pointer wipes a clear patch and a click throws a
// ripple across the pane.
Shader "Shader2D/Rain on Glass"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        _MainTex ("Behind the Glass", 2D) = "white" {}
        _Strength ("Refraction", Range(0, 0.15)) = 0.055
        _Blur ("Dry Blur", Range(0, 0.04)) = 0.012
        _Speed ("Rain Speed", Float) = 0.45
        [HDR] _RimColor ("Ripple", Color) = (0.7, 0.85, 1.2, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert2D
            #pragma fragment frag
            #include "Shader2DCommon.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                SHADER2D_POINTER_PROPS
                float4 _MainTex_ST;
                float _Strength;
                float _Blur;
                float _Speed;
                half4 _RimColor;
            CBUFFER_END

            float3 SampleBg(float2 uv)
            {
                uv = clamp(uv, 0.002, 0.998);
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
            }

            // One drop layer. scale.y > scale.x so trails have room. Returns refraction xy and wetness.
            float3 DropLayer(float2 uv, float time, float2 scale, float speed, float seed, float coverage)
            {
                float2 gv = uv * scale;
                gv.y += time * speed;
                float2 id0 = floor(gv);
                float2 f0 = frac(gv);
                float2 off = 0;
                float wet = 0;
                [unroll] for (int j = -1; j <= 1; j++)
                [unroll] for (int i = -1; i <= 1; i++)
                {
                    float2 id = id0 + float2(i, j);
                    float present = step(coverage, Hash21(id + seed));
                    float2 h = Hash22(id + seed + 4.2);
                    float2 centre = float2(0.5, 0.7) + (h - 0.5) * float2(0.55, 0.18);
                    float2 d = f0 - float2(i, j) - centre;
                    float rad = lerp(0.055, 0.15, Hash21(id + seed + 8.0));
                    float r2 = dot(d, d) / (rad * rad);
                    float blob = saturate(1.0 - r2) * present;
                    blob *= blob;
                    // Sphere normal: zero at the rim and the centre, strongest on the shoulder.
                    float z = sqrt(saturate(1.0 - saturate(r2)));
                    float2 normal = (d / rad) * z;
                    // Trail above the drop (negative y in cell space, since rain scrolls +y).
                    float trail = smoothstep(rad * 0.4, rad * 0.05, abs(d.x));
                    trail *= smoothstep(0.02, -0.06, d.y) * smoothstep(-0.32, -0.08, d.y) * present;
                    float2 trailN = float2(d.x / max(rad, 1e-3), 0.12);
                    off += normal * blob * 1.6 + trailN * trail * 0.45;
                    wet = max(wet, max(blob, trail * 0.65));
                }
                return float3(off, wet);
            }

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _Time.y * _Speed;

                float3 a = DropLayer(uv, t, float2(5.5, 9.0), 0.4, 1.3, 0.42);
                float3 b = DropLayer(uv, t, float2(10.0, 16.0), 0.75, 9.7, 0.58);
                float3 c = DropLayer(uv, t * 0.15, float2(18.0, 18.0), 0.04, 21.0, 0.7); // beads of mist

                float2 off = (a.xy + b.xy * 0.65 + c.xy * 0.35) * _Strength;
                float wet = saturate(max(a.z, max(b.z, c.z * 0.8)));

                // Palm on the glass: clear a soft disc, stronger while hovering.
                float wipe = exp(-pow(length(uv - _Pointer.xy) * lerp(3.5, 16.0, _Pointer.z), 2.0)) * _Pointer.z;
                off *= 1.0 - wipe;
                wet *= 1.0 - wipe;

                // Click ripple: a gaussian-derivative ring shoves pixels out and back.
                float ct = _Click.z;
                float2 cd = uv - _Click.xy;
                float cdLen = length(cd);
                float2 radial = cdLen > 1e-4 ? cd / cdLen : float2(0, 1);
                float ringD = cdLen - ct * 0.55;
                float ripple = exp(-pow(ringD / 0.028, 2.0)) * saturate(1.0 - ct / 1.15) * step(0.5, _Click.w);
                off += radial * ringD * ripple * 0.9;

                float3 sharp = SampleBg(uv + off);
                float2 bxy = _Blur;
                float3 blur = SampleBg(uv) * 0.4;
                blur += SampleBg(uv + float2(bxy.x, 0)) * 0.15;
                blur += SampleBg(uv - float2(bxy.x, 0)) * 0.15;
                blur += SampleBg(uv + float2(0, bxy.y)) * 0.15;
                blur += SampleBg(uv - float2(0, bxy.y)) * 0.15;

                float clear = saturate(wet * 1.8 + wipe);
                float3 col = lerp(blur, sharp, clear);
                // Cool, slightly dim dry glass; drops catch a little light.
                col = lerp(col * float3(0.72, 0.78, 0.88), col, clear);
                col += float3(0.55, 0.65, 0.75) * wet * 0.12;
                col += _RimColor.rgb * ripple * 0.65;

                // Thin fast streaks, just enough to read as weather.
                float2 sg = float2(uv.x * 70.0, frac(uv.y * 0.5 - _Time.y * 0.35));
                float streak = step(0.92, Hash21(floor(float2(uv.x * 70.0, 0)))) * smoothstep(0.08, 0.0, abs(frac(sg.x) - 0.5));
                streak *= smoothstep(0.15, 0.0, Hash11(floor(_Time.y * 8.0) + floor(uv.x * 70.0)));
                col += float3(0.6, 0.7, 0.8) * streak * 0.03 * (1.0 - wipe);

                float frame = StrokeAA(SdRoundBox(uv - 0.5, float2(0.47, 0.47), 0.03), 0.006);
                col = lerp(col, float3(0.015, 0.02, 0.03), frame);
                float vign = smoothstep(0.72, 0.25, length((uv - 0.5) * float2(1.05, 1.15)));
                col *= lerp(0.72, 1.0, vign);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
