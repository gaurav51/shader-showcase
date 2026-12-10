// Realm VII: the pearly gates. A giant Sierpinski tetrahedron (a KIFS of three plane folds and a
// scale, with a slow twist per iteration) floats above a sea of clouds made of three parallax fbm
// layers. The sun behind it throws rays around its silhouette, halo rings orbit it and a beam of
// light rises from the clouds to its base.
Shader "Afterlife/Pearly Gates"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Distance ("Distance", Float) = 9
        _Size ("Size", Float) = 3.2
        [HDR] _Sun ("Sun", Color) = (3.2, 2.6, 1.9, 1)
        [HDR] _Pearl ("Pearl", Color) = (1.0, 0.95, 1.0, 1)
        [HDR] _EdgeGlow ("Edge Glow", Color) = (2.4, 1.7, 0.8, 1)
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
                float _Distance;
                float _Size;
                half4 _Sun;
                half4 _Pearl;
                half4 _EdgeGlow;
            CBUFFER_END

            static float3x3 s_Rot;

            float Sierpinski(float3 p, out float trap)
            {
                trap = 1e5;
                float twist = 0.08 * sin(AL_TIME * 0.13) + AL_TRIP * 0.12 + AL_PULSE * 0.1;
                float2x2 tw = Rot2(twist);
                int n = 0;
                [loop] for (n = 0; n < 9; n++)
                {
                    if (p.x + p.y < 0.0) p.xy = -p.yx;
                    if (p.x + p.z < 0.0) p.xz = -p.zx;
                    if (p.y + p.z < 0.0) p.zy = -p.yz;
                    p.xz = mul(tw, p.xz);
                    p = p * 2.0 - 1.0;
                    trap = min(trap, dot(p, p));
                }
                return (length(p) - 1.2) * pow(2.0, -(float)n);
            }

            float Map(float3 p, out float trap)
            {
                float3 c = float3(0, 0.6, _Distance);
                float3 q = mul(s_Rot, p - c) / _Size;
                return Sierpinski(q, trap) * _Size;
            }

            float3 Normal(float3 p, float e)
            {
                float t;
                const float2 k = float2(1, -1);
                return normalize(k.xyy * Map(p + k.xyy * e, t) + k.yyx * Map(p + k.yyx * e, t) +
                                 k.yxy * Map(p + k.yxy * e, t) + k.xxx * Map(p + k.xxx * e, t));
            }

            float3 Sky(float3 rd, float3 sunDir)
            {
                float c = saturate(dot(rd, sunDir));
                float3 col = lerp(float3(0.95, 0.62, 0.55), float3(0.35, 0.45, 0.85), saturate(rd.y * 1.6 + 0.15));
                col *= 0.42;
                col += _Sun.rgb * (pow(c, 900.0) * 6.0 + pow(c, 40.0) * 0.6 + pow(c, 5.0) * 0.12);
                return col;
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                {
                    float2x2 ry = Rot2(AL_TIME * 0.06);
                    float2x2 rx = Rot2(0.62 + PI);
                    float3x3 yaw = float3x3(ry[0][0], 0, ry[0][1], 0, 1, 0, ry[1][0], 0, ry[1][1]);
                    float3x3 tilt = float3x3(1, 0, 0, 0, rx[0][0], rx[0][1], 0, rx[1][0], rx[1][1]);
                    // stand the tetrahedron on a vertex so it reads as a spire
                    s_Rot = mul(yaw, tilt);
                }
                float3 sunDir = normalize(float3(0.45, 0.75, 1.0));
                float3 col = Sky(rd, sunDir);

                // God rays around the gate.
                float ang = atan2(rd.y - 0.06, rd.x);
                float gateC = saturate(dot(rd, normalize(float3(0, 0.6, _Distance))));
                float rays = pow(saturate(0.5 + 0.5 * sin(ang * 31.0 + AL_TIME * 0.2) * sin(ang * 13.0 - AL_TIME * 0.15)), 5.0);
                col += _Sun.rgb * rays * pow(gateC, 30.0) * 0.5;

                // Halo rings: tilted circles around the gate, hit analytically as planes.
                float3 c = float3(0, 0.6, _Distance);
                [unroll] for (int k = 0; k < 3; k++)
                {
                    float a = AL_TIME * (0.15 + k * 0.07) + k * 2.1;
                    float3 n = normalize(float3(sin(a) * 0.5, 1.0, cos(a) * 0.5 + k * 0.4 - 0.4));
                    float t = dot(c, n) / dot(rd, n);
                    if (t > 0.0)
                    {
                        float rr = length(rd * t - c);
                        float R = (1.9 + k * 0.7) * _Size * 0.55;
                        col += _EdgeGlow.rgb * exp(-pow((rr - R) * 6.0, 2.0)) * 0.5;
                    }
                }

                // Cloud sea: three parallax layers below the horizon.
                if (rd.y < -0.005)
                {
                    float3 clouds = 0;
                    float alpha = 0;
                    [unroll] for (int l = 0; l < 3; l++)
                    {
                        float y = -1.8 - l * 0.55;
                        float t = y / rd.y;
                        float3 p = rd * t;
                        float2 uv = p.xz * 0.22 + float2(0.0, AL_TIME * 0.03 * (1 + l * 0.3)) + l * 3.7;
                        float dens = smoothstep(0.38, 0.75, Fbm3(float3(uv, AL_TIME * 0.01 + l)));
                        float lit = 0.6 + 0.6 * Fbm3(float3(uv * 2.0 + 1.3, l));
                        float3 cc = lerp(float3(0.6, 0.42, 0.55), float3(1.0, 0.85, 0.8), lit) * (0.75 - l * 0.12);
                        cc += _Sun.rgb * pow(saturate(dot(rd, sunDir) + 0.1), 6.0) * 0.25;
                        float fogT = 1.0 - exp(-t * 0.02);
                        cc = lerp(cc, col, fogT);
                        float a2 = dens * (1.0 - alpha);
                        clouds += cc * a2;
                        alpha += a2;
                    }
                    float3 below = lerp(float3(0.55, 0.4, 0.55), col, saturate(-rd.y * -8.0 + 1.0));
                    col = clouds + below * (1.0 - alpha) * 0.6 + col * (1.0 - alpha) * 0.4;
                }

                // Beam of light rising from the clouds to the gate.
                float beamD = abs(rd.x) * c.z / max(length(rd.xz), 1e-3);
                float beamY = rd.y * c.z / max(rd.z, 1e-3);
                col += _Sun.rgb * exp(-beamD * 4.0) * smoothstep(-2.2, -1.6, beamY) * smoothstep(0.5, -0.8, beamY) * 0.5 * (rd.z > 0.0);

                // March the gate.
                float tNear = max(c.z - _Size * 2.6, 0.1);
                float t = tNear, trap = 0, minD = 1e5;
                bool hit = false;
                int steps = 0;
                [loop] for (steps = 0; steps < 110; steps++)
                {
                    float d = Map(rd * t, trap);
                    minD = min(minD, d);
                    if (d < 0.0006 * t) { hit = true; break; }
                    t += d * 0.9;
                    if (t > c.z + _Size * 3.0) break;
                }
                if (hit)
                {
                    float3 p = rd * t;
                    float3 n = Normal(p, 0.0008 * t);
                    float tr;
                    Map(p, tr);
                    float ao = saturate(1.0 - steps / 110.0);
                    float3 L = normalize(float3(-0.4, 0.8, -0.5));
                    float diff = saturate(dot(n, L));
                    float fres = pow(1.0 - saturate(dot(n, -rd)), 3.0);
                    float3 irid = Spectrum(fres * 0.8 + tr * 0.05 + AL_TIME * 0.03);
                    float3 alb = lerp(_Pearl.rgb, irid, 0.35 + 0.3 * AL_TRIP);
                    float edges = exp(-tr * 0.6) * (0.6 + 0.4 * sin(AL_TIME * 2.0 + p.y * 3.0));
                    col = alb * (0.12 + diff * 0.8) * ao + fres * _Sun.rgb * 0.25 + _EdgeGlow.rgb * edges * (0.5 + AL_PULSE * 2.0);
                    col = lerp(col, Sky(rd, sunDir), 1.0 - exp(-t * 0.012));
                }
                else
                {
                    col += _EdgeGlow.rgb * exp(-minD * 12.0) * 0.5;
                }

                col += PulseRing(rd, normalize(c)) * _Sun.rgb * 0.4;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
