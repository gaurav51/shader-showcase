// Realm XVIII: Paradise, the celestial rose. You float at the heart of an immense white rose whose
// petals rise around you in sixteen tiers like an amphitheatre, every petal filled with souls
// shining like stars. Each tier is a cylinder hit analytically by the ray (nearest first, so lower
// tiers' petal tips overlap the ones behind); petals are shaped, veined and rimmed in (around, up)
// coordinates. Overhead burns a single point of light, circled by nine spinning rings of angels:
// the inner rings fastest, as in Dante's Paradiso. Beneath you lies a lake of light, and golden
// motes drift down.
Shader "Afterlife/Paradise"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Turn ("Rose Turn Speed", Float) = 0.01
        [HDR] _Light ("Divine Light", Color) = (3.0, 2.8, 2.4, 1)
        [HDR] _Soul ("Souls", Color) = (2.8, 2.4, 1.6, 1)
        _Petal ("Petal", Color) = (1.0, 0.96, 0.9, 1)
        _PetalBase ("Petal Base", Color) = (0.95, 0.55, 0.45, 1)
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
                float _Turn;
                half4 _Light;
                half4 _Soul;
                half4 _Petal;
                half4 _PetalBase;
            CBUFFER_END

            static const int Tiers = 16;

            float3 Heavens(float3 rd)
            {
                float ang = acos(clamp(rd.y, -1.0, 1.0));           // angle from the zenith
                float phi = atan2(rd.z, rd.x);
                float3 col = lerp(float3(1.0, 0.8, 0.6), float3(0.85, 0.8, 0.95), saturate(rd.y)) * (0.3 + 0.25 * saturate(rd.y));
                col += _Light.rgb * (exp(-ang * 70.0) * 5.0 + exp(-ang * 7.0) * 0.5 + exp(-ang * 2.5) * 0.12);
                // nine rings of angels
                [unroll] for (int j = 1; j <= 9; j++)
                {
                    float r = 0.035 + j * 0.042;
                    float band = exp(-abs(ang - r) * 260.0);
                    float n = 10.0 + j * 5.0;
                    float speed = 1.6 / j;
                    float a = frac(phi / TAU * n - AL_TIME * speed * (j % 2 == 0 ? 1.0 : -1.0));
                    float angel = exp(-pow((a - 0.5) * 6.0, 2.0)) * exp(-abs(ang - r) * 500.0);
                    float3 rc = Palette(j / 9.0 * 0.5, float3(0.95, 0.75, 0.6), float3(0.15, 0.25, 0.35), float3(1, 1, 1), float3(0.0, 0.1, 0.2));
                    col += rc * (band * 0.6 + angel * 3.0) * (1.0 + AL_PULSE * 0.6);
                }
                return col;
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rdView = normalize(i.viewDirWS);
                float3 rd = rdView;
                rd.yz = mul(Rot2(-0.35), rd.yz);                    // gaze lifted into the rose
                rd.xz = mul(Rot2(AL_TIME * _Turn), rd.xz);

                float3 col = Heavens(rd);
                float horiz = length(rd.xz);
                float phi = atan2(rd.z, rd.x);
                bool hit = false;

                [loop] for (int k = 0; k < Tiers; k++)
                {
                    float R = 6.0 + k * 1.45;
                    float y0 = -4.0 + k * 2.1;
                    float h = 2.7 + k * 0.08;
                    float t = R / max(horiz, 1e-4);
                    float y = rd.y * t;
                    float v = (y - y0) / h;
                    if (v < 0.0 || v > 1.0) continue;
                    float n = round(TAU * R / 2.6);
                    float a = phi / TAU * n + k * 0.5;
                    float u = frac(a) - 0.5;
                    float pid = floor(a);
                    float tip = 1.0 - pow(abs(u) * 2.0, 2.2) * 0.55;
                    if (v > tip) continue;
                    // a petal
                    float edge = saturate((tip - v) * 14.0) * saturate((0.5 - abs(u)) * 14.0);
                    float3 petal = lerp(_PetalBase.rgb, _Petal.rgb, smoothstep(0.0, 0.8, v));
                    petal *= 0.55 + 0.45 * v;                                       // shadowed at the base
                    petal *= 0.85 + 0.15 * cos(u * PI);                             // cupped
                    petal += _Light.rgb * 0.08 * (1.0 - edge);                     // glowing rim
                    petal *= 1.0 - 0.15 * exp(-abs(u) * 60.0);                     // central vein
                    petal *= (0.55 + k * 0.03) * (0.9 + 0.2 * Hash12(float2(pid, k)));   // nearer the light, brighter; each petal its own
                    // souls on the petal
                    float2 sg = float2(u * 4.0 + 2.0, v * 5.0);
                    float2 sc = floor(sg);
                    float sh = Hash12(sc + pid * 13.0 + k * 101.0);
                    float2 so = (float2(Hash12(sc + 3.7 + pid), Hash12(sc + 8.1 + pid)) - 0.5) * 0.5;
                    float sd = length(frac(sg) - 0.5 - so);
                    float tw = 0.7 + 0.3 * sin(AL_TIME * (1.0 + sh * 3.0) + sh * 40.0);
                    petal += _Soul.rgb * step(0.35, sh) * exp(-sd * sd * 60.0) * tw * 0.9;
                    col = lerp(col * 0.9, petal, 0.94);
                    // the next tier's light shows a little through the petal's tip
                    hit = true;
                    break;
                }

                if (!hit && rd.y < 0.0)
                {
                    // the lake of light below
                    float t = -4.0 / rd.y;
                    float3 p = rd * t;
                    float ripple = Noise3(float3(p.xz * 0.6, AL_TIME * 0.2));
                    col = lerp(float3(1.2, 1.0, 0.7), float3(1.6, 1.4, 1.1), ripple) * 0.75;
                    col += Heavens(reflect(rd, float3(0, 1, 0))) * 0.3;
                }

                // motes drifting down
                float3 g = rdView * 34.0 + float3(sin(AL_TIME * 0.2), AL_TIME * 0.25, 0.0);
                float3 c = floor(g);
                float mh = Hash13(c);
                float md = length(frac(g) - 0.5);
                col += _Soul.rgb * step(0.95, mh) * exp(-md * md * 150.0) * 0.4;

                col += PulseRing(rdView, float3(0, 1, 0)) * _Light.rgb * 0.3;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
