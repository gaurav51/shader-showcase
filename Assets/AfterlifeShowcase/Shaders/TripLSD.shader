// Trip I: LSD, the breathing world. The things people describe: surfaces that breathe, intricate
// rainbow patterns crawling over everything, colours turned up and moving lights leaving trails.
// Rolling hills (a sum of sines) swell in waves that ripple out from you. Every surface carries a
// "tapestry": domain-warped space folded by abs/rotate/scale five times, whose fold lines become
// a living web of colour. The sky swirls with the same pattern, and orbs on Lissajous paths drag
// tracers (copies of themselves a moment in the past, fading and shifting hue).
Shader "Psychedelics/LSD"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Speed ("Float Speed", Float) = 0.8
        _Breath ("Breathing", Float) = 0.22
        _Saturation ("Colour Boost", Float) = 1.25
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
                float _Speed;
                float _Breath;
                float _Saturation;
            CBUFFER_END

            static float3 s_Ro;

            float3 Tapestry(float2 uv, float seed)
            {
                float2 w = uv + (float2(Fbm3(float3(uv * 0.7, AL_TIME * 0.08 + seed)), Fbm3(float3(uv * 0.7 + 5.2, AL_TIME * 0.08))) - 0.5) * 1.6;
                float2 p = w;
                float3 col = 0;
                [unroll] for (int i = 0; i < 5; i++)
                {
                    p = abs(p) - 0.6;
                    p = mul(Rot2(0.7 + i * 0.4 + AL_TIME * 0.05 * (1.0 + AL_TRIP)), p);
                    p *= 1.35;
                    float web = exp(-min(abs(p.x), abs(p.y)) * 10.0);
                    col += Spectrum(length(p) * 0.15 + AL_TIME * 0.06 + i * 0.12 + seed) * web * 0.55;
                }
                return col;
            }

            float Height(float2 xz)
            {
                float h = sin(xz.x * 0.35) * cos(xz.y * 0.28) * 1.1 + sin(xz.x * 0.8 + xz.y * 0.6) * 0.35 + sin(xz.y * 1.3 - xz.x * 0.4) * 0.15;
                float r = length(xz - s_Ro.xz);
                float swell = 1.0 + _Breath * sin(AL_TIME * 0.9) + 0.12 * sin(r * 1.2 - AL_TIME * 2.2) * (0.5 + AL_TRIP);
                return h * swell - 1.4;
            }

            float3 Boost(float3 c)
            {
                float l = dot(c, float3(0.3, 0.59, 0.11));
                return max(lerp(l.xxx, c, _Saturation + AL_TRIP * 0.4), 0.0);
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float z0 = AL_TIME * _Speed;
                s_Ro = float3(sin(AL_TIME * 0.09) * 2.0, 0.0, z0);
                s_Ro.y = Height(s_Ro.xz) + 1.6;

                // ----- sky: a slow whirlpool of the same tapestry -----
                float2 sp = rd.xz / max(rd.y + 0.25, 0.05);
                float sr = length(sp);
                float sa = atan2(sp.y, sp.x) + AL_TIME * 0.05 + 1.5 / (sr + 0.5);
                float3 col = Tapestry(float2(cos(sa), sin(sa)) * sr * 0.8, 0.3) * 1.2;
                col += Palette(rd.y * 0.8 + AL_TIME * 0.03, float3(0.35, 0.3, 0.45), float3(0.3, 0.3, 0.35), float3(1, 1, 1), float3(0.0, 0.33, 0.67)) * 0.4;

                // ----- terrain -----
                float t = 0.05;
                bool hit = false;
                [loop] for (int s = 0; s < 110; s++)
                {
                    float3 p = s_Ro + rd * t;
                    float dy = p.y - Height(p.xz);
                    if (dy < 0.002 * t) { hit = true; break; }
                    t += dy * 0.5;
                    if (t > 45.0) break;
                }
                if (hit)
                {
                    float3 p = s_Ro + rd * t;
                    float e = 0.02;
                    float3 n = normalize(float3(Height(p.xz - float2(e, 0)) - Height(p.xz + float2(e, 0)), 2.0 * e,
                                                Height(p.xz - float2(0, e)) - Height(p.xz + float2(0, e))));
                    float3 base = Palette(p.y * 0.25 + p.z * 0.01, float3(0.25, 0.45, 0.3), float3(0.2, 0.3, 0.25), float3(1, 1, 1), float3(0.1, 0.3, 0.6));
                    float3 pat = Tapestry(p.xz * 0.45, 0.0);
                    float diff = saturate(dot(n, normalize(float3(0.3, 0.8, 0.4)))) * 0.7 + 0.3;
                    col = base * diff * 0.3 + pat * (1.2 + 0.4 * sin(AL_TIME * 1.3 + p.x));
                    col += pow(1.0 - saturate(dot(n, -rd)), 4.0) * Spectrum(AL_TIME * 0.1 + p.z * 0.05) * 0.5;
                    float3 haze = Palette(AL_TIME * 0.04, float3(0.4, 0.3, 0.5), float3(0.3, 0.3, 0.3), float3(1, 1, 1), float3(0.0, 0.33, 0.67)) * 0.5;
                    col = lerp(col, haze, 1.0 - exp(-t * 0.04));
                }

                // ----- orbs with tracers -----
                [unroll] for (int o = 0; o < 3; o++)
                {
                    [unroll] for (int k = 0; k < 7; k++)
                    {
                        float tt = AL_TIME - k * 0.09 * (1.0 + AL_TRIP * 1.5);
                        float3 q = float3(sin(tt * (0.7 + o * 0.23) + o * 2.0) * 2.5, sin(tt * (0.9 + o * 0.17) + o) * 1.0 + 0.4, 6.0 + cos(tt * 0.5 + o * 1.3) * 1.5);
                        float along = dot(rd, q);
                        float d = length(cross(rd, q));
                        float g = along > 0.0 ? exp(-d * d * 400.0) : 0.0;
                        col += Spectrum(o * 0.33 + k * 0.06 + AL_TIME * 0.1) * g * (k == 0 ? 3.0 : 1.2 * pow(0.72, k));
                    }
                }

                col = Boost(col);
                col += PulseRing(rd, float3(0, 0, 1)) * 0.6;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
