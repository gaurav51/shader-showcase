// Bardo V: the mirror of karma. In the Bardo of becoming (sidpa bardo) the text describes the
// judgement: every deed is shown in the mirror of karma and counted out as white pebbles for the
// good and black pebbles for the bad, though the teaching adds that the judge, the mirror and the
// terror are all one's own mind. A great round mirror hangs in a storm, framed by a silver rim and
// a border of dark flame. Its surface is an endless reflection, mirror inside mirror (a droste
// tunnel in log-polar space), each ring holding a drifting memory in warm or dark tones, falling
// toward a white point at the centre. Around it two spirals of pebbles turn in opposite directions,
// white one way and black the other, being counted.
Shader "Bardo/Mirror of Karma"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Radius ("Mirror Radius", Float) = 0.3
        _Zoom ("Reflection Fall Speed", Float) = 0.22
        _Storm ("Storm", Color) = (0.07, 0.08, 0.12, 1)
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
                float _Radius;
                float _Zoom;
                half4 _Storm;
            CBUFFER_END

            // one spiral of pebbles; dir = +1 or -1; returns shade and coverage
            float2 Pebbles(float la, float phi, float dir, float seed)
            {
                float2 g = float2(phi / TAU * 44.0 + la * 14.0 * dir + AL_TIME * 0.35 * dir, la * 22.0 - AL_TIME * 0.5);
                float2 cell = floor(g);
                float h = Hash12(cell + seed);
                if (h < 0.55) return 0;
                float2 o = float2(Hash12(cell + seed + 3.1), Hash12(cell + seed + 7.3)) - 0.5;
                float2 d = frac(g) - 0.5 - o * 0.4;
                d = mul(Rot2(h * 6.28), d);
                float e = length(d / float2(0.26, 0.18));
                float cover = smoothstep(1.0, 0.85, e);
                float shade = 0.55 + 0.45 * saturate(-d.y * 4.0 + 0.3) + 0.6 * exp(-dot(d - float2(-0.06, 0.05), d - float2(-0.06, 0.05)) * 600.0);
                return float2(shade, cover);
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float3 fwd = normalize(float3(0.0, 0.06, 1.0));
                float a = acos(clamp(dot(rd, fwd), -1.0, 1.0));
                float3 ax = normalize(cross(float3(0, 1, 0), fwd));
                float3 ay = cross(fwd, ax);
                float phi = atan2(dot(rd, ay), dot(rd, ax));

                // the storm
                float3 sp = rd * 1.6 + float3(AL_TIME * 0.04, 0.0, AL_TIME * 0.02);
                float cloud = Fbm3(sp + Fbm3(sp * 2.0) * 0.8);
                float3 col = _Storm.rgb * (0.8 + cloud * 1.6);
                col += float3(0.3, 0.32, 0.45) * pow(saturate(cloud), 6.0) * 0.6;

                float R = _Radius * (1.0 + AL_PULSE * 0.05);
                float x = a / R;

                if (x < 1.0)
                {
                    // the endless reflection
                    float depth = -log(max(x, 1e-4)) + AL_TIME * _Zoom * (1.0 + AL_TRIP);
                    float rings = depth * 3.2;
                    float n = floor(rings);
                    float fr = frac(rings);
                    float rim = exp(-fr * 30.0) + exp(-(1.0 - fr) * 50.0) * 0.5;
                    float h = Hash12(float2(n, 1.3));
                    float3 memWarm = Palette(h, float3(0.6, 0.45, 0.3), float3(0.35, 0.25, 0.2), float3(1, 1, 1), float3(0.0, 0.1, 0.2));
                    float3 memDark = float3(0.12, 0.1, 0.16);
                    float3 mem = h > 0.35 ? memWarm : memDark;
                    float scene = Fbm3(float3(cos(phi) * 2.0, sin(phi) * 2.0, fr * 1.5 + n * 3.7) + float3(0.0, AL_TIME * 0.05, 0.0));
                    float3 surf = mem * (0.3 + 0.9 * smoothstep(0.35, 0.8, scene));
                    surf *= 0.55 + 0.45 * fr;                                     // each reflection a little darker at its far edge
                    surf = lerp(surf, float3(0.85, 0.88, 0.95), rim * 0.9);
                    surf *= 0.75 + 0.25 * x;
                    surf += float3(1.0, 1.0, 1.0) * exp(-x * 18.0) * 1.2;           // the white point at the centre
                    // a sheen across the glass
                    surf += float3(0.6, 0.65, 0.8) * pow(saturate(1.0 - abs(dot(rd.xy, float2(0.7, 0.7)) - 0.05) * 6.0), 8.0) * 0.12;
                    col = surf;
                }
                else if (x < 1.12)
                {
                    // silver rim, engraved
                    float u = (x - 1.0) / 0.12;
                    float engr = 0.75 + 0.25 * sin(phi * 72.0) * sin(u * 3.14159);
                    col = lerp(float3(0.85, 0.85, 0.9), float3(0.4, 0.42, 0.5), u) * engr;
                    col *= 0.7 + 0.3 * saturate(dot(float2(cos(phi), sin(phi)), float2(-0.5, 0.8)) + 0.5);
                }
                else
                {
                    // dark flame border
                    float r2 = x - 1.12;
                    float fl = Fbm3(float3(phi * 5.0, r2 * 12.0 - AL_TIME * 1.2, 0.0));
                    float flame = saturate(fl * 1.5 - r2 * 4.5);
                    col += lerp(float3(0.25, 0.02, 0.02), float3(1.6, 0.45, 0.08), flame) * flame;

                    // the pebbles being counted
                    if (x > 1.5)
                    {
                        float la = log(a);
                        float2 w = Pebbles(la, phi, 1.0, 0.0);
                        float2 b = Pebbles(la, phi, -1.0, 50.0);
                        float far = smoothstep(1.5, 2.0, x) * smoothstep(3.3, 2.2, a);
                        col = lerp(col, float3(0.95, 0.93, 0.88) * w.x * 0.7, w.y * far);
                        col = lerp(col, float3(0.012, 0.012, 0.015) + float3(0.45, 0.45, 0.55) * saturate(b.x - 1.0), b.y * far * (1.0 - w.y));
                    }
                }

                col += PulseRing(rd, fwd) * float3(1.0, 1.0, 1.2) * 0.4;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
