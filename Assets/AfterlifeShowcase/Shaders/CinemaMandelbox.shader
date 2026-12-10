// Cinema III: the Mandelbox world, a living planet's core. You fly through the inside of a
// Mandelbox: each iteration box-folds space (reflects anything outside a cube back in), sphere-
// folds it (inverts it through a sphere), then scales and adds the starting point. With a negative
// scale the inside becomes endless caverns, arches and filigree. Surfaces are coloured from orbit
// traps in saturated alien colours, with ambient occlusion from the march, rim light, glow in the
// gaps, and a slowly breathing scale so the whole world keeps reshaping.
Shader "InfiniteCinema/Mandelbox World"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Scale ("Scale", Float) = 2
        _MinRadius ("Min Radius", Float) = 0.5
        _OrbitCentre ("Flight Path Centre", Vector) = (0, 6.9, 0, 0)
        _OrbitRadius ("Flight Path Radius", Float) = 4.2
        _OrbitSpeed ("Flight Speed", Float) = 0.025
        [HDR] _Glow ("Glow", Color) = (0.6, 1.6, 2.4, 1)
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
                float _Scale;
                float _MinRadius;
                float4 _OrbitCentre;
                float _OrbitRadius;
                float _OrbitSpeed;
                half4 _Glow;
            CBUFFER_END

            static float s_Scale;

            float DE(float3 p0, out float3 trap)
            {
                float3 z = p0;
                float dr = 1.0;
                float minR2 = _MinRadius * _MinRadius;
                trap = 1e5;
                [loop] for (int k = 0; k < 12; k++)
                {
                    z = clamp(z, -1.0, 1.0) * 2.0 - z;                          // box fold
                    float r2 = dot(z, z);
                    if (r2 < minR2) { float f = 1.0 / minR2; z *= f; dr *= f; }   // sphere fold
                    else if (r2 < 1.0) { float f = 1.0 / r2; z *= f; dr *= f; }
                    z = z * s_Scale + p0;
                    dr = dr * abs(s_Scale) + 1.0;
                    trap = min(trap, abs(z));
                }
                return length(z) / abs(dr);
            }

            float DEd(float3 p) { float3 t; return DE(p, t); }

            float3 Normal(float3 p, float e)
            {
                const float2 k = float2(1, -1);
                return normalize(k.xyy * DEd(p + k.xyy * e) + k.yyx * DEd(p + k.yyx * e) +
                                 k.yxy * DEd(p + k.yxy * e) + k.xxx * DEd(p + k.xxx * e));
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                s_Scale = _Scale + 0.012 * sin(AL_TIME * 0.11) * (1.0 + AL_TRIP) + AL_PULSE * 0.01;
                // fly around a circle, looking along it
                // skim low over the top face, like flying over an alien planet; look where you are going
                float ang = AL_TIME * _OrbitSpeed;
                float3 ro = _OrbitCentre.xyz + float3(sin(ang * 1.3), 0.0, cos(ang)) * _OrbitRadius;
                ro.y += sin(AL_TIME * 0.07) * 0.08;
                float2 vel = float2(cos(ang * 1.3) * 1.3, -sin(ang));
                rd.yz = mul(Rot2(0.42), rd.yz);
                rd.xz = mul(Rot2(-atan2(vel.x, vel.y)), rd.xz);

                float3 col = lerp(float3(0.25, 0.12, 0.3), float3(0.04, 0.02, 0.1), saturate(rd.y * 2.0 + 0.5)) + Stars(rd, 150.0) * 0.5;
                float t = 0.0005;
                float3 trap = 0;
                bool hit = false;
                int steps = 0;
                float3 glow = 0;
                [loop] for (steps = 0; steps < 130; steps++)
                {
                    float3 p = ro + rd * t;
                    float d = DE(p, trap);
                    glow += Spectrum(t * 0.08 + AL_TIME * 0.03) * exp(-d * 40.0) * 0.004;
                    if (d < 0.0012 * t) { hit = true; break; }
                    t += d * 0.9;
                    if (t > 30.0) break;
                }
                if (hit)
                {
                    float3 p = ro + rd * t;
                    float3 n = Normal(p, 0.0008 * t);
                    float ao = pow(saturate(1.0 - steps / 130.0), 1.6);
                    float3 base = Palette(trap.x * 0.25 + trap.y * 0.15 + p.y * 0.05 + AL_TIME * 0.01,
                                          float3(0.55, 0.45, 0.55), float3(0.45, 0.45, 0.45), float3(1, 1, 1), float3(0.0, 0.25, 0.55));
                    base = lerp(base, float3(1.0, 0.45, 0.15), smoothstep(0.05, 0.0, trap.z) * 0.8);
                    float3 L = normalize(float3(0.4, 0.8, -0.3));
                    float diff = saturate(dot(n, L)) * 0.7 + 0.3;
                    float rim = pow(1.0 - saturate(dot(n, -rd)), 3.0);
                    col = base * diff * ao * 1.2 + rim * _Glow.rgb * 0.4 * ao;
                    col = lerp(col, float3(0.25, 0.12, 0.3), 1.0 - exp(-t * 0.07));
                }
                col += glow;

                col += PulseRing(normalize(i.viewDirWS), float3(0, 0, 1)) * _Glow.rgb * 0.4;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
