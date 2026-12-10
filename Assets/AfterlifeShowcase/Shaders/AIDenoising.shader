// AI realm V: the denoising, order from noise. The whole sky is a diffusion model dreaming. On the
// realm's own 20 s loop it runs 30 sampler steps: pure noise, then a coarse blurry layout, then
// detail, until a dream landscape stands clear (layered ridgelines, a lake mirroring them, and a
// great moon holding a Julia fractal). It holds, then forward diffusion drowns it in noise again
// and the next dream (new seed, new palette, new fractal) begins. Each step is
// x = sqrt(1 - s^2) * image + s * noise, with a cosine noise schedule and fresh noise every step;
// early steps sample the image coarsely, the way a latent sketch comes first.
Shader "AIAfterlife/Denoising"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _RealmAge ("Realm Age (set by AfterlifeRig)", Float) = 0
        _Loop ("Seconds Per Dream", Float) = 20
        _Steps ("Sampler Steps", Float) = 30
        [HDR] _Progress ("Progress Bar", Color) = (1.4, 2.2, 2.8, 1)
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
                float _RealmAge;
                float _Loop;
                float _Steps;
                half4 _Progress;
            CBUFFER_END

            float3 Pal(float t, float seed)
            {
                // a harmonious dusk palette, shifted as a whole by the seed
                return Palette(t, float3(0.5, 0.42, 0.5), float3(0.45, 0.38, 0.4), float3(1, 1, 1),
                               float3(0.0, 0.12, 0.25) + Hash12(float2(seed, 1)) * 0.8);
            }

            float Julia(float2 z, float2 c)
            {
                float n = 0;
                [loop] for (int k = 0; k < 48; k++)
                {
                    z = float2(z.x * z.x - z.y * z.y, 2.0 * z.x * z.y) + c;
                    if (dot(z, z) > 16.0) break;
                    n += 1.0;
                }
                return n / 48.0;
            }

            // the clean image, in sky coordinates (azimuth, elevation)
            float3 Dream(float2 ae, float seed)
            {
                float az = ae.x, el = ae.y;
                bool lake = el < 0.0;
                float e = abs(el);
                if (lake) e += sin(az * 60.0 + e * 200.0) * 0.003 * exp(-e * 4.0);
                // sky
                float3 col = lerp(Pal(0.1, seed) * 1.1, Pal(0.6, seed) * 0.35, saturate(e * 1.6));
                // the moon: a Julia set
                float2 mc = float2(0.0, 0.32);
                float2 mp = float2(az, e) - mc;
                float mr = length(mp);
                if (mr < 0.2)
                {
                    float2 c = float2(-0.75, 0.12) + (float2(Hash12(float2(seed, 7)), Hash12(float2(seed, 8))) - 0.5) * float2(0.25, 0.2);
                    float j = Julia(mp / 0.2 * 1.5, c);
                    float3 jc = Pal(j * 1.5 + 0.3, seed + 3.0) * (0.4 + j * 1.6);
                    col = lerp(col, jc * 1.3, smoothstep(0.2, 0.19, mr));
                }
                col += Pal(0.15, seed) * exp(-max(mr - 0.2, 0.0) * 12.0) * 0.4;
                // ridgelines, far to near
                [unroll] for (int l = 0; l < 4; l++)
                {
                    float ridge = 0.03 + 0.16 * (1.0 - l * 0.22) * Fbm3(float3(az * (1.2 + l * 0.9) + seed * 3.0, l * 4.1, seed));
                    ridge -= l * 0.03;
                    if (e < ridge)
                    {
                        float depth = (l + 1.0) / 4.0;
                        float3 m = lerp(Pal(0.6, seed) * 0.5, Pal(0.85, seed) * 0.08, depth);
                        m += Pal(0.15, seed) * smoothstep(ridge - 0.01, ridge, e) * 0.3 * (1.0 - depth);
                        col = m;
                    }
                }
                if (lake) col *= float3(0.55, 0.65, 0.8);
                return col;
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float2 ae = float2(atan2(rd.x, rd.z), asin(clamp(rd.y, -1.0, 1.0)));

                float age = max(_RealmAge, 0.0);
                float seed = floor(age / _Loop) + 1.0;
                float tau = frac(age / _Loop) * _Loop;
                float denoiseEnd = _Loop * 0.6, holdEnd = _Loop * 0.85;
                float sigma, step;
                if (tau < denoiseEnd)
                {
                    step = floor(tau / denoiseEnd * _Steps);
                    sigma = cos(step / _Steps * PI * 0.5);            // cosine schedule
                }
                else if (tau < holdEnd) { step = _Steps; sigma = 0.0; }
                else
                {
                    float f = (tau - holdEnd) / (_Loop - holdEnd);     // forward diffusion
                    step = _Steps + floor(f * 12.0);
                    sigma = sin(f * PI * 0.5);
                }

                // early steps see only a coarse layout
                float cell = lerp(0.0025, 0.09, sigma * sigma);
                float2 q = (floor(ae / cell) + 0.5) * cell;
                float3 clean = Dream(sigma > 0.02 ? q : ae, seed);
                float2 np = floor(ae / 0.004);
                float3 noise = float3(Hash13(float3(np, step * 3.1 + seed * 17.0)),
                                      Hash13(float3(np + 11.3, step * 3.1 + seed * 17.0)),
                                      Hash13(float3(np + 27.1, step * 3.1 + seed * 17.0))) - 0.5;
                noise = noise * 1.0 + 0.22;
                float3 col = sqrt(1.0 - sigma * sigma) * clean + sigma * noise * (0.8 + AL_TRIP * 0.4);

                // sampler progress bar, low in the view
                float barY = -0.42;
                float prog = min(step, _Steps) / _Steps;
                float barD = abs(ae.y - barY);
                if (abs(ae.x) < 0.6 && barD < 0.004)
                    col = lerp(col, (ae.x + 0.6) / 1.2 < prog ? _Progress.rgb : _Progress.rgb * 0.12, 0.8);

                col += PulseRing(rd, float3(0, 0, 1)) * _Progress.rgb * 0.4;
                return RealmOut(max(col, 0.0), _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
