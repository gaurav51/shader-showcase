// AI realm II: the loss landscape, rolling downhill forever. A loss surface (a bowl, ripples and a
// few wells) drawn like a plot: coloured by height from deep violet to yellow, with contour lines
// and a grid. A glowing ball really performs gradient descent with momentum on it: every pixel
// re-runs the same 60 optimiser steps from a hashed starting point and draws the trail, so you
// watch it overshoot, oscillate and settle into a minimum, then a new run starts elsewhere. The
// training loss curve falls across the sky above. The view slowly orbits the landscape.
Shader "AIAfterlife/Loss Landscape"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _RunSeconds ("Seconds Per Run", Float) = 14
        _LearningRate ("Learning Rate", Float) = 0.05
        _Momentum ("Momentum", Float) = 0.8
        [HDR] _Ball ("Ball", Color) = (3.0, 1.6, 0.6, 1)
        [HDR] _Curve ("Loss Curve", Color) = (0.6, 2.2, 2.6, 1)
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
                float _RunSeconds;
                float _LearningRate;
                float _Momentum;
                half4 _Ball;
                half4 _Curve;
            CBUFFER_END

            float Loss(float2 p)
            {
                float bowl = dot(p, p) * 0.02;
                float ripples = 0.45 * sin(p.x * 0.9) * cos(p.y * 0.8) + 0.22 * sin(p.x * 1.7 + p.y * 1.3);
                float wells = -1.5 * exp(-dot(p - float2(2.2, -1.6), p - float2(2.2, -1.6)) * 0.35)
                              - 1.1 * exp(-dot(p - float2(-2.6, 2.0), p - float2(-2.6, 2.0)) * 0.5)
                              - 0.8 * exp(-dot(p - float2(-1.0, -3.2), p - float2(-1.0, -3.2)) * 0.8);
                return bowl + ripples + wells;
            }

            float2 Grad(float2 p)
            {
                const float e = 0.01;
                return float2(Loss(p + float2(e, 0)) - Loss(p - float2(e, 0)),
                              Loss(p + float2(0, e)) - Loss(p - float2(0, e))) / (2.0 * e);
            }

            float3 Viridis(float t)
            {
                t = saturate(t);
                float3 a = float3(0.27, 0.0, 0.33), b = float3(0.13, 0.57, 0.55), c = float3(0.99, 0.9, 0.14);
                return t < 0.5 ? lerp(a, b, t * 2.0) : lerp(b, c, t * 2.0 - 1.0);
            }

            float PointGlow(float3 ro, float3 rd, float3 q, float k)
            {
                float3 v = q - ro;
                if (dot(v, rd) <= 0.0) return 0.0;
                float d = length(cross(rd, v)) / max(length(v), 1e-3);   // angular distance
                return exp(-d * k);
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float yaw = AL_TIME * 0.04;
                rd.yz = mul(Rot2(0.42), rd.yz);          // look down onto the landscape
                rd.xz = mul(Rot2(yaw), rd.xz);
                float3 ro = float3(0.0, 5.2, -10.5);
                ro.xz = mul(Rot2(yaw), ro.xz);

                // ----- sky: dark plot paper, faint grid, the falling loss curve -----
                float3 col = float3(0.015, 0.02, 0.05) + float3(0.02, 0.0, 0.04) * saturate(rd.y);
                float az = atan2(rd.x, rd.z);
                float el = rd.y;
                float2 g2 = float2(az * 12.0 / PI, el * 18.0);
                float2 gl = abs(frac(g2) - 0.5);
                col += float3(0.05, 0.08, 0.14) * exp(-min(gl.x, gl.y) * 60.0) * saturate(el * 4.0);
                float u = az / PI;                                   // -1..1 around the sky
                float epoch = (u + 1.0) * 0.5;
                float noise = (Hash12(float2(floor(epoch * 300.0), 1.0)) - 0.5) * 0.03 * exp(-epoch * 2.0);
                float curveY = 0.12 + 0.38 * exp(-epoch * 4.0) + noise + 0.02 * sin(epoch * 40.0) * exp(-epoch * 3.0);
                float cd = abs(el - curveY);
                col += _Curve.rgb * (exp(-cd * 500.0) * 0.8 + exp(-cd * 40.0) * 0.08) * smoothstep(0.0, 0.05, el);
                col += Stars(rd, 140.0) * 0.4;

                // ----- landscape -----
                float t = 0.1;
                bool hit = false;
                [loop] for (int s = 0; s < 120; s++)
                {
                    float3 p = ro + rd * t;
                    float dy = p.y - Loss(p.xz);
                    if (dy < 0.002 * t) { hit = true; break; }
                    t += dy * 0.45;
                    if (t > 60.0) break;
                }
                float tHit = hit ? t : 1e5;
                if (hit)
                {
                    float3 p = ro + rd * t;
                    float e = 0.02;
                    float3 n = normalize(float3(Loss(p.xz - float2(e, 0)) - Loss(p.xz + float2(e, 0)), 2.0 * e,
                                                Loss(p.xz - float2(0, e)) - Loss(p.xz + float2(0, e))));
                    float h = p.y;
                    float3 base = Viridis((h + 1.8) / 4.6);
                    float diff = 0.35 + 0.65 * saturate(dot(n, normalize(float3(0.4, 1.0, -0.3))));
                    // line widths grow with distance (no derivatives: we are inside a branch)
                    float w = 0.015 + t * 0.0025;
                    float contour = smoothstep(w * 3.0, 0.0, abs(frac(h * 4.0 + 0.5) - 0.5));
                    float2 gp = abs(frac(p.xz * 2.0 + 0.5) - 0.5);
                    float grid = smoothstep(w * 2.0, 0.0, min(gp.x, gp.y));
                    col = base * diff * 0.75 + base * contour * 0.9 + float3(0.8, 0.85, 1.0) * grid * 0.12;
                    col = lerp(col, float3(0.015, 0.02, 0.05), smoothstep(14.0, 22.0, length(p.xz)));
                }

                // ----- gradient descent with momentum -----
                float run = floor(AL_TIME / _RunSeconds);
                float progress = frac(AL_TIME / _RunSeconds);
                float shown = min(progress * 75.0, 60.0);
                float2 x = (float2(Hash12(float2(run, 3.1)), Hash12(float2(run, 7.9))) - 0.5) * 11.0;
                float2 v = 0;
                float3 trail = 0;
                float3 head = float3(x.x, Loss(x), x.y);
                [loop] for (int k = 0; k < 60; k++)
                {
                    if (k > shown) break;
                    float3 q = float3(x.x, Loss(x) + 0.12, x.y);
                    float age = shown - k;
                    float occl = distance(q, ro) < tHit + 0.3 ? 1.0 : 0.25;
                    trail += lerp(_Ball.rgb, _Curve.rgb, saturate(age / 40.0)) * PointGlow(ro, rd, q, 260.0) * exp(-age * 0.04) * occl;
                    head = q;
                    v = _Momentum * v - _LearningRate * Grad(x);
                    x += v;
                }
                col += trail * 0.9;
                float occlH = distance(head, ro) < tHit + 0.3 ? 1.0 : 0.3;
                col += _Ball.rgb * (PointGlow(ro, rd, head, 110.0) * 2.2 + PointGlow(ro, rd, head, 25.0) * 0.35) * occlH * (1.0 + AL_PULSE);

                col += PulseRing(normalize(i.viewDirWS), float3(0, 0, 1)) * _Curve.rgb * 0.4;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
