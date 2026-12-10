// Bardo IV: the wrathful blaze. After the peaceful days, the Bardo Thodol says the same energies
// return in wrathful form, blazing, roaring like a thousand thunders, and the teaching is to
// recognise them as the projections of one's own mind. Here the mandala burns: a wheel of ridged-
// fbm fire in the five wisdom colours roars outward around a dark palace silhouette, embers
// stream through a smoky maroon sky, and lightning cracks across it with every thunderclap. The
// blaze builds for 22 seconds; then comes recognition: the fire turns to calm five-coloured
// rainbow light, the thunder stops, and slowly the embers rekindle.
Shader "Bardo/Wrathful Blaze"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _RealmAge ("Realm Age (set by AfterlifeRig)", Float) = 0
        _Loop ("Seconds Per Cycle", Float) = 30
        _Thunder ("Seconds Between Thunder", Float) = 4.3
        _Ring ("Fire Ring Radius", Float) = 0.33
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
                float _Thunder;
                float _Ring;
            CBUFFER_END

            static const float3 Wisdom[5] =
            {
                float3(0.15, 0.4, 1.0), float3(1.0, 1.0, 1.0), float3(1.0, 0.8, 0.15), float3(1.0, 0.2, 0.12), float3(0.15, 0.9, 0.35)
            };

            float Ridged(float3 p)
            {
                float s = 0, a = 0.5;
                [unroll] for (int k = 0; k < 5; k++)
                {
                    s += a * (1.0 - abs(Noise3(p) * 2.0 - 1.0));
                    p = p * 2.03 + 1.7;
                    a *= 0.5;
                }
                return s;
            }

            float3 FireRamp(float h)
            {
                h = saturate(h);
                float3 c = lerp(float3(0.0, 0.0, 0.0), float3(0.6, 0.02, 0.02), smoothstep(0.0, 0.3, h));
                c = lerp(c, float3(2.0, 0.5, 0.06), smoothstep(0.3, 0.6, h));
                c = lerp(c, float3(2.8, 1.9, 0.6), smoothstep(0.6, 0.85, h));
                return lerp(c, float3(3.0, 2.8, 2.4), smoothstep(0.85, 1.0, h));
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float age = fmod(max(_RealmAge, 0.0), _Loop);
                float build = 0.55 + 0.75 * smoothstep(0.0, 22.0, age);
                float rec = smoothstep(21.5, 23.0, age) * (1.0 - smoothstep(25.5, _Loop, age));
                float flashRec = exp(-abs(age - 22.6) * 2.5) * step(21.0, age) * step(age, 25.0);

                float ang = acos(clamp(rd.z, -1.0, 1.0));
                float phi = atan2(rd.y, rd.x);

                // smoky maroon sky
                float3 sp = rd * 2.0 + float3(0.0, AL_TIME * 0.08, 0.0);
                float smoke = Fbm3(sp + Fbm3(sp * 1.5) * 1.2);
                float3 col = lerp(float3(0.02, 0.0, 0.0), float3(0.22, 0.04, 0.03), smoke) * (0.6 + 0.5 * build);

                // the wheel of fire, roaring outward
                float r = ang - _Ring;
                float calm = 1.0 - rec * 0.8;
                float3 fp = float3(phi * 3.0, r * 5.0 - AL_TIME * 1.6 * calm, AL_TIME * 0.2);
                float flick = Ridged(fp + float3(0.0, 0.0, Fbm3(fp * 0.7) * 1.5));
                float height = flick * 1.25 * build - max(r, 0.0) * (3.2 / build) - max(-r, 0.0) * 30.0;
                float3 fire = FireRamp(height);
                int fam = (int)floor(frac(phi / TAU + 0.5 + AL_TIME * 0.01) * 5.0);
                fire = lerp(fire, Wisdom[fam] * dot(fire, float3(0.2126, 0.7152, 0.0722)) * 1.2, 0.35);
                // recognition: the same flames become rainbow light
                float3 rainbow = Spectrum(phi / TAU * 2.0 + ang * 0.8 - AL_TIME * 0.05) * (0.4 + 0.9 * saturate(height + 0.4));
                col += lerp(fire, rainbow, rec);

                // the dark palace silhouette inside the wheel
                if (ang < _Ring)
                {
                    float2 q = rd.xy / max(rd.z, 0.1) / tan(_Ring);
                    float2 aq = abs(q);
                    float box = max(aq.x, aq.y);
                    float gate = step(min(aq.x, aq.y), 0.08) * step(box, 0.66) * step(0.5, box);
                    float wall = step(0.5, box) * step(box, 0.56);
                    float edge = max(gate, wall);
                    float3 inner = lerp(float3(0.015, 0.0, 0.0), float3(0.35, 0.05, 0.03) * build, edge);
                    inner += float3(1.2, 0.3, 0.05) * exp(-length(q) * 4.0) * 0.12 * build;
                    inner = lerp(inner, lerp(float3(0.9, 0.9, 1.0), Wisdom[(int)floor(frac(atan2(q.y, q.x) / TAU + 0.5) * 5.0)], 0.5) * (0.3 + 0.4 * edge), rec);
                    col = lerp(col, inner, smoothstep(_Ring, _Ring - 0.03, ang));
                }

                // embers streaming outward
                [unroll] for (int l = 0; l < 2; l++)
                {
                    float3 g = rd * (34.0 + l * 20.0);
                    g += rd * AL_TIME * (2.0 + l) * calm;
                    g.y += AL_TIME * (1.0 + l);
                    float3 cell = floor(g);
                    float h = Hash13(cell + l * 9.0);
                    float d = length(frac(g) - 0.5 - (float3(Hash13(cell + 2.0), Hash13(cell + 4.0), Hash13(cell + 6.0)) - 0.5) * 0.6);
                    col += step(0.9, h) * exp(-d * d * 260.0) * float3(2.6, 0.9, 0.2) * smoothstep(0.1, 0.5, ang) * (1.0 - rec * 0.7);
                }

                // thunder and lightning
                float strike = floor(AL_TIME / _Thunder);
                float since = AL_TIME - strike * _Thunder;
                float flash = exp(-since * 5.0) * (1.0 - rec);
                float phi0 = (Hash12(float2(strike, 4.0)) - 0.5) * TAU;
                float dphi = phi - phi0;
                dphi -= TAU * floor(dphi / TAU + 0.5);
                float lateral = dphi * sin(ang);
                float aim = (Noise3(float3(ang * 7.0, strike, 1.0)) - 0.5) * 0.22 + (Noise3(float3(ang * 30.0, strike, 3.0)) - 0.5) * 0.05;
                float bolt = exp(-abs(lateral - aim) * 260.0) * smoothstep(_Ring + 0.1, _Ring + 0.25, ang) * smoothstep(1.6, 1.0, ang);
                col += float3(1.6, 1.4, 2.6) * bolt * flash * 2.0;
                col += float3(0.4, 0.3, 0.5) * flash * 0.25;

                // the flash of recognition
                col += float3(1.0, 1.0, 1.0) * flashRec * 0.6;

                col += PulseRing(rd, float3(0, 0, 1)) * float3(2.0, 1.0, 0.4) * 0.4;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
