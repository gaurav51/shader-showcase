// Cinema V: infinite architecture. One room of calm pastel architecture (a slab, a staircase, a
// doorway, a column, held in a frame of beams) repeats forever in every direction, so you can see
// copies of the place you are in stretching away above, below and around you. Every so often
// gravity shifts: the whole world turns a quarter turn about a new axis and settles. Surfaces are
// coloured by which way they face, like the soft palettes of puzzle games about impossible space,
// with occlusion from the march and pastel haze swallowing the far copies.
Shader "InfiniteCinema/Infinite Architecture"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Cell ("Room Size", Float) = 12
        _ShiftEvery ("Gravity Shift Every (s)", Float) = 14
        _Up ("Facing Up", Color) = (1.0, 0.93, 0.86, 1)
        _Side ("Facing Sideways", Color) = (0.98, 0.72, 0.62, 1)
        _Front ("Facing Forward", Color) = (0.62, 0.85, 0.82, 1)
        _Haze ("Haze", Color) = (0.78, 0.78, 0.92, 1)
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
                float _Cell;
                float _ShiftEvery;
                half4 _Up;
                half4 _Side;
                half4 _Front;
                half4 _Haze;
            CBUFFER_END

            float Box(float3 p, float3 b)
            {
                float3 q = abs(p) - b;
                return length(max(q, 0.0)) + min(max(q.x, max(q.y, q.z)), 0.0);
            }

            float Room(float3 p)
            {
                float hc = _Cell * 0.5;
                float3 q = Mod3(p + hc, _Cell) - hc;
                // frame of beams along the cell edges
                float3 a = abs(q) - hc;
                float beams = min(min(length(a.xy), length(a.yz)), length(a.xz)) - 0.45;
                // a slab
                float slab = Box(q - float3(0, -2.0, 0), float3(3.0, 0.25, 3.0));
                // a staircase falling from the slab toward the next beam
                float sx = q.x - 3.0;
                float stepTop = -2.0 - floor(sx / 0.5) * 0.5;
                float stairs = max(Box(q - float3(4.5, -4.0, 0.0), float3(1.5, 2.0, 1.0)), (q.y - stepTop) * 0.7);
                // a doorway on the slab
                float door = Box(q - float3(0.0, -0.2, -2.6), float3(1.5, 1.6, 0.25));
                float hole = min(Box(q - float3(0.0, -0.6, -2.6), float3(0.8, 1.2, 1.0)), max(length(q.xy - float2(0.0, 0.6)) - 0.8, abs(q.z + 2.6) - 1.0));
                door = max(door, -hole);
                // a column from the slab to the beam below
                float col = max(length(q.xz - float2(-2.2, 2.2)) - 0.35, abs(q.y + 4.0) - 2.0);
                // a floating cube
                float cube = Box(q - float3(-2.0, 2.5 + sin(AL_TIME * 0.4) * 0.3, -1.0), float3(0.6, 0.6, 0.6));
                return min(min(min(beams, slab), min(stairs, door)), min(col, cube));
            }

            float3 Normal(float3 p, float e)
            {
                const float2 k = float2(1, -1);
                return normalize(k.xyy * Room(p + k.xyy * e) + k.yyx * Room(p + k.yyx * e) +
                                 k.yxy * Room(p + k.yxy * e) + k.xxx * Room(p + k.xxx * e));
            }

            float3x3 Gravity(float t)
            {
                // quarter turns about alternating axes, eased
                float k = t / _ShiftEvery;
                float n = floor(k);
                float e = smoothstep(0.75, 1.0, frac(k));
                float angA = (floor((n + 1.0) * 0.5) + (fmod(n, 2.0) < 0.5 ? e : 0.0)) * PI * 0.5;   // about z
                float angB = (floor(n * 0.5) + (fmod(n, 2.0) > 0.5 ? e : 0.0)) * PI * 0.5;           // about x
                float ca = cos(angA), sa = sin(angA), cb = cos(angB), sb = sin(angB);
                float3x3 rz = float3x3(ca, -sa, 0, sa, ca, 0, 0, 0, 1);
                float3x3 rx = float3x3(1, 0, 0, 0, cb, -sb, 0, sb, cb);
                return mul(rx, rz);
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rdView = normalize(i.viewDirWS);
                float3x3 g = Gravity(AL_TIME);
                float3 rd = mul(g, rdView);
                // glide along a line that misses every beam, slab and stair; gravity turns only the view
                float3 ro = float3(4.5, 2.0, AL_TIME * 1.1);

                float3 col = _Haze.rgb;
                float t = 0.02;
                bool hit = false;
                int steps = 0;
                [loop] for (steps = 0; steps < 140; steps++)
                {
                    float3 p = ro + rd * t;
                    float d = Room(p);
                    if (d < 0.0008 * t) { hit = true; break; }
                    t += d * 0.8;
                    if (t > 150.0) break;
                }
                if (hit)
                {
                    float3 p = ro + rd * t;
                    float3 n = Normal(p, 0.001 + 0.0004 * t);
                    float ao = pow(saturate(1.0 - steps / 140.0), 1.3);
                    float3 an = abs(n);
                    float3 base = an.y > max(an.x, an.z) ? _Up.rgb : (an.x > an.z ? _Side.rgb : _Front.rgb);
                    float sun = saturate(dot(n, normalize(float3(0.5, 0.8, 0.3)))) * 0.35 + 0.65;
                    col = base * sun * (0.45 + 0.55 * ao);
                    // soft edge lines where faces meet
                    col *= 1.0 - 0.15 * pow(1.0 - ao, 2.0);
                    col = lerp(col, _Haze.rgb, 1.0 - exp(-t * 0.022));
                }
                // a soft sun somewhere in the haze
                float3 sunDir = normalize(mul(g, float3(0.5, 0.8, 0.3)));
                col += float3(1.0, 0.95, 0.85) * pow(saturate(dot(rd, sunDir)), 64.0) * 0.4 * (hit ? 0.0 : 1.0);

                col += PulseRing(rdView, float3(0, 0, 1)) * _Haze.rgb * 0.5;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
