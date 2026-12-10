// Bardo VI: the six lights of rebirth. Late in the Bardo of becoming the text says the wind of
// karma drives you on, and the dull lights of the six realms of rebirth shine, each drawing you
// toward a womb: white for the gods, red for the jealous gods, blue for humans, green for animals,
// yellow for hungry ghosts, smoky for the hells. Its advice is to choose with care, and it calls
// a human birth precious. Here you are buffeted across a twilight plain by karmic wind while six
// doorways of dull light stand on the horizon, each holding smaller doorways inside it forever,
// beckoning in turn. Then the blue doorway of a human birth grows, a lotus opens around it, warm
// golden womb light fills everything, and the cycle begins again.
Shader "Bardo/Six Lights"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _RealmAge ("Realm Age (set by AfterlifeRig)", Float) = 0
        _Loop ("Seconds Per Cycle", Float) = 40
        _Wind ("Wind Strength", Float) = 1
        [HDR] _Womb ("Womb Light", Color) = (1.6, 1.05, 0.55, 1)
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
                float _Wind;
                half4 _Womb;
            CBUFFER_END

            // left to right: hells, hungry ghosts, animals, humans, jealous gods, gods
            static const float3 RealmLight[6] =
            {
                float3(0.32, 0.3, 0.32), float3(0.75, 0.65, 0.25), float3(0.25, 0.6, 0.32),
                float3(0.3, 0.45, 0.9), float3(0.75, 0.25, 0.22), float3(0.8, 0.8, 0.82)
            };
            static const int Human = 3;

            float ArchD(float2 p, float w, float hs)
            {
                if (p.y < hs) return max(abs(p.x) - w, -p.y);
                return length(p - float2(0.0, hs)) - w;
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float age = fmod(max(_RealmAge, 0.0), _Loop);
                float choose = smoothstep(21.0, 29.0, age) * (1.0 - smoothstep(36.0, 40.0, age));
                float womb = smoothstep(29.0, 33.0, age) * (1.0 - smoothstep(35.5, 39.5, age));
                float gust = _Wind * (1.0 - choose * 0.7);

                // buffeted by the wind
                float sway = (Noise3(float3(AL_TIME * 0.7, 0.0, 0.0)) - 0.5) * 0.05 * gust;
                rd.xz = mul(Rot2(sway), rd.xz);
                rd.yz = mul(Rot2((Noise3(float3(0.0, AL_TIME * 0.9, 3.0)) - 0.5) * 0.03 * gust), rd.yz);

                float az = atan2(rd.x, rd.z);
                float el = asin(clamp(rd.y, -1.0, 1.0));

                // twilight sky streaked by wind
                float3 col = lerp(float3(0.16, 0.12, 0.2), float3(0.04, 0.04, 0.1), saturate(el * 2.2));
                col += float3(0.35, 0.18, 0.22) * exp(-abs(el) * 14.0) * 0.4;
                float streak = Fbm3(float3(az * 2.0 - AL_TIME * 0.9 * gust, el * 16.0, AL_TIME * 0.05));
                col += float3(0.25, 0.22, 0.32) * smoothstep(0.5, 0.85, streak) * 0.35 * saturate(el * 6.0 + 0.2);

                if (el < 0.0)
                {
                    float2 gp = rd.xz / max(-rd.y, 0.015);
                    float grass = Fbm3(float3(gp.x * 0.4 - AL_TIME * 1.4 * gust, gp.y * 0.12, 2.0));
                    col = lerp(float3(0.03, 0.025, 0.04), float3(0.1, 0.09, 0.1), grass);
                    col = lerp(col, float3(0.14, 0.1, 0.16), exp(el * 25.0));
                }

                // the six doorways
                [unroll] for (int k = 0; k < 6; k++)
                {
                    float azk = radians(-40.0 + k * 16.0);
                    bool human = k == Human;
                    float grow = human ? 1.0 + 1.6 * choose : 1.0;
                    float dim = human ? 1.0 + 1.5 * choose : 1.0 - 0.85 * choose;
                    float beckon = 0.35 + 0.65 * pow(saturate(0.5 + 0.5 * sin(AL_TIME * 1.1 - k * 1.05)), 4.0);
                    float2 p = float2(az - azk, el) / grow;
                    float w = 0.05, hs = 0.09;
                    float3 lc = RealmLight[k];
                    float d0 = ArchD(p, w, hs);
                    float3 add = 0;
                    if (d0 < 0.0)
                    {
                        // inside: a soft vision, and smaller doorways nested forever
                        float vision = Fbm3(float3(p * 30.0, AL_TIME * 0.2 + k * 7.0));
                        add = lc * (0.45 + 0.5 * vision);
                        float s = 1.0;
                        [unroll] for (int n = 1; n < 6; n++)
                        {
                            s *= 0.72;
                            float dn = ArchD(p / s, w, hs) * s;
                            add += lc * exp(-abs(dn) * 900.0 / grow) * 0.6;
                            add *= dn < 0.0 ? 1.08 : 1.0;
                        }
                    }
                    add += lc * exp(-abs(d0) * 500.0 / grow) * 1.1;                 // the door frame glows
                    add += lc * exp(-max(d0, 0.0) * 40.0 / grow) * 0.12;           // spill into the dusk
                    // reflected on the plain
                    if (el < 0.0) add += lc * exp(-abs(az - azk) * 30.0 / grow) * exp(el * 18.0) * 0.25;
                    col += add * beckon * dim * (human ? 1.0 : 0.85);

                    // a lotus opens around the human doorway
                    if (human && choose > 0.01)
                    {
                        float2 lp = p - float2(0.0, 0.07);
                        float lr = length(lp);
                        float la = atan2(lp.y, lp.x);
                        float pa = frac(la / TAU * 12.0) - 0.5;
                        float pr = (lr - 0.085) / (0.07 * choose + 1e-3);
                        float petal = smoothstep(0.04, 0.0, abs(pa) - 0.42 * sin(saturate(pr) * 3.14159)) * step(0.0, pr) * step(pr, 1.0);
                        col += lerp(float3(1.0, 0.55, 0.6), float3(1.0, 0.9, 0.85), saturate(pr)) * petal * choose * 0.7 * step(0.0, d0);
                    }
                }

                // dust carried on the wind
                [unroll] for (int l = 0; l < 2; l++)
                {
                    float3 g = rd * (40.0 + l * 22.0);
                    g.x -= AL_TIME * (6.0 + l * 4.0) * gust;
                    float3 cell = floor(g);
                    float h = Hash13(cell + l * 5.0);
                    float3 f = frac(g) - 0.5;
                    float d = length(float2(f.x * 0.35, f.y));
                    col += step(0.94, h) * exp(-d * d * 400.0) * float3(0.5, 0.45, 0.55) * 0.5 * gust;
                }

                // the womb light fills everything
                float azH = radians(-40.0 + Human * 16.0);
                float dh = length(float2(az - azH, el - 0.07));
                float reach = womb * womb * 3.5;
                float fill = smoothstep(reach + 0.2, reach - 0.2, dh) * womb;
                float3 warm = _Womb.rgb * (0.65 + 0.25 * Fbm3(rd * 3.0 + AL_TIME * 0.05)) * (0.8 + 0.2 * sin(AL_TIME * 1.5));
                col = lerp(col, warm, fill);

                col += PulseRing(rd, float3(0, 0, 1)) * _Womb.rgb * 0.4;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
