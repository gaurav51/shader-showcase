// Cinema VI: the light corridor. A slit-scan style rush: you hurtle between two infinite planes, a
// floor and a ceiling, covered in fractal light: a 2D kaleidoscopic IFS (fold, rotate, scale)
// whose pattern and palette change every few hundred metres, so the corridor runs through
// "chapters" of colour. Each plane is sampled several times along the direction of travel and
// averaged, which smears the patterns into streaks of speed; far away everything converges on a
// blazing vanishing point, and light bars flash past.
Shader "InfiniteCinema/Light Corridor"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Speed ("Speed", Float) = 26
        _Gap ("Half Height", Float) = 1.2
        _Streak ("Streak Length", Float) = 1.6
        [HDR] _Core ("Vanishing Point", Color) = (3.0, 2.6, 2.2, 1)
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
                float _Gap;
                float _Streak;
                half4 _Core;
            CBUFFER_END

            float3 Pattern(float2 uv, float chapter)
            {
                float h = Hash12(float2(chapter, 1.0));
                // tile the plane into repeating cells so the folds always work near the origin
                float2 cell = float2(3.0 + h * 2.0, 6.0 + h * 4.0);
                float2 p = (frac(uv / cell) - 0.5) * float2(3.2, 3.2);
                float acc = 0;
                float trap = 1e5;
                [unroll] for (int k = 0; k < 6; k++)
                {
                    p = abs(p) - (0.45 + h * 0.25);
                    p = mul(Rot2(0.6 + h * 2.0 + k * 0.3), p);
                    p *= 1.25;
                    trap = min(trap, abs(p.x * p.y));
                    acc += exp(-abs(p.y) * 6.0);
                }
                float3 pal = Palette(acc * 0.12 + chapter * 0.21, float3(0.55, 0.45, 0.55), float3(0.45, 0.45, 0.45), float3(1, 1, 1),
                                     float3(Hash12(float2(chapter, 2.0)), Hash12(float2(chapter, 3.0)), Hash12(float2(chapter, 4.0))));
                return pal * pal * (acc * 0.09 + exp(-trap * 25.0) * 0.55);
            }

            float3 Plane(float3 rd, float side, float travel)
            {
                float t = (side * _Gap) / rd.y;
                float3 p = rd * t;
                float2 uv = float2(p.x, p.z + travel);
                float3 c = 0;
                // motion streaks: average along the direction of travel
                [unroll] for (int k = 0; k < 6; k++)
                {
                    float2 q = uv - float2(0.0, k * _Streak / 6.0);
                    float chapter = floor(q.y / 60.0) + side * 17.0;
                    float edge = smoothstep(0.0, 3.0, frac(q.y / 60.0) * 60.0);   // a hard cut between chapters
                    c += Pattern(q, chapter) * edge;
                }
                c /= 6.0;
                // light bars sweeping past
                float bar = pow(saturate(0.5 + 0.5 * sin(uv.y * 0.35)), 120.0);
                c += _Core.rgb * bar * 0.12;
                // fade into the distance, toward the vanishing point
                return c * exp(-t * 0.02) * (1.0 + AL_TRIP * 0.5);
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float travel = AL_TIME * _Speed * (1.0 + AL_TRIP * 0.8);
                float3 col = 0;
                if (abs(rd.y) > 1e-4) col = Plane(rd, sign(rd.y), travel);

                // the vanishing point
                float a = acos(clamp(rd.z, -1.0, 1.0));
                float slit = exp(-abs(rd.y) * 60.0) * smoothstep(0.0, 0.6, rd.z);
                col += _Core.rgb * (exp(-a * 25.0) * 1.5 + exp(-a * 5.0) * 0.2 + slit * 0.4);
                col += Spectrum(AL_TIME * 0.1) * slit * 0.2;

                col += PulseRing(rd, float3(0, 0, 1)) * _Core.rgb * 0.5;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
