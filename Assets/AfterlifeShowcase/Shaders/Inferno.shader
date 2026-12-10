// Realm XV: the Inferno, the nine circles. You stand at the rim of a vast funnel and look down.
// The pit is a heightfield in polar coordinates: nine terraces, each a ledge ending in a cliff, a
// river of fire running around every ledge, flames licking up from it (glow gathered while the ray
// skims the ledges) and the fire burning hotter the deeper you look, until the very bottom, which
// is not fire at all but a frozen lake glowing ice-blue. Embers rise, smoke churns in a blood-red
// sky, and the whole pit turns slowly beneath you.
Shader "Afterlife/Inferno"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Turn ("Turn Speed", Float) = 0.025
        [HDR] _Fire ("Fire", Color) = (3.0, 0.9, 0.15, 1)
        [HDR] _Ice ("Frozen Lake", Color) = (0.5, 1.4, 2.6, 1)
        _Rock ("Rock", Color) = (0.16, 0.1, 0.09, 1)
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
                half4 _Fire;
                half4 _Ice;
                half4 _Rock;
            CBUFFER_END

            static const float3 Centre = float3(0.0, 0.0, 27.0);
            static const float RimR = 24.0;
            static const float Ledge = 2.4;
            static const float Drop = 3.2;

            // circle index (0..8 ledges, 9 = frozen lake) and position across the ledge
            float Circle(float2 xz, out float across)
            {
                float r = length(xz - Centre.xz);
                float rr = (RimR - r) / Ledge;
                across = frac(rr);
                return clamp(floor(rr), -1.0, 9.0);
            }

            float Height(float2 xz)
            {
                float across;
                float k = Circle(xz, across);
                float n = Noise3(float3(xz * 0.6, 0.0)) * 0.35;
                if (k < 0.0) return n * 0.8;                               // the rim
                if (k >= 9.0) return -9.0 * Drop - 0.3;                     // the frozen lake
                float cliff = smoothstep(0.78, 0.98, across);               // fall to the next circle
                return -(k + cliff) * Drop + n * (1.0 - cliff) + Noise3(float3(xz * 2.0, 3.0)) * 0.2 * cliff;
            }

            float3 Blackbody(float x)
            {
                x = saturate(x);
                return float3(1.0, 0.25, 0.04) * x + float3(1.0, 0.65, 0.2) * x * x * x * 1.5;
            }

            // emission of the river of fire on each ledge
            float3 FireAt(float2 xz, float k, float across)
            {
                if (k < 0.0) return 0;
                if (k >= 9.0) return 0;
                float ang = atan2(xz.y - Centre.z, xz.x - Centre.x);
                float flow = Fbm3(float3(ang * 6.0 + AL_TIME * (0.2 + k * 0.05) * (k % 2 == 0 ? 1.0 : -1.0), across * 3.0, k + AL_TIME * 0.3));
                float river = smoothstep(0.32, 0.0, abs(across - 0.38 - (flow - 0.5) * 0.3));
                float heat = 0.5 + k * 0.08;                                 // deeper burns hotter
                return Blackbody(river * (0.5 + flow) * heat) * _Fire.rgb * 0.6;
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rdView = normalize(i.viewDirWS);
                float3 rd = rdView;
                rd.yz = mul(Rot2(0.55), rd.yz);                  // look down into the pit
                float3 ro = float3(0.0, 8.0, 3.0);
                // the pit turns: rotate the world about its axis
                float a = AL_TIME * _Turn;
                float3 roL = ro - Centre; roL.xz = mul(Rot2(a), roL.xz); ro = roL + Centre;
                rd.xz = mul(Rot2(a), rd.xz);

                // ----- sky: smoke lit from below -----
                float smoke = Fbm3(float3(rd.xz / max(rd.y + 0.35, 0.1) * 0.8, AL_TIME * 0.05));
                float3 sky = lerp(float3(0.12, 0.01, 0.0), float3(0.02, 0.0, 0.0), saturate(rd.y * 2.0));
                sky += float3(0.5, 0.1, 0.02) * smoke * smoke * (1.0 - saturate(rd.y * 1.5));
                float3 col = sky;

                // ----- march the pit -----
                float t = 0.2;
                bool hit = false;
                float3 glow = 0;
                [loop] for (int s = 0; s < 150; s++)
                {
                    float3 p = ro + rd * t;
                    float h = Height(p.xz);
                    float dy = p.y - h;
                    // flames: glow gathered while skimming over the fire
                    float across;
                    float k = Circle(p.xz, across);
                    if (dy < 3.0 && k >= 0.0 && k < 9.0)
                    {
                        float3 f = FireAt(p.xz, k, across);
                        float lick = Fbm3(float3(p.xz * 1.5, p.y * 1.2 - AL_TIME * 2.5));
                        glow += f * exp(-dy * (1.6 - lick)) * 0.05;
                    }
                    if (dy < 0.003 * t) { hit = true; break; }
                    t += max(dy * 0.4, 0.02);
                    if (t > 90.0) break;
                }
                if (hit)
                {
                    float3 p = ro + rd * t;
                    float e = 0.04;
                    float3 n = normalize(float3(Height(p.xz - float2(e, 0)) - Height(p.xz + float2(e, 0)), 2.0 * e,
                                                Height(p.xz - float2(0, e)) - Height(p.xz + float2(0, e))));
                    float across;
                    float k = Circle(p.xz, across);
                    float depth01 = saturate(-p.y / (9.0 * Drop));
                    // rock lit from below by the fire
                    float up = saturate(n.y);
                    float3 rock = _Rock.rgb * (0.4 + 0.6 * Noise3(p * 1.5)) * (0.5 + up * 0.5);
                    float3 fireLight = _Fire.rgb * (0.12 * (1.0 - up) + 0.05) * (0.5 + depth01);
                    col = rock + fireLight + FireAt(p.xz, k, across);
                    if (k >= 9.0)
                    {
                        // Cocytus: the frozen lake at the bottom of hell
                        float cracks = smoothstep(0.03, 0.0, abs(Noise3(float3(p.xz * 1.5, 0.0)) - 0.5));
                        col = _Ice.rgb * (0.25 + 0.35 * Fbm3(float3(p.xz * 0.8, 1.0))) + _Ice.rgb * cracks * 0.8;
                    }
                    col = lerp(col, float3(0.25, 0.04, 0.01), 1.0 - exp(-t * 0.012));
                }
                col += glow;

                // ----- embers rising -----
                [unroll] for (int l = 0; l < 2; l++)
                {
                    float3 g = rdView * (30.0 + l * 22.0) + float3(sin(AL_TIME * 0.4 + l), -AL_TIME * (0.9 + l * 0.4), 0.0);
                    float3 c = floor(g);
                    float h = Hash13(c + l * 7.0);
                    float3 o = float3(Hash13(c + 1.3), Hash13(c + 2.9), Hash13(c + 4.4)) - 0.5;
                    float d = length(frac(g) - 0.5 - o * 0.5);
                    col += Blackbody(0.6 + h * 0.4) * step(0.93, h) * exp(-d * d * 200.0) * (0.6 + 0.4 * sin(AL_TIME * 8.0 + h * 40.0));
                }

                col += PulseRing(rdView, float3(0, 0, 1)) * _Fire.rgb * 0.4;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
