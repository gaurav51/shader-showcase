// Realm I: the tunnel of light. An endless winding tunnel whose walls are a kaleidoscopic IFS
// (abs-fold, rotate, scale, repeated) wrapped around the tunnel axis with an angular fold and
// repeated along it. The view follows the curving path toward a blinding light; bands of light
// rush past along the fractal edges and near misses add a soft volumetric glow.
Shader "Afterlife/Tunnel of Light"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Speed ("Flight Speed", Float) = 1.4
        _TunnelRadius ("Tunnel Radius", Float) = 1.15
        _Symmetry ("Kaleidoscope Folds", Float) = 7
        [HDR] _LightColor ("Light Colour", Color) = (3.2, 2.6, 2.0, 1)
        [HDR] _RimColor ("Rim Colour", Color) = (0.9, 0.7, 1.6, 1)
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
                float _TunnelRadius;
                float _Symmetry;
                half4 _LightColor;
                half4 _RimColor;
            CBUFFER_END

            float2 Path(float z)
            {
                return float2(sin(z * 0.13) * 1.5 + sin(z * 0.051) * 1.0, cos(z * 0.097) * 1.1);
            }

            float Map(float3 p, out float trap)
            {
                p.xy -= Path(p.z);
                float r = length(p.xy);
                float wedge = TAU / _Symmetry;
                float a = atan2(p.y, p.x) + p.z * 0.05 + AL_TIME * 0.04;
                a = abs(Mod1(a, wedge) - wedge * 0.5);
                float3 q = float3(r * cos(a), r * sin(a), Mod1(p.z, 2.6) - 1.3);
                q.x -= _TunnelRadius + 1.0;

                float s = 1.0;
                trap = 1e5;
                float twist = 0.55 + 0.22 * sin(AL_TIME * 0.21) + AL_TRIP * 0.35 + AL_PULSE * 0.25;
                [loop] for (int i = 0; i < 5; i++)
                {
                    q = abs(q) - float3(0.5, 0.36, 0.44);
                    q.xy = mul(Rot2(twist), q.xy);
                    q.yz = mul(Rot2(0.37 + AL_TRIP * 0.2), q.yz);
                    q *= 1.48;
                    s *= 1.48;
                    trap = min(trap, dot(q, q));
                }
                // thin plates: after the folds they stack into dense, layered lattices
                float3 b = abs(q) - float3(1.3, 0.16, 1.3);
                float d = (length(max(b, 0.0)) + min(max(b.x, max(b.y, b.z)), 0.0)) / s;
                // outer shell behind the shards so the tunnel is closed, then hollow the core
                float shell = (_TunnelRadius + 1.25 + 0.15 * sin(p.z * 0.7 + a * 3.0)) - r;
                d = min(d, shell);
                return max(d, _TunnelRadius - r);
            }

            float3 Normal(float3 p, float e)
            {
                float t;
                const float2 k = float2(1, -1);
                return normalize(k.xyy * Map(p + k.xyy * e, t) + k.yyx * Map(p + k.yyx * e, t) +
                                 k.yxy * Map(p + k.yxy * e, t) + k.xxx * Map(p + k.xxx * e, t));
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 view = normalize(i.viewDirWS);
                float z0 = AL_TIME * _Speed;
                float3 ro = float3(Path(z0), z0);
                float3 fwd = normalize(float3(Path(z0 + 2.0) - Path(z0), 2.0));
                float3 right = normalize(cross(float3(0, 1, 0), fwd));
                float3 up = cross(fwd, right);
                float3 rd = normalize(right * view.x + up * view.y + fwd * view.z);

                // Light at the end of the tunnel, far down the path.
                float3 lightDir = normalize(float3(Path(z0 + 40.0), z0 + 40.0) - ro);
                float c = saturate(dot(rd, lightDir));
                float ang = atan2(dot(rd, up), dot(rd, right));
                float streaks = pow(saturate(0.5 + 0.5 * sin(ang * 13.0 + AL_TIME * 0.7) * sin(ang * 7.0 - AL_TIME * 0.4)), 4.0);
                float3 core = _LightColor.rgb * (pow(c, 600.0) * 10.0 + pow(c, 60.0) * 1.2 + pow(c, 10.0) * 0.12 + streaks * pow(c, 16.0) * 0.6);
                float3 haze = lerp(_RimColor.rgb * 0.08, _LightColor.rgb * 0.5, pow(c, 4.0));

                float t = 0.05, trap = 0.0, d = 1.0;
                float3 glow = 0;
                bool hit = false;
                int steps = 0;
                [loop] for (steps = 0; steps < 110; steps++)
                {
                    float3 p = ro + rd * t;
                    d = Map(p, trap);
                    glow += Palette(p.z * 0.035 + AL_TIME * 0.03, float3(0.75, 0.55, 0.7), float3(0.3, 0.25, 0.3), float3(1, 1, 1), float3(0.0, 0.15, 0.3)) * exp(-max(d, 0.0) * 14.0) * 0.012;
                    if (d < 0.0012 * t) { hit = true; break; }
                    t += d * 0.72;
                    if (t > 34.0) break;
                }

                float3 col = core;
                if (hit)
                {
                    float3 p = ro + rd * t;
                    float3 n = Normal(p, 0.0006 + 0.0008 * t);
                    float tr;
                    Map(p, tr);
                    float hue = log(tr + 1.0) * 0.32 + p.z * 0.025 + AL_TIME * 0.04 * (1.0 + AL_TRIP * 2.0);
                    // ivory, gold, rose and lavender: no greens on the way to the light
                    float3 base = Palette(hue, float3(0.72, 0.6, 0.7), float3(0.3, 0.25, 0.3), float3(1, 1, 1), float3(0.0, 0.15, 0.3));
                    base = lerp(base, Spectrum(hue * 2.0), 0.25 * AL_TRIP);
                    float3 L = normalize(float3(Path(p.z + 4.0) - p.xy, 4.0));
                    float diff = saturate(dot(n, L)) * 0.85 + 0.15;
                    float ao = saturate(1.0 - steps / 110.0);
                    ao *= ao;
                    float fres = pow(1.0 - saturate(dot(n, -rd)), 3.0);
                    float bands = pow(0.5 + 0.5 * sin(p.z * 1.4 + AL_TIME * 5.0), 14.0);
                    float edge = exp(-tr * 3.0);
                    col = base * diff * ao + fres * _RimColor.rgb * 0.7 * ao + _LightColor.rgb * bands * (0.15 + edge * 1.4) * ao;
                    col = lerp(col, haze, 1.0 - exp(-t * 0.045));
                }
                col += glow * (1.0 + AL_TRIP);
                col += PulseRing(rd, lightDir) * _LightColor.rgb * 0.4;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
