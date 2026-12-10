// Realm IX: the womb of rebirth. Living membranes made of two gyroids (a minimal surface that
// splits space into two interlocking labyrinths) at different scales, thickened into sheets that
// swell with a double heartbeat. A channel is carved along your path. The flesh is lit as if
// translucent (thickness probed along the normal), veins pulse with each beat and a warm light
// waits at the end.
Shader "Afterlife/Womb of Rebirth"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Speed ("Drift Speed", Float) = 0.7
        _Thickness ("Membrane Thickness", Float) = 0.16
        _BPM ("Heart Rate (BPM)", Float) = 62
        [HDR] _Flesh ("Flesh", Color) = (0.8, 0.16, 0.22, 1)
        [HDR] _Glow ("Inner Glow", Color) = (2.6, 0.9, 0.55, 1)
        [HDR] _Birth ("Birth Light", Color) = (3.0, 2.4, 2.0, 1)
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
                float _Thickness;
                float _BPM;
                half4 _Flesh;
                half4 _Glow;
                half4 _Birth;
            CBUFFER_END

            static float s_Beat;

            float2 Path(float z) { return float2(sin(z * 0.27) * 0.9, cos(z * 0.21) * 0.7); }

            float Beat(float t)
            {
                float ph = frac(t * _BPM / 60.0);
                return exp(-pow((ph - 0.08) * 22.0, 2.0)) + 0.6 * exp(-pow((ph - 0.28) * 22.0, 2.0));
            }

            float Map(float3 p)
            {
                float3 q = p * 1.3;
                float g1 = dot(sin(q), cos(q.zxy));
                float3 q2 = p * 3.4 + float3(0, 0, AL_TIME * 0.2);
                float g2 = dot(sin(q2), cos(q2.zxy)) / 3.4 * 1.3;
                float g = g1 + g2 * (0.55 + AL_TRIP * 0.3) + 0.12 * sin(p.z * 0.8 + AL_TIME * 0.6);
                float th = _Thickness * (1.0 + s_Beat * 0.35 + AL_PULSE * 0.4);
                float d = (abs(g) - th) / 1.3 * 0.55;
                float tunnel = 0.85 - length(p.xy - Path(p.z));
                return max(d, tunnel);
            }

            float3 Normal(float3 p, float e)
            {
                const float2 k = float2(1, -1);
                return normalize(k.xyy * Map(p + k.xyy * e) + k.yyx * Map(p + k.yyx * e) +
                                 k.yxy * Map(p + k.yxy * e) + k.xxx * Map(p + k.xxx * e));
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 view = normalize(i.viewDirWS);
                s_Beat = Beat(AL_TIME);
                float z0 = AL_TIME * _Speed;
                float3 ro = float3(Path(z0), z0);
                float3 fwd = normalize(float3(Path(z0 + 2.0) - Path(z0), 2.0));
                float3 right = normalize(cross(float3(0, 1, 0), fwd));
                float3 up = cross(fwd, right);
                float3 rd = normalize(right * view.x + up * view.y + fwd * view.z);

                float3 lightDir = normalize(float3(Path(z0 + 25.0), z0 + 25.0) - ro);
                float lc = saturate(dot(rd, lightDir));
                float3 fog = lerp(float3(0.08, 0.005, 0.02), _Birth.rgb * 0.35, pow(lc, 10.0));
                float3 col = fog + _Birth.rgb * pow(lc, 120.0) * 3.0;

                float t = 0.02, d = 1.0;
                float glowAcc = 0.0;
                bool hit = false;
                int steps = 0;
                [loop] for (steps = 0; steps < 110; steps++)
                {
                    float3 p = ro + rd * t;
                    d = Map(p);
                    glowAcc += exp(-max(d, 0.0) * 16.0);
                    if (d < 0.001 * t) { hit = true; break; }
                    t += d * 0.8;
                    if (t > 22.0) break;
                }

                if (hit)
                {
                    float3 p = ro + rd * t;
                    float3 n = Normal(p, 0.001 + 0.0005 * t);
                    float ao = saturate(1.0 - steps / 110.0);
                    float3 L = normalize(lightDir - n * 0.2);
                    float diff = saturate(dot(n, L)) * 0.7 + 0.3;
                    // translucency: how much membrane lies just behind the surface
                    float thick = saturate(-Map(p - n * 0.12) * 6.0);
                    float sss = (1.0 - thick) * (0.5 + 0.5 * s_Beat);
                    float veins = pow(saturate(1.0 - abs(Fbm3(p * 2.2) - 0.5) * 16.0), 3.0);
                    float3 flesh = lerp(_Flesh.rgb, _Flesh.rgb * float3(1.1, 0.7, 1.2), Fbm3(p * 0.7));
                    flesh = lerp(flesh, Spectrum(p.z * 0.03 + AL_TIME * 0.02), AL_TRIP * 0.35);
                    col = flesh * diff * ao * 0.55;
                    col += _Glow.rgb * sss * 0.3;
                    col += _Glow.rgb * veins * (0.15 + s_Beat * 0.9 + AL_PULSE) * ao;
                    col += pow(1.0 - saturate(dot(n, -rd)), 3.0) * float3(1.0, 0.4, 0.5) * 0.25 * ao;
                    col = lerp(col, fog, 1.0 - exp(-t * 0.14));
                }
                col += _Glow.rgb * glowAcc * 0.0005 * (1.0 + s_Beat);
                col *= 0.9 + 0.25 * s_Beat;
                col += PulseRing(rd, lightDir) * _Birth.rgb * 0.4;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
