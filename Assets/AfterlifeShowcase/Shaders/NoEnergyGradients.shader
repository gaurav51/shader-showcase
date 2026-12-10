// Realm XXI: no energy gradients. Work needs a difference: heat flowing from hot to cold. The sky
// is a thermal camera image: a hot dying star on the left, the cold void on the right, drawn with
// a heat colour map and isotherm contour lines. Between them a great wheel turns, driven by a
// stream of energy flowing from hot to cold, a heat engine. On the realm's own 44 s clock the
// temperature difference decays exponentially: the isotherms spread apart and vanish, the star
// cools to the temperature of everything else, the stream slows and fades, and the wheel's spin
// (whose angle is the exact integral of a speed proportional to the difference) winds down and
// stops. A "useful work" meter drains to nothing. Nothing can happen any more.
Shader "Afterlife/No Energy Gradients"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _RealmAge ("Realm Age (set by AfterlifeRig)", Float) = 0
        _Loop ("Seconds Per Cycle", Float) = 44
        _Decay ("Gradient Decay Time (s)", Float) = 8
        _Spin ("Wheel Speed At Start", Float) = 2.2
        [HDR] _Work ("Work Glow", Color) = (2.6, 1.8, 0.8, 1)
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
                float _Decay;
                float _Spin;
                half4 _Work;
            CBUFFER_END

            static const float3 Wheel = float3(0.0, -0.6, 9.0);
            static const float3 StarPos = float3(-15.0, 3.5, 20.0);
            static const float3 ColdPos = float3(15.0, 2.5, 18.0);
            static const float Tamb = 0.32;

            static float s_Angle;

            float3 HeatMap(float t)
            {
                t = saturate(t);
                float3 a = float3(0.0, 0.0, 0.02), b = float3(0.3, 0.05, 0.45), c = float3(0.85, 0.15, 0.25), d = float3(1.0, 0.6, 0.1), e = float3(1.0, 1.0, 0.85);
                if (t < 0.25) return lerp(a, b, t * 4.0);
                if (t < 0.5) return lerp(b, c, t * 4.0 - 1.0);
                if (t < 0.75) return lerp(c, d, t * 4.0 - 2.0);
                return lerp(d, e, t * 4.0 - 3.0);
            }

            float Box(float3 p, float3 b)
            {
                float3 q = abs(p) - b;
                return length(max(q, 0.0)) + min(max(q.x, max(q.y, q.z)), 0.0);
            }

            float Map(float3 p)
            {
                float3 q = p - Wheel;
                q.xy = mul(Rot2(s_Angle), q.xy);
                float r = length(q.xy);
                float rim = length(float2(r - 2.4, q.z)) - 0.09;
                float rim2 = length(float2(r - 1.1, q.z)) - 0.05;
                float hub = length(q) - 0.38;
                float axle = max(length(q.xy) - 0.12, abs(q.z) - 1.2);
                // ten paddles via polar repetition
                const float n = 10.0;
                float a = atan2(q.y, q.x);
                float sector = TAU / n;
                float ai = floor(a / sector + 0.5) * sector;
                float2 lp = mul(Rot2(-ai), q.xy);
                float paddle = Box(float3(lp.x - 1.75, lp.y, q.z), float3(0.75, 0.04, 0.45));
                float spoke = Box(float3(lp.x - 1.2, lp.y, q.z), float3(1.1, 0.03, 0.03));
                return min(min(min(rim, rim2), min(hub, axle)), min(paddle, spoke));
            }

            float3 Normal(float3 p)
            {
                const float2 k = float2(1, -1);
                const float e = 0.002;
                return normalize(k.xyy * Map(p + k.xyy * e) + k.yyx * Map(p + k.yyx * e) +
                                 k.yxy * Map(p + k.yxy * e) + k.xxx * Map(p + k.xxx * e));
            }

            float PointGlow(float3 rd, float3 q, float k)
            {
                float along = dot(rd, q);
                if (along <= 0.0) return 0.0;
                return exp(-length(cross(rd, q)) / length(q) * k);
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float age = fmod(max(_RealmAge, 0.0), _Loop);
                float dT = exp(-age / _Decay);                          // the temperature difference
                // wheel angle = integral of a speed proportional to dT
                s_Angle = -_Spin * _Decay * (1.0 - dT) - AL_PULSE * 0.2 * dT;

                // ----- thermal sky -----
                float3 sDir = normalize(StarPos), cDir = normalize(ColdPos);
                float aS = acos(clamp(dot(rd, sDir), -1.0, 1.0));
                float aC = acos(clamp(dot(rd, cDir), -1.0, 1.0));
                float T = Tamb + dT * (0.75 * exp(-aS * 2.2) + 0.25 * exp(-aS * 8.0) - 0.3 * exp(-aC * 1.6))
                        + dT * (Fbm3(rd * 3.0 + AL_TIME * 0.02) - 0.5) * 0.12;
                float3 col = HeatMap(T) * 0.55;
                float iso = abs(frac(T * 14.0 + 0.5) - 0.5);
                col += float3(0.8, 0.8, 0.9) * smoothstep(0.06, 0.0, iso) * saturate(dT * 4.0) * 0.18;

                // the star: as hot as it is different, until it is the same as everything
                float starT = Tamb + dT * 0.68;
                col += HeatMap(starT + 0.05) * (exp(-aS * 60.0) * 2.0 + exp(-aS * 10.0) * 0.3) * (0.15 + 0.85 * dT);

                // ----- the heat engine -----
                float t = 0.5;
                bool hit = false;
                [loop] for (int s = 0; s < 90; s++)
                {
                    float d = Map(rd * t);
                    if (d < 0.0008 * t) { hit = true; break; }
                    t += d;
                    if (t > 20.0) break;
                }
                if (hit)
                {
                    float3 p = rd * t;
                    float3 n = Normal(p);
                    float3 toStar = normalize(StarPos - p);
                    float diff = saturate(dot(n, toStar));
                    float fres = pow(1.0 - saturate(dot(n, -rd)), 3.0);
                    float3 warm = HeatMap(starT + 0.1);
                    float3 metal = float3(0.55, 0.55, 0.6);
                    col = metal * (0.12 + diff * warm * 0.9 * (0.3 + 0.7 * dT)) + fres * HeatMap(Tamb + 0.1) * 0.3;
                    // edges glow with the work being done
                    col += _Work.rgb * fres * dT * 0.8;
                }

                // ----- the energy stream: hot to cold, over the top of the wheel -----
                float3 top = Wheel + float3(0.0, 2.9, 0.0);
                float flowPhase = 0.9 * _Decay * (1.0 - dT);            // distance travelled ~ integral of dT
                float3 stream = 0;
                [loop] for (int k = 0; k < 40; k++)
                {
                    float u = frac(k / 40.0 + flowPhase * 0.25 + Hash12(float2(k, 3.0)) * 0.02);
                    float3 q = lerp(lerp(StarPos * 0.55, top, u), lerp(top, ColdPos * 0.55, u), u);
                    q += float3(0, sin(k * 2.3) * 0.25, cos(k * 1.7) * 0.25);
                    float3 c = HeatMap(lerp(0.95, 0.35, u));             // energy degrades as it works
                    stream += c * PointGlow(rd, q, 220.0);
                }
                col += stream * 2.5 * dT;

                // ----- the useful-work meter -----
                float az = atan2(rd.x, rd.z), el = asin(clamp(rd.y, -1.0, 1.0));
                if (abs(az) < 0.5 && abs(el + 0.42) < 0.005)
                    col = lerp(col, (az + 0.5) < dT ? _Work.rgb : float3(0.05, 0.05, 0.06), 0.85);

                col += PulseRing(rd, float3(0, 0, 1)) * HeatMap(Tamb + 0.2) * 0.4;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
