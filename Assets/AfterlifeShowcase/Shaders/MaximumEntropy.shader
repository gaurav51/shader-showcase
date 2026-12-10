// Realm XX: maximum entropy. The second law of thermodynamics: disorder only grows, until energy
// is spread perfectly evenly. On the realm's own 40 s clock the sky starts in perfect order: a hot
// half and a cold half meeting along a clean line, and particles of each standing still in a
// perfect lattice. Then it mixes. The interface is stirred (domain warping whose amplitude and
// frequency grow, folding it into ever finer filaments), diffusion blurs the filaments, particles
// start a random walk whose spread grows like sqrt(time) (real Brownian scaling) and their colours
// relax toward the mean. Contrast drains away until the whole sky is one even, featureless grey.
// An entropy meter fills as it happens.
Shader "Afterlife/Maximum Entropy"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _RealmAge ("Realm Age (set by AfterlifeRig)", Float) = 0
        _Loop ("Seconds Per Cycle", Float) = 40
        [HDR] _Hot ("Hot", Color) = (2.6, 0.8, 0.2, 1)
        [HDR] _Cold ("Cold", Color) = (0.25, 0.7, 2.4, 1)
        _Equilibrium ("Equilibrium Grey", Color) = (0.36, 0.34, 0.4, 1)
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
                half4 _Hot;
                half4 _Cold;
                half4 _Equilibrium;
            CBUFFER_END

            // stirred coordinate: how far the hot/cold interface has been folded
            float3 RotateAround(float3 v, float3 axis, float ang)
            {
                float s, c;
                sincos(ang, s, c);
                return v * c + cross(axis, v) * s + axis * dot(axis, v) * (1.0 - c);
            }

            float Stirred(float3 d, float stir)
            {
                // big stirring vortices wind the interface into spirals across the whole sky
                float3 w = d;
                [unroll] for (int v = 0; v < 5; v++)
                {
                    float3 axis = normalize(float3(Hash12(float2(v, 1.0)), Hash12(float2(v, 2.0)), Hash12(float2(v, 3.0))) * 2.0 - 1.0);
                    float near = exp(-(1.0 - dot(w, axis)) * 2.5);
                    w = RotateAround(w, axis, stir * 5.0 * near * (v % 2 == 0 ? 1.0 : -1.0));
                }
                float amp = stir * 0.6;
                float freq = 1.5;
                [unroll] for (int k = 0; k < 4; k++)
                {
                    float3 n = float3(Noise3(w * freq + k * 7.1 + AL_TIME * 0.05),
                                      Noise3(w * freq + k * 3.7 + 11.0),
                                      Noise3(w * freq + k * 5.3 + 23.0)) - 0.5;
                    w += n * amp;
                    amp *= 0.75;
                    freq *= 1.0 + stir * 0.9;            // stirring makes ever finer folds
                }
                return w.x;
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float age = fmod(max(_RealmAge, 0.0), _Loop);
                float mixing = smoothstep(3.0, 26.0, age);
                float equal = smoothstep(16.0, 32.0, age);                  // contrast relaxing away
                float entropy = saturate(1.0 - pow(1.0 - mixing, 2.0) * (1.0 - equal * 0.5)) * (0.7 + 0.3 * equal);
                float3 mean = _Equilibrium.rgb;

                // ----- the dye: hot and cold, stirred and diffused -----
                float x = Stirred(rd, mixing * 2.2);
                float blur = 0.004 + mixing * mixing * 0.35;
                float dye = smoothstep(-blur, blur, x);
                float3 field = lerp(_Cold.rgb * 0.35, _Hot.rgb * 0.35, dye);
                field = lerp(field, mean * 1.05, equal);

                // ----- particles: a lattice that melts into a random walk -----
                float3 parts = 0;
                [unroll] for (int l = 0; l < 2; l++)
                {
                    float scale = 26.0 + l * 18.0;
                    float3 g = rd * scale + l * 0.5;
                    float3 cell = floor(g);
                    float h = Hash13(cell + l * 31.0);
                    if (h < 0.45) continue;
                    // Brownian spread grows like sqrt(t), capped inside the cell
                    float walkT = max(age - 3.0, 0.0);
                    float spread = min(sqrt(walkT) * 0.09, 0.42);
                    float3 jig = float3(Noise3(cell * 1.7 + AL_TIME * (0.6 + h)), Noise3(cell * 2.3 + 9.0 + AL_TIME * (0.7 + h)), Noise3(cell * 3.1 + 17.0 + AL_TIME * 0.5)) - 0.5;
                    float3 pos = 0.5 + jig * spread * 2.0;
                    float d = length(frac(g) - pos);
                    float3 homeDir = normalize((cell + 0.5) / scale);
                    float side = smoothstep(-0.02, 0.02, homeDir.x);
                    float3 pc = lerp(_Cold.rgb, _Hot.rgb, side);
                    float bright = lerp(lerp(0.5, 1.4, side), 0.6, equal);     // hot particles start brighter
                    pc = lerp(pc, mean * 1.6, saturate(mixing * 0.6 + equal * 0.8));
                    parts += pc * bright * exp(-d * d * 220.0);
                }

                float3 col = field + parts * (1.0 - equal * 0.95);

                // ----- the clean interface at the start -----
                col += lerp(_Hot.rgb, _Cold.rgb, 0.5) * exp(-abs(x) * 300.0) * (1.0 - mixing) * 0.4;

                // ----- entropy meter, low in the view -----
                float az = atan2(rd.x, rd.z), el = asin(clamp(rd.y, -1.0, 1.0));
                if (abs(az) < 0.5 && abs(el + 0.42) < 0.005)
                {
                    float u = (az + 0.5);
                    float3 meter = u < entropy ? lerp(float3(0.4, 1.4, 2.4), float3(1.6, 1.5, 1.7), u) : float3(0.06, 0.06, 0.08);
                    col = lerp(col, meter, 0.85);
                }
                // fine end ticks
                col += float3(0.4, 0.4, 0.5) * exp(-abs(abs(az) - 0.5) * 900.0) * step(abs(el + 0.42), 0.012);

                // the faintest residual flicker, then perfectly still
                col += (Hash12(i.positionCS.xy + floor(AL_TIME * 10.0)) - 0.5) * 0.015 * (1.0 - equal);
                col += PulseRing(rd, float3(0, 0, 1)) * mean * 0.6;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
