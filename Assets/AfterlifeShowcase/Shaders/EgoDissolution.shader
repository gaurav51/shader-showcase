// Realm V: ego dissolution. The whole sky is projected stereographically onto a plane and turned
// into log-polar coordinates, where zooming is just scrolling. The log-radius wraps every period
// and two layers half a period apart are cross-faded, so the dive never ends. Each point is
// folded into a spiralling kaleidoscope and fed to a Julia set whose constant drifts, coloured by
// smooth escape time and an orbit trap. Straight ahead is the vanishing point of white light.
Shader "Afterlife/Ego Dissolution"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _ZoomSpeed ("Zoom Speed", Float) = 0.32
        _Folds ("Kaleidoscope Folds", Float) = 6
        _Spiral ("Spiral Twist", Float) = 0.9
        _JuliaRadius ("Julia Wander", Float) = 0.045
        [HDR] _CoreColor ("Core Light", Color) = (3.0, 2.6, 3.2, 1)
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
                float _ZoomSpeed;
                float _Folds;
                float _Spiral;
                float _JuliaRadius;
                half4 _CoreColor;
            CBUFFER_END

            float3 Layer(float lz, float th, float2 c)
            {
                float ang = th + lz * _Spiral + AL_TIME * 0.05;
                ang += sin(th * _Folds + AL_TIME * 0.7) * 0.06 * AL_TRIP;
                float wedge = TAU / _Folds;
                ang = abs(Mod1(ang, wedge) - wedge * 0.5);
                float2 z = exp(lz) * float2(cos(ang), sin(ang)) * 1.15;

                float trap = 1e5, trapLine = 1e5;
                float it = 0.0;
                float m = 0.0;
                bool escaped = false;
                [loop] for (int n = 0; n < 48; n++)
                {
                    z = float2(z.x * z.x - z.y * z.y, 2.0 * z.x * z.y) + c;
                    m = dot(z, z);
                    trap = min(trap, abs(sqrt(m) - 0.55));
                    trapLine = min(trapLine, abs(z.x + z.y * 0.3));
                    if (m > 256.0) { escaped = true; break; }
                    it += 1.0;
                }
                float3 col;
                float hueShift = AL_TIME * 0.06 * (1.0 + AL_TRIP * 2.0);
                if (escaped)
                {
                    float sit = it - log2(log2(m)) + 4.0;
                    col = Palette(sit * 0.07 + hueShift, float3(0.45, 0.4, 0.5), float3(0.5, 0.45, 0.5), float3(1.0, 1.0, 1.0), float3(0.0, 0.33, 0.67));
                    col *= 0.15 + 0.85 * saturate(sit / 22.0);
                }
                else
                {
                    col = Palette(trap * 2.0 + hueShift + 0.5, float3(0.3, 0.2, 0.4), float3(0.3, 0.3, 0.4), float3(1, 1, 1), float3(0.3, 0.2, 0.2)) * 0.6;
                }
                col += exp(-trap * 40.0) * float3(0.7, 0.55, 0.9);
                col += exp(-trapLine * 80.0) * Spectrum(hueShift + lz) * 0.45;
                return col;
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                rd.xy = mul(Rot2(AL_TIME * 0.045), rd.xy);
                float2 uv = rd.xy / max(1.0 + rd.z, 1e-3);
                float r = length(uv);
                float lr = log(r + 1e-7);
                float th = atan2(uv.y, uv.x);

                float a = AL_TIME * 0.07;
                float2 c = float2(-0.8, 0.156) + _JuliaRadius * float2(cos(a), sin(a * 1.3));
                c += float2(sin(AL_TIME * 0.13), cos(AL_TIME * 0.17)) * 0.02 * AL_TRIP + float2(0.0, 0.03) * AL_PULSE;

                const float P = 1.0986; // log(3): one wrap of the zoom
                float3 col = 0;
                [unroll] for (int k = 0; k < 2; k++)
                {
                    float phase = frac((lr - AL_TIME * _ZoomSpeed) / P + k * 0.5);
                    float w = sin(phase * PI);
                    w *= w;
                    float lz = (phase - 0.5) * P;
                    col += w * Layer(lz, th, c);
                }

                // Vanishing point of light ahead, darkness behind (hides the infinitely small detail).
                col = lerp(col, _CoreColor.rgb, exp(-r * 24.0));
                col += _CoreColor.rgb * exp(-r * 14.0) * 0.2 * (1.0 + AL_PULSE * 3.0);
                col = lerp(col, float3(0.02, 0.0, 0.04), saturate(exp(-1.0 / max(r, 1e-4) * 6.0) * 1.2));
                col += PulseRing(normalize(i.viewDirWS), float3(0, 0, 1)) * 0.6;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
