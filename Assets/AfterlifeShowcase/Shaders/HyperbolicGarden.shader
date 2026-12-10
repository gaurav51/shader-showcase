// Realm VIII: the hyperbolic garden. The sky is mapped onto a Poincare disk (the hemisphere behind
// you onto its mirror image) and tiled with heptagons, three meeting at every corner, a pattern
// that can only exist in hyperbolic space. Each point is folded back into the central tile:
// mirror into a wedge, invert in the edge circle, repeat. The number of inversions says how far
// out its tile is. A drifting Mobius transformation keeps the whole mosaic flowing.
Shader "Afterlife/Hyperbolic Garden"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _P ("Polygon Sides (p)", Float) = 7
        _Q ("Polygons per Vertex (q)", Float) = 3
        _Drift ("Mobius Drift", Range(0, 0.9)) = 0.55
        [HDR] _LineColor ("Line Colour", Color) = (2.6, 2.0, 1.2, 1)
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
                float _P;
                float _Q;
                float _Drift;
                half4 _LineColor;
            CBUFFER_END

            float2 CMul(float2 a, float2 b) { return float2(a.x * b.x - a.y * b.y, a.x * b.y + a.y * b.x); }
            float2 CDiv(float2 a, float2 b) { return float2(a.x * b.x + a.y * b.y, a.y * b.x - a.x * b.y) / dot(b, b); }
            float2 CConj(float2 a) { return float2(a.x, -a.y); }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                // Stereographic projection: the front hemisphere fills the unit disk; the back one is
                // folded inside it by inversion so the mosaic wraps the whole sky.
                float2 z = rd.xy / max(1.0 + rd.z, 1e-4) * 2.1;
                bool back = dot(z, z) > 1.0;
                if (back) z = z / dot(z, z);
                float rim = dot(z, z);

                // Flowing Mobius transformation of the disk: z -> (z - a) / (1 - conj(a) z), then a spin.
                float2 a = _Drift * float2(cos(AL_TIME * 0.07), sin(AL_TIME * 0.05)) * (0.7 + 0.3 * sin(AL_TIME * 0.11));
                a *= 1.0 + AL_PULSE * 0.25;
                z = CDiv(z - a, float2(1, 0) - CMul(CConj(a), z));
                z = mul(Rot2(AL_TIME * 0.04), z);

                // Fundamental tile: wedge of angle pi/p, closed by a circle orthogonal to the rim.
                float pa = PI / _P, qa = PI / _Q;
                float cq = cos(qa), sp = sin(pa);
                float d = sqrt(cq * cq / (cq * cq - sp * sp));
                float r = sqrt(d * d - 1.0);
                float2 cc = float2(d, 0);

                int inversions = 0;
                int mirrors = 0;
                [loop] for (int n = 0; n < 40; n++)
                {
                    float ang = atan2(z.y, z.x);
                    float seg = floor(ang / (2.0 * pa));
                    ang -= seg * 2.0 * pa;
                    if (ang > pa) { ang = 2.0 * pa - ang; mirrors++; }
                    z = length(z) * float2(cos(ang), sin(ang));
                    float2 dz = z - cc;
                    float l2 = dot(dz, dz);
                    if (l2 < r * r) { z = cc + dz * (r * r / l2); inversions++; }
                    else break;
                }

                // Motif inside the central tile.
                float edge = length(z - cc) - r;          // distance to the tile's edge
                float spoke = abs(z.y);                    // distance to the mirror line
                float centre = length(z);
                float scale = 1.0 - rim;                  // hyperbolic shrink toward the rim
                float lw = fwidth(edge) * 1.5 + 0.004;
                float lines = smoothstep(lw * 2.0, 0.0, edge) + 0.18 * smoothstep(lw * 2.0, 0.0, spoke) * smoothstep(0.02, 0.2, centre);

                float hue = inversions * 0.11 + (mirrors & 1) * 0.04 + AL_TIME * 0.03 * (1.0 + AL_TRIP * 2.0) + (back ? 0.5 : 0.0);
                float3 tile = Palette(hue, float3(0.45, 0.35, 0.5), float3(0.45, 0.4, 0.4), float3(1, 1, 1), float3(0.0, 0.25, 0.55));
                float petals = 0.5 + 0.5 * cos(atan2(z.y, z.x) * _P * 2.0) ;
                float bloom = smoothstep(0.32, 0.0, centre - petals * 0.08);
                float3 col = tile * (0.35 + 0.65 * smoothstep(0.0, 0.25, -edge));
                col += Spectrum(hue + 0.3) * bloom * 0.9;
                col += float3(1.4, 1.2, 1.6) * exp(-centre * 30.0) * 1.5;
                col = lerp(col, _LineColor.rgb, saturate(lines));
                // fade the infinitely fine rim into light
                col = lerp(col, float3(0.9, 0.8, 1.1), smoothstep(0.97, 1.0, rim));
                col *= 0.85 + 0.15 * sin(AL_TIME * 1.5 - inversions * 0.9);
                col += PulseRing(rd, float3(0, 0, 1)) * 0.6;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
