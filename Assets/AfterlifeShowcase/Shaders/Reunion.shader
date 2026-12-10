// Realm XIV: the reunion. Two lovers meet again in heaven. Each is a being of light: a figure
// built from a few tapered capsules and a halo, drawn as volumetric glow by stepping through it
// and summing exp(-distance). A glowing thread runs between their reaching hands. The story runs
// on the realm's own clock (_RealmAge, 42 s loop): they drift together over a sea of clouds, their
// hands meet, they embrace, then their light rises as a double helix and blooms into a heart in
// the sky, filled with a slowly turning kaleidoscope.
Shader "Afterlife/Reunion"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _RealmAge ("Realm Age (set by AfterlifeRig)", Float) = 0
        [HDR] _SoulA ("Soul A", Color) = (2.6, 1.35, 1.0, 1)
        [HDR] _SoulB ("Soul B", Color) = (1.0, 1.4, 2.8, 1)
        [HDR] _Thread ("Thread", Color) = (3.0, 0.9, 0.9, 1)
        [HDR] _Dawn ("Dawn Light", Color) = (3.0, 2.2, 1.8, 1)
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
                half4 _SoulA;
                half4 _SoulB;
                half4 _Thread;
                half4 _Dawn;
            CBUFFER_END

            static const float3 Centre = float3(0.0, -1.0, 5.5);

            // story state (set once per pixel)
            static float s_D, s_Reach, s_Lift, s_Meet, s_Embrace, s_Ascend, s_Loop;

            float Tapered(float3 p, float3 a, float3 b, float ra, float rb)
            {
                float3 pa = p - a, ba = b - a;
                float h = saturate(dot(pa, ba) / dot(ba, ba));
                return length(pa - ba * h) - lerp(ra, rb, h);
            }

            // A figure facing +x, standing at the origin. Returns the hand position via out.
            float Figure(float3 p, float breathe, out float3 hand)
            {
                float d = Tapered(p, float3(0, 0.0, 0), float3(0, 1.0, 0), 0.34 + breathe * 0.02, 0.14);         // robe
                d = min(d, Tapered(p, float3(0, 0.95, 0), float3(0.02, 1.38, 0), 0.16, 0.12));                 // torso
                d = min(d, length(p - float3(0.03 + s_Embrace * 0.06, 1.62, 0)) - 0.13);                        // head
                hand = float3(s_Reach, 1.12 + s_Lift, 0.0);
                float3 sh1 = float3(0.03, 1.34, 0.15), sh2 = float3(0.03, 1.34, -0.15);
                d = min(d, Tapered(p, sh1, hand + float3(0, 0, 0.03), 0.05, 0.035));                           // arms
                d = min(d, Tapered(p, sh2, lerp(float3(0.05, 0.85, -0.2), hand - float3(0, 0, 0.03), s_Embrace), 0.05, 0.035));
                float2 halo = float2(length(p.xz - float2(0.03, 0)) - 0.15, p.y - 1.86);
                d = min(d, length(halo) - 0.012);                                                                // halo
                return d;
            }

            float3 Clouds(float3 rd, float3 sky)
            {
                if (rd.y >= -0.005) return sky;
                float3 acc = 0;
                float alpha = 0;
                [unroll] for (int l = 0; l < 3; l++)
                {
                    float y = -1.05 - l * 0.45;
                    float t = y / rd.y;
                    float3 p = rd * t;
                    float2 uv = p.xz * 0.28 + float2(AL_TIME * 0.02, 0) + l * 5.1;
                    float dens = smoothstep(0.35, 0.72, Fbm3(float3(uv, l * 1.7 + AL_TIME * 0.01)));
                    float lit = 0.55 + 0.6 * Fbm3(float3(uv * 2.0 + 3.1, l));
                    float3 c = lerp(float3(0.3, 0.2, 0.32), float3(0.62, 0.48, 0.55), lit) * (0.8 - l * 0.12);
                    // the lovers' light on the clouds beneath them
                    float2 dA = p.xz - (Centre.xz + float2(-s_D, 0));
                    float2 dB = p.xz - (Centre.xz + float2(s_D, 0));
                    c += _SoulA.rgb * exp(-dot(dA, dA) * 1.5) * 0.35 + _SoulB.rgb * exp(-dot(dB, dB) * 1.5) * 0.35;
                    c = lerp(c, sky, 1.0 - exp(-t * 0.03));
                    float a = dens * (1.0 - alpha);
                    acc += c * a;
                    alpha += a;
                }
                return acc + sky * (1.0 - alpha);
            }

            float PointGlow(float3 rd, float3 q, float k)
            {
                float along = dot(rd, q);
                if (along <= 0.0) return 0.0;
                float d = length(cross(rd, q));
                return exp(-d * k);
            }

            float Heart(float2 p)
            {
                p.x = abs(p.x);
                if (p.y + p.x > 1.0) return length(p - float2(0.25, 0.75)) - 0.35355;
                float2 a = p - float2(0.0, 1.0);
                float2 b = p - 0.5 * max(p.x + p.y, 0.0);
                return sqrt(min(dot(a, a), dot(b, b))) * sign(p.x - p.y);
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float a = fmod(max(_RealmAge, 0.0), 42.0);
                s_D = lerp(2.6, 0.55, smoothstep(0.0, 14.0, a));
                s_Embrace = smoothstep(19.0, 24.0, a);
                s_D = lerp(s_D, 0.26, s_Embrace);
                s_Meet = smoothstep(13.0, 15.0, a);
                s_Ascend = smoothstep(24.0, 30.0, a);
                s_Loop = 1.0 - smoothstep(39.0, 42.0, a);
                s_Reach = lerp(0.25, s_D, smoothstep(2.0, 12.0, a));
                s_Lift = s_Meet * 0.12 + s_Embrace * 0.1;
                float breathe = sin(AL_TIME * 1.4);

                // ----- sky -----
                float3 sunDir = normalize(float3(0.0, 0.85, 1.0));
                float sc = saturate(dot(rd, sunDir));
                float3 sky = lerp(float3(0.75, 0.42, 0.5), float3(0.12, 0.1, 0.32), saturate(rd.y * 1.6 + 0.15)) * 0.32;
                sky += _Dawn.rgb * (pow(sc, 60.0) * 0.12 + pow(sc, 900.0) * 0.8) * (1.0 + s_Meet * 0.5);
                float3 col = Clouds(rd, sky);

                // ----- the heart in the sky -----
                if (rd.z > 0.1)
                {
                    float2 q = rd.xy / rd.z;
                    float2 hp = (q - float2(0.0, 0.18)) / 0.32;
                    hp.y = hp.y + 0.55;
                    float h = Heart(hp);
                    float bloomIn = s_Ascend * s_Loop;
                    float outline = exp(-abs(h) * 40.0) * 1.4 + exp(-abs(h) * 8.0) * 0.25;
                    // kaleidoscope inside
                    float2 k = mul(Rot2(AL_TIME * 0.1), hp - float2(0, 0.5));
                    float ka = atan2(k.y, k.x);
                    float wedge = TAU / 8.0;
                    ka = abs(Mod1(ka, wedge) - wedge * 0.5);
                    k = length(k) * float2(cos(ka), sin(ka));
                    float acc = 0;
                    [unroll] for (int n = 0; n < 5; n++)
                    {
                        k = abs(k) / dot(k, k) - 0.9;
                        acc += exp(-length(k) * 3.0);
                    }
                    float3 inner = lerp(_SoulA.rgb, _SoulB.rgb, 0.5 + 0.5 * sin(acc * 3.0 + AL_TIME)) * acc * 0.3;
                    float3 heart = _Thread.rgb * outline + inner * smoothstep(0.02, -0.05, h);
                    col += heart * bloomIn;
                }

                // ----- the two beings of light (volumetric glow) -----
                float3 gA = 0, gB = 0;
                float3 handA = 0, handB = 0;
                float dt = 0.06;
                float tStart = Centre.z - 2.2, tEnd = Centre.z + 1.2;
                float jitter = Hash12(i.positionCS.xy) * dt;
                [loop] for (float t = tStart + jitter; t < tEnd; t += dt)
                {
                    float3 p = rd * t;
                    float3 lpA = p - (Centre + float3(-s_D, 0, 0));
                    float3 lpB = p - (Centre + float3(s_D, 0, 0));
                    lpB.x = -lpB.x;
                    float dA = Figure(lpA, breathe, handA);
                    float dB = Figure(lpB, -breathe, handB);
                    gA += exp(-max(dA, 0.0) * 30.0) * (dA < 0.0 ? 1.3 : 1.0);
                    gB += exp(-max(dB, 0.0) * 30.0) * (dB < 0.0 ? 1.3 : 1.0);
                }
                float flare = 1.0 + s_Meet * 0.4 + s_Embrace * 0.6 + AL_PULSE;
                col += (_SoulA.rgb * gA + _SoulB.rgb * gB) * dt * 0.28 * flare * s_Loop;

                // ----- the thread between their hands -----
                float3 hA = Centre + float3(-s_D + s_Reach, 1.12 + s_Lift, 0);
                float3 hB = Centre + float3(s_D - s_Reach, 1.12 + s_Lift, 0);
                float thread = 0;
                [unroll] for (int k2 = 0; k2 <= 20; k2++)
                {
                    float u = k2 / 20.0;
                    float3 q = lerp(hA, hB, u);
                    q.y -= sin(u * PI) * 0.25 * (1.0 - s_Meet);
                    q.y += sin(u * TAU * 2.0 + AL_TIME * 3.0) * 0.03 * (1.0 - s_Meet);
                    thread = max(thread, PointGlow(rd, q, 900.0));
                }
                col += _Thread.rgb * thread * (0.6 + s_Meet * 0.8) * s_Loop;
                float joined = PointGlow(rd, (hA + hB) * 0.5, 60.0) * s_Meet;
                col += float3(3.0, 2.4, 2.6) * joined * (0.6 + 0.4 * sin(AL_TIME * 4.0)) * s_Loop;

                // ----- their light rising as a double helix -----
                if (s_Ascend > 0.001)
                {
                    float helix = 0;
                    float3 hc = 0;
                    [unroll] for (int k3 = 0; k3 < 28; k3++)
                    {
                        float u = k3 / 28.0;
                        float y = u * 3.2 * s_Ascend;
                        float ang = u * 12.0 - AL_TIME * 1.5;
                        float3 base = Centre + float3(0, 1.4 + y, 0);
                        float3 qA = base + float3(cos(ang), 0, sin(ang)) * 0.35 * (1.0 - u * 0.5);
                        float3 qB = base - float3(cos(ang), 0, sin(ang)) * 0.35 * (1.0 - u * 0.5);
                        float g1 = PointGlow(rd, qA, 160.0) * (1.0 - u);
                        float g2 = PointGlow(rd, qB, 160.0) * (1.0 - u);
                        hc += _SoulA.rgb * g1 + _SoulB.rgb * g2;
                    }
                    col += hc * 0.8 * s_Ascend * s_Loop;
                }

                col += PulseRing(rd, normalize(Centre + float3(0, 1.2, 0))) * _Thread.rgb * 0.4;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
