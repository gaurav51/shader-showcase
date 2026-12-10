// Realm X: the ophanim. An angel the old way: a vast eye at the centre of interlocking wheels
// covered in eyes. The iris is radial fibres plus a folded "kali" fractal, the pupil is a portal
// onto stars and it dilates with every pulse. Each wheel is a ring squashed by its own changing
// tilt so the set reads like a turning gyroscope, studded with small eyes that all follow the
// gaze. Feathered light rays fill the space behind. Everything is 2D on a projected plane.
Shader "Afterlife/Ophanim"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Scale ("Size", Float) = 1.0
        [HDR] _Gold ("Gold", Color) = (2.6, 1.8, 0.7, 1)
        [HDR] _Iris ("Iris", Color) = (0.5, 1.6, 2.4, 1)
        _Sky ("Sky", Color) = (0.06, 0.03, 0.12, 1)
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
                float _Scale;
                half4 _Gold;
                half4 _Iris;
                half4 _Sky;
            CBUFFER_END

            // An eye in local coords (almond half-width w, half-height h); returns colour, alpha in .a.
            float4 Eye(float2 p, float w, float h, float2 gaze, float open, float detail, float seed)
            {
                float hh = h * open;
                float almond = abs(p.y) - hh * (1.0 - pow(saturate(abs(p.x) / w), 2.0));
                float inside = smoothstep(0.004 * w / 0.1, -0.004 * w / 0.1, almond) * step(abs(p.x), w);
                float lid = exp(-abs(almond) / (0.03 * w)) * step(abs(p.x), w * 1.02);
                float2 ip = p - gaze * w * 0.35;
                float r = length(ip) / (h * 0.95);
                float a = atan2(ip.y, ip.x);
                float3 col = float3(0.95, 0.92, 0.98) * (1.0 - 0.4 * pow(saturate(abs(p.x) / w), 2.0)); // sclera
                float iris = smoothstep(1.0, 0.96, r);
                float fibres = 0.55 + 0.45 * Noise3(float3(a * 9.0, r * 4.0 * detail, seed));
                // folded kali pattern for the iris
                float2 k = float2(r * cos(a * 6.0), r * sin(a * 6.0)) * 1.3;
                float acc = 0.0;
                [unroll] for (int n = 0; n < 6; n++)
                {
                    k = abs(k) / dot(k, k) - float2(0.8, 0.55 + 0.05 * sin(AL_TIME * 0.2 + seed));
                    acc += exp(-length(k) * 2.0);
                }
                float3 irisCol = lerp(_Iris.rgb, Spectrum(acc * 0.25 + AL_TIME * 0.04 + seed * 0.1), 0.55) * fibres;
                irisCol *= 0.5 + acc * 0.35;
                irisCol += _Gold.rgb * smoothstep(0.45, 0.3, r) * 0.6;   // golden collarette
                irisCol *= smoothstep(1.0, 0.8, r) * 0.6 + 0.4;            // dark limbal ring
                col = lerp(col, irisCol, iris);
                float pupilR = 0.32 + 0.1 * AL_PULSE + 0.04 * sin(AL_TIME * 0.5 + seed);
                float pupil = smoothstep(pupilR, pupilR - 0.04, r);
                float3 portal = Stars(normalize(float3(ip * 8.0, 1.0)), 40.0) * 2.0 + float3(0.02, 0.0, 0.05);
                col = lerp(col, portal, pupil);
                col += 1.6 * exp(-length(ip - float2(-0.3, 0.35) * h) / (0.06 * h)); // catch light
                return float4(col * inside + _Gold.rgb * lid * 0.8, saturate(inside + lid));
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float3 col = _Sky.rgb;
                // feathered rays behind everything
                float ang = atan2(rd.y, rd.x);
                float feather = pow(saturate(0.5 + 0.5 * sin(ang * 18.0 + sin(ang * 5.0 + AL_TIME * 0.2) * 2.0)), 3.0);
                col += _Gold.rgb * feather * 0.18 * saturate(rd.z);
                col += Stars(rd, 80.0) * 0.6;
                if (rd.z <= 0.05) return RealmOut(col, _Fade, i.positionCS.xy);

                float2 q = rd.xy / rd.z / _Scale;
                float2 gaze = float2(sin(AL_TIME * 0.31), sin(AL_TIME * 0.23) * 0.6) * 0.7;
                float blinkPh = frac(AL_TIME / 7.0);
                float open = 1.0 - exp(-pow((blinkPh - 0.5) * 30.0, 2.0)) * 0.95;
                col += _Gold.rgb * exp(-length(q) * 1.6) * 0.35;

                // Wheels of eyes.
                [unroll] for (int w = 0; w < 3; w++)
                {
                    float R = 0.62 + w * 0.32;
                    float tilt = sin(AL_TIME * (0.11 + w * 0.05) + w * 1.7) * 0.75;
                    float2 wq = mul(Rot2(w * 1.05 + AL_TIME * 0.03), q);
                    wq.y /= max(abs(cos(tilt)), 0.25);
                    float rr = length(wq);
                    float band = abs(rr - R);
                    float ring = smoothstep(0.035, 0.02, band) * (0.5 + 0.5 * smoothstep(0.02, 0.0, abs(band - 0.028)));
                    col = lerp(col, _Gold.rgb * (0.6 + 0.4 * sin(atan2(wq.y, wq.x) * 40.0)), ring * 0.8);
                    // eyes along the wheel
                    float N = 10.0 + w * 4.0;
                    float spin = AL_TIME * (w % 2 == 0 ? 0.08 : -0.06) * (1.0 + AL_TRIP);
                    float aa = atan2(wq.y, wq.x) + spin;
                    float cell = TAU / N;
                    float id = floor(aa / cell);
                    float la = (aa - (id + 0.5) * cell) * R;
                    float2 ep = float2(la, rr - R);
                    float4 e = Eye(ep, 0.075, 0.03, gaze, open, 1.0, id + w * 13.0);
                    col = lerp(col, e.rgb, e.a);
                }

                // The great eye.
                float4 big = Eye(q, 0.5, 0.21, gaze, open, 2.0, 0.0);
                col = lerp(col, big.rgb, big.a);

                col += PulseRing(rd, float3(0, 0, 1)) * _Gold.rgb * 0.5;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
