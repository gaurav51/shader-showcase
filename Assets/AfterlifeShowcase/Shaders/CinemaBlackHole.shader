// Cinema I: the black hole. A spinning disk of hot gas around a black hole, seen the way light
// really sees it: every ray is bent step by step on its way past the hole (the standard trick for
// a Schwarzschild photon: accelerate it toward the centre by -1.5 h^2 r / |r|^5, where h is its
// angular momentum), so the far side of the disk is lifted over the top and under the bottom, a
// thin photon ring hugs the shadow, and the stars behind are smeared into arcs. The disk is
// semi-transparent, hotter toward its inner edge, streaked with turbulence that orbits faster
// inside, and Doppler-beamed: the side spinning toward you is brighter and bluer.
Shader "InfiniteCinema/Black Hole"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Distance ("Camera Distance", Float) = 17
        _Tilt ("Camera Height", Float) = 1.6
        _DiskInner ("Disk Inner Radius", Float) = 2.6
        _DiskOuter ("Disk Outer Radius", Float) = 11
        [HDR] _Hot ("Disk Hot", Color) = (3.0, 2.4, 1.8, 1)
        [HDR] _Warm ("Disk Warm", Color) = (2.4, 0.9, 0.25, 1)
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
                float _Tilt;
                float _DiskInner;
                float _DiskOuter;
                half4 _Hot;
                half4 _Warm;
            CBUFFER_END

            float3 Background(float3 d)
            {
                float3 col = Stars(d, 220.0) * 1.2 + Stars(d, 90.0) * 0.6;
                float neb = Fbm3(d * 2.5 + 3.0);
                col += float3(0.25, 0.12, 0.35) * pow(saturate(neb), 3.0) * 0.6 + float3(0.05, 0.1, 0.2) * neb * 0.15;
                return col;
            }

            // colour and opacity of the disk where the ray crosses it at p, travelling along v
            float4 Disk(float3 p, float3 v)
            {
                float r = length(p.xz);
                if (r < _DiskInner || r > _DiskOuter) return 0;
                float x = (r - _DiskInner) / (_DiskOuter - _DiskInner);
                float omega = 1.2 / pow(r, 1.5);                              // Kepler: inner gas orbits faster
                float ang = atan2(p.z, p.x) + AL_TIME * omega * 6.0;
                float turb = Fbm3(float3(cos(ang) * r, sin(ang) * r, r * 0.5) * 0.9);
                float streaks = 0.55 + 0.45 * sin(r * 9.0 + turb * 8.0);
                float temp = pow(saturate(1.0 - x), 1.6);
                // Doppler beaming: orbital velocity is tangential, (-z, 0, x) for this spin
                float3 vel = normalize(float3(-p.z, 0.0, p.x)) * sqrt(0.5 / r);
                float g = 1.0 / max(1.0 - dot(vel, -normalize(v)) * 1.4, 0.25);
                float beam = pow(g, 3.0);
                float3 c = lerp(_Warm.rgb, _Hot.rgb, temp) * (0.25 + temp * 1.2) * streaks * (0.6 + turb * 0.8);
                c *= beam;
                c = lerp(c, c * float3(0.7, 0.9, 1.4), saturate(g - 1.0));     // blue-shifted when approaching
                float alpha = saturate((0.55 + turb * 0.5) * smoothstep(0.0, 0.08, x) * smoothstep(1.0, 0.6, x));
                return float4(c * alpha, alpha);
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float orbit = AL_TIME * 0.03;
                float3 pos = float3(0.0, _Tilt, -_Distance);
                rd.yz = mul(Rot2(atan2(_Tilt, _Distance) * 0.9), rd.yz);   // aim at the hole
                pos.xz = mul(Rot2(orbit), pos.xz);
                rd.xz = mul(Rot2(orbit), rd.xz);

                float3 v = rd;
                float3 h3 = cross(pos, v);
                float h2 = dot(h3, h3);
                float3 col = 0;
                float trans = 1.0;
                bool captured = false;
                float3 glow = 0;

                [loop] for (int s = 0; s < 220; s++)
                {
                    float r2 = dot(pos, pos);
                    float r = sqrt(r2);
                    if (r < 1.0) { captured = true; break; }               // inside the event horizon (rs = 1)
                    if (r > _Distance * 2.2 && dot(pos, v) > 0.0) break;
                    float dt = clamp(0.06 * (r - 0.6), 0.015, 0.8);
                    float3 acc = -1.5 * h2 * pos / (r2 * r2 * r);
                    float3 prev = pos;
                    v += acc * dt;
                    pos += v * dt;
                    // crossed the disk plane?
                    if (prev.y * pos.y < 0.0)
                    {
                        float f = prev.y / (prev.y - pos.y);
                        float3 hit = lerp(prev, pos, f);
                        float4 d = Disk(hit, v);
                        col += d.rgb * trans;
                        trans *= 1.0 - d.a;
                        if (trans < 0.02) break;
                    }
                    // the photon sphere glows faintly where light circles the hole
                    glow += _Hot.rgb * exp(-abs(r - 1.5) * 20.0) * dt * 0.02;
                }
                if (!captured && trans > 0.02) col += Background(normalize(v)) * trans;
                col += glow * (captured ? 0.0 : 1.0);

                col += PulseRing(normalize(i.viewDirWS), float3(0, 0, 1)) * _Hot.rgb * 0.3;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
