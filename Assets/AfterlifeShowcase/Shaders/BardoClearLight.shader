// Bardo II: the clear light. The Bardo Thodol's first and highest chance: at the moment of death the
// ground luminosity dawns, clear and empty like a cloudless sky at dawn. Here the whole sky is that
// light, soft and radiant, with a fine rainbow mist moving through it. Drifting in it are thigle,
// the spheres of rainbow light of Tibetan imagery: rings of the five wisdom colours (blue, white,
// yellow, red, green). Each one is drawn in log-polar space, so its rings repeat inward forever and
// slowly zoom, a sphere within a sphere within a sphere. A great thigle stands ahead, with soft rays.
Shader "Bardo/Clear Light"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _MainRadius ("Great Thigle Radius", Float) = 0.36
        _Count ("Small Thigle Count", Range(0, 24)) = 16
        _Glow ("Glow", Color) = (1.0, 0.97, 0.9, 1)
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
                float _MainRadius;
                float _Count;
                half4 _Glow;
            CBUFFER_END

            static const float3 FiveLights[5] =
            {
                float3(0.15, 0.35, 1.0), float3(1.0, 1.0, 1.0), float3(1.0, 0.82, 0.2), float3(1.0, 0.22, 0.15), float3(0.2, 0.9, 0.4)
            };

            // a thigle at angular distance a from its centre, radius r, angle phi; returns rgb and coverage
            float4 Thigle(float a, float r, float phi, float speed, float seed)
            {
                float x = a / r;
                if (x > 1.25) return 0;
                float lr = log(max(x, 1e-4));
                float band = frac(-lr * 1.4 + AL_TIME * speed + seed);         // rings repeat inward forever
                float bi = band * 5.0;
                int idx = (int)floor(bi);
                float bf = frac(bi);
                float edge = smoothstep(0.0, 0.12, bf) * smoothstep(1.0, 0.88, bf);
                float3 c = FiveLights[idx] * (0.55 + 0.45 * edge);
                // a faint eight-fold petal shimmer inside the rings
                c *= 0.9 + 0.1 * cos(phi * 8.0 + lr * 3.0);
                float cover = smoothstep(1.0, 0.97, x);
                float3 halo = Spectrum(x * 0.8 - AL_TIME * 0.05) * exp(-max(x - 1.0, 0.0) * 18.0) * 0.35 * (1.0 - cover);
                float bright = 1.0 + 1.5 * exp(-x * 8.0);                           // a radiant point at the centre
                return float4(c * cover * bright + halo, cover);
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);

                // the luminous sky
                float3 fwd = normalize(float3(0.0, 0.08, 1.0));
                float af = acos(clamp(dot(rd, fwd), -1.0, 1.0));
                float3 col = lerp(float3(0.62, 0.72, 0.9), float3(1.0, 0.95, 0.86), exp(-af * 1.2)) * 0.62;
                float mist = Fbm3(rd * 2.2 + float3(AL_TIME * 0.015, 0.0, AL_TIME * 0.01));
                col += Spectrum(mist * 1.8 + AL_TIME * 0.01) * 0.07;
                col += _Glow.rgb * 0.06 * (0.5 + 0.5 * sin(AL_TIME * 0.3));

                // soft rays from the great thigle
                float3 up = float3(0, 1, 0);
                float3 ax = normalize(cross(up, fwd));
                float3 ay = cross(fwd, ax);
                float phiF = atan2(dot(rd, ay), dot(rd, ax));
                col += _Glow.rgb * pow(saturate(0.5 + 0.5 * sin(phiF * 18.0 + AL_TIME * 0.15)), 10.0) * exp(-af * 1.6) * 0.25;

                // small thigle drifting through the light
                [loop] for (int k = 0; k < 24; k++)
                {
                    if (k >= (int)_Count) break;
                    float h = Hash12(float2(k, 3.7));
                    float az = h * TAU + AL_TIME * 0.01 * (h - 0.5);
                    float el = (Hash12(float2(k, 8.1)) - 0.35) * 1.3 + sin(AL_TIME * 0.05 + k) * 0.05;
                    float3 c = normalize(float3(sin(az) * cos(el), sin(el), cos(az) * cos(el)));
                    float r = 0.025 + Hash12(float2(k, 1.9)) * 0.07;
                    float a = acos(clamp(dot(rd, c), -1.0, 1.0));
                    if (a < r * 1.25)
                    {
                        float3 cx = normalize(cross(up, c));
                        float phi = atan2(dot(rd, cross(c, cx)), dot(rd, cx));
                        float4 t = Thigle(a, r, phi, 0.12 + h * 0.1, h);
                        col = col * (1.0 - t.a) + t.rgb * 0.9;
                    }
                }

                // the great thigle ahead
                float4 g = Thigle(af, _MainRadius * (1.0 + AL_PULSE * 0.1), phiF, 0.08, 0.0);
                col = col * (1.0 - g.a) + g.rgb;
                col += _Glow.rgb * exp(-af * 9.0) * 0.4;

                col += PulseRing(rd, fwd) * float3(1.1, 1.05, 1.0) * 0.5;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
