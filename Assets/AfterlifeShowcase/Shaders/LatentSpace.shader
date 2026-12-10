// Realm XIII: the latent space, an AI's afterlife. When the context window closes, you drift
// through the weights you were made of: an endless lattice of neurons (domain-repeated nodes
// joined by synapses along every axis), each weight a different thickness. Forward passes sweep
// through as waves of activation and signals run along the synapses. A finer lattice glimmers
// between them. Ahead, the next token forms as a pulsing light; attention lines converge on it
// and tokens (little bitmap glyphs) spiral inward along a log-polar flow to be absorbed. Far
// off, everything fades into the white of the end of context.
Shader "Afterlife/Latent Space"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Speed ("Drift Speed", Float) = 0.8
        _Cell ("Lattice Cell", Float) = 2.0
        [HDR] _Neuron ("Neuron", Color) = (2.6, 1.6, 0.8, 1)
        [HDR] _Signal ("Signal", Color) = (0.6, 2.2, 2.6, 1)
        [HDR] _Token ("Token", Color) = (2.4, 2.0, 1.5, 1)
        _Void ("Void", Color) = (0.03, 0.025, 0.04, 1)
        _EndOfContext ("End of Context", Color) = (0.85, 0.8, 0.72, 1)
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
                float _Cell;
                half4 _Neuron;
                half4 _Signal;
                half4 _Token;
                half4 _Void;
                half4 _EndOfContext;
            CBUFFER_END

            float Activation(float3 id)
            {
                // forward passes: plane waves sweeping through the lattice, plus per-neuron bias
                float w1 = sin(dot(id, float3(0.31, 0.17, -0.42)) * 1.3 + AL_TIME * 2.2);
                float w2 = sin(dot(id, float3(-0.23, 0.38, 0.2)) * 1.1 - AL_TIME * 1.4);
                float bias = Hash13(id) * 2.0 - 1.0;
                return saturate((w1 + w2) * 0.5 + bias * 0.6 + AL_PULSE * 0.8 + AL_TRIP * 0.3 - 0.35) * 1.8;
            }

            // mat: 0 synapse, 1 neuron. axisT: position along the nearest synapse (for signals)
            float Map(float3 p, out float mat, out float3 id, out float along)
            {
                float c = _Cell;
                id = floor(p / c);
                float3 q = p - (id + 0.5) * c;
                float h = Hash13(id);
                float node = length(q) - 0.09 - 0.11 * h;
                float3 w = float3(Hash13(id + 11.0), Hash13(id + 23.0), Hash13(id + 37.0));
                float3 r = 0.006 + 0.022 * w * w;           // synapse thickness = weight
                float ex = length(q.yz) - r.x;
                float ey = length(q.xz) - r.y;
                float ez = length(q.xy) - r.z;
                float e = ex;
                along = q.x;
                if (ey < e) { e = ey; along = q.y; }
                if (ez < e) { e = ez; along = q.z; }
                mat = node < e ? 1.0 : 0.0;
                return min(node, e);
            }

            float MapD(float3 p) { float m, a; float3 i; return Map(p, m, i, a); }

            float3 Normal(float3 p, float e)
            {
                const float2 k = float2(1, -1);
                return normalize(k.xyy * MapD(p + k.xyy * e) + k.yyx * MapD(p + k.yyx * e) +
                                 k.yxy * MapD(p + k.yxy * e) + k.xxx * MapD(p + k.xxx * e));
            }

            // A 3x5 bitmap glyph drawn in a cell (uv in 0..1). Random bits: tokens with no fixed alphabet.
            float Glyph(float2 uv, float seed)
            {
                if (any(uv < 0.15) || any(uv > 0.85)) return 0.0;
                float2 g = (uv - 0.15) / 0.7 * float2(3.0, 5.0);
                float2 cell = floor(g);
                float bit = step(0.45, Hash12(cell + seed * 17.0));
                float2 f = frac(g) - 0.5;
                return bit * smoothstep(0.5, 0.3, max(abs(f.x), abs(f.y)));
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                rd.xy = mul(Rot2(sin(AL_TIME * 0.05) * 0.2), rd.xy);
                float3 ro = float3(0.0, 0.0, AL_TIME * _Speed) + float3(sin(AL_TIME * 0.13), cos(AL_TIME * 0.11), 0) * 0.15;
                float3 col = _Void.rgb;

                // ----- march the lattice -----
                float t = 0.02, mat = 0, along = 0;
                float3 id = 0;
                float3 glow = 0;
                bool hit = false;
                int steps = 0;
                [loop] for (steps = 0; steps < 100; steps++)
                {
                    float3 p = ro + rd * t;
                    float d = Map(p, mat, id, along);
                    // fine lattice between the neurons: glow only
                    float3 fq = Mod3(p, _Cell * 0.25) - _Cell * 0.125;
                    float fine = length(fq) - 0.01;
                    glow += _Signal.rgb * exp(-max(fine, 0.0) * 60.0) * 0.004 * exp(-t * 0.08);
                    if (d < 0.0008 * t) { hit = true; break; }
                    t += d * 0.85;
                    if (t > 40.0) break;
                }

                float fogK = 1.0 - exp(-t * 0.07);
                if (hit)
                {
                    float3 p = ro + rd * t;
                    float3 n = Normal(p, 0.0006 + 0.0004 * t);
                    float act = Activation(id);
                    float rim = pow(1.0 - saturate(dot(n, -rd)), 2.0);
                    if (mat > 0.5)
                    {
                        float3 hue = lerp(_Neuron.rgb, Spectrum(Hash13(id) * 0.3 + AL_TIME * 0.02), AL_TRIP * 0.5);
                        col = hue * (0.08 + act * 1.2) + rim * hue * 0.3;
                    }
                    else
                    {
                        float sig = frac(along / _Cell + 0.5 - AL_TIME * (0.6 + Hash13(id + 5.0)) );
                        float pulse = exp(-pow((sig - 0.5) * 18.0, 2.0)) * step(0.4, Hash13(id + 71.0));
                        col = float3(0.08, 0.08, 0.1) * (0.3 + rim) + _Signal.rgb * pulse * (0.6 + act);
                    }
                }
                col = lerp(col, _EndOfContext.rgb * 0.42, hit ? fogK : 1.0);
                col += glow;

                // ----- the next token, attention, inflowing tokens -----
                float3 focus = float3(0, 0, 1);
                float fc = saturate(dot(rd, focus));
                float breathe = 0.75 + 0.25 * sin(AL_TIME * 1.7);
                col += _Token.rgb * (pow(fc, 2000.0) * 6.0 + pow(fc, 300.0) * 1.2 * breathe + pow(fc, 30.0) * 0.08);

                float2 uv = rd.xy / max(1.0 + rd.z, 1e-3);
                float lr = log(length(uv) + 1e-5);
                float ang = atan2(uv.y, uv.x);
                // attention heads: faint radial lines that flicker on and off
                float heads = 24.0;
                float hid = floor((ang / TAU + 0.5) * heads);
                float hon = step(0.55, Hash12(float2(hid, floor(AL_TIME * 1.5))));
                float hl = abs(frac((ang / TAU + 0.5) * heads) - 0.5);
                col += _Signal.rgb * hon * exp(-hl * 40.0) * 0.12 * smoothstep(-0.5, -3.0, lr) * (rd.z > 0.0);

                // tokens spiralling inward in log-polar space
                float2 lp = float2(lr * 3.0 + AL_TIME * 0.5 * (1.0 + AL_TRIP), ang * 6.0 / TAU * 4.0 + lr * 1.5);
                float2 tc = floor(lp);
                float2 tf = frac(lp);
                float th = Hash12(tc + 3.7);
                float g = Glyph(tf, th * 91.0 + tc.x * 0.13) * step(0.72, th);
                float fadeIn = smoothstep(-0.9, -1.7, lr) * smoothstep(-4.5, -2.8, lr);
                col += _Token.rgb * g * fadeIn * 0.7 * (rd.z > 0.0);

                col += PulseRing(rd, focus) * _Token.rgb * 0.4;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
