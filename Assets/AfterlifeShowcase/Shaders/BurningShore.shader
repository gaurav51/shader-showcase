// Realm XI: the burning shore. The other place. You glide low over an obsidian landscape built
// from ridged multifractal noise (each octave folded into sharp crests and weighted by the one
// before). Valleys flood with flowing lava, cracks glow near it and heat shimmer bends the view.
// Overhead a blood-red sky churns around a vortex, split now and then by forked lightning.
Shader "Afterlife/Burning Shore"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Speed ("Glide Speed", Float) = 1.4
        _LavaLevel ("Lava Level", Float) = -0.55
        [HDR] _Lava ("Lava", Color) = (4.0, 1.1, 0.15, 1)
        [HDR] _SkyGlow ("Sky Glow", Color) = (1.2, 0.18, 0.08, 1)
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
                float _LavaLevel;
                half4 _Lava;
                half4 _SkyGlow;
            CBUFFER_END

            float Noise2(float2 p) { return Noise3(float3(p, 0.37)); }

            float Ridged(float2 p, int octaves)
            {
                float sum = 0.0, amp = 0.55, prev = 1.0;
                [loop] for (int i = 0; i < octaves; i++)
                {
                    float n = 1.0 - abs(Noise2(p) * 2.0 - 1.0);
                    n *= n;
                    sum += n * amp * prev;
                    prev = saturate(n * 1.6);
                    p = mul(float2x2(1.6, 1.2, -1.2, 1.6), p) + 3.1;
                    amp *= 0.5;
                }
                return sum;
            }

            float Height(float2 xz, int oct)
            {
                return Ridged(xz * 0.22, oct) * 2.6 - 1.6;
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                // heat shimmer
                rd.xy += (float2(Noise3(rd * 40.0 + AL_TIME * 2.0), Noise3(rd * 40.0 + 7.0 - AL_TIME * 2.0)) - 0.5) * 0.004 * (1.0 + AL_TRIP);
                rd = normalize(rd);

                float z0 = AL_TIME * _Speed;
                float x0 = sin(AL_TIME * 0.07) * 3.0;
                float3 ro = float3(x0, 0.0, z0);
                ro.y = max(Height(ro.xz, 4), _LavaLevel) + 1.1;

                // ----- sky -----
                float up = saturate(rd.y);
                float3 sky = lerp(_SkyGlow.rgb * 0.9, float3(0.08, 0.0, 0.02), pow(up, 0.5));
                float2 sp = rd.xz / max(rd.y + 0.15, 0.05);
                float2 vq = sp - float2(0.0, 3.5);
                float vr = length(vq);
                float va = atan2(vq.y, vq.x) + 2.5 / (vr + 0.3) + AL_TIME * 0.15 * (1.0 + AL_TRIP);
                float swirl = Fbm3(float3(cos(va) * vr, sin(va) * vr, AL_TIME * 0.05) * 1.3);
                sky *= 0.6 + swirl * 0.9;
                sky += _Lava.rgb * exp(-vr * 2.2) * 0.35 * (0.7 + 0.3 * sin(AL_TIME * 3.0));
                // forked lightning every few seconds
                float lt = AL_TIME * 0.4;
                float flash = pow(saturate(1.0 - frac(lt) * 6.0), 2.0) * step(0.55, Hash12(float2(floor(lt), 3.0)));
                float bx = (Hash12(float2(floor(lt), 9.0)) - 0.5) * 3.0;
                float bolt = abs(sp.x - bx - (Fbm3(float3(sp.y * 3.0, floor(lt), 0)) - 0.5) * 1.2);
                sky += float3(1.6, 1.3, 2.4) * flash * (exp(-bolt * 60.0) * 3.0 + 0.25) * step(0.0, rd.y);

                float3 col = sky;

                // ----- terrain -----
                float t = 0.1;
                bool hit = false;
                bool lava = false;
                [loop] for (int s = 0; s < 120; s++)
                {
                    float3 p = ro + rd * t;
                    float h = Height(p.xz, 5);
                    float surf = max(h, _LavaLevel);
                    float dy = p.y - surf;
                    if (dy < 0.002 * t) { hit = true; lava = h < _LavaLevel; break; }
                    t += dy * 0.45 + 0.01 * t;
                    if (t > 60.0) break;
                }
                if (hit)
                {
                    float3 p = ro + rd * t;
                    float3 fogCol = _SkyGlow.rgb * 0.45;
                    if (lava)
                    {
                        float2 f = p.xz * 0.9 + float2(AL_TIME * 0.15, AL_TIME * 0.05);
                        float crust = smoothstep(0.45, 0.7, Fbm3(float3(f, AL_TIME * 0.1)));
                        float heat = 0.6 + 0.4 * Fbm3(float3(f * 2.0, AL_TIME * 0.3));
                        col = lerp(_Lava.rgb * heat, float3(0.08, 0.02, 0.01), crust * 0.85);
                        col += _Lava.rgb * AL_PULSE * 0.8;
                    }
                    else
                    {
                        float e = 0.02 + 0.002 * t;
                        float hx = Height(p.xz + float2(e, 0), 5) - Height(p.xz - float2(e, 0), 5);
                        float hz = Height(p.xz + float2(0, e), 5) - Height(p.xz - float2(0, e), 5);
                        float3 n = normalize(float3(-hx, 2.0 * e, -hz));
                        float3 L = normalize(float3(0.0, 0.45, 1.0));
                        float diff = saturate(dot(n, L));
                        float spec = pow(saturate(dot(reflect(rd, n), L)), 24.0);
                        float above = p.y - _LavaLevel;
                        float lavaLight = exp(-above * 2.5);
                        float cracks = pow(saturate(1.0 - abs(Noise3(p * 3.0) - 0.5) * 10.0), 4.0) * exp(-above * 1.2);
                        float3 rock = float3(0.06, 0.045, 0.05) * (0.4 + diff);
                        col = rock + _SkyGlow.rgb * spec * 0.6 + _Lava.rgb * (lavaLight * 0.25 + cracks * 0.9) * (1.0 + AL_PULSE);
                    }
                    col = lerp(col, fogCol, 1.0 - exp(-t * 0.035));
                }
                // embers drifting up
                float3 eg = rd * 60.0 + float3(0, -AL_TIME * 2.0, AL_TIME * 0.5);
                float3 ec = floor(eg);
                float eh = Hash13(ec);
                float ed = length(frac(eg) - 0.5);
                col += _Lava.rgb * step(0.93, eh) * exp(-ed * ed * 120.0) * 0.8 * saturate(1.0 - rd.y);

                col += PulseRing(rd, float3(0, 0, 1)) * _Lava.rgb * 0.3;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
