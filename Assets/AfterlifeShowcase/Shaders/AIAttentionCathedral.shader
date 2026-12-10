// AI realm IV: the attention cathedral, where every token looks at every other. An endless nave:
// a pointed vault (two offset circles), ribs and clustered pillars repeated every 3 units. Every
// window is stained glass showing one attention head: an 8 x 8 causal attention matrix (only the
// lower triangle, since a token may only look back), each row a real softmax of hashed scores with
// a bias toward itself and its neighbour, re-scored with every new token. Arcs of light leap
// across the nave between the windows like attention links, and the floor reflects the glass.
Shader "AIAfterlife/Attention Cathedral"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Speed ("Walk Speed", Float) = 0.55
        _TokenRate ("Tokens Per Second", Float) = 0.7
        _Stone ("Stone", Color) = (0.26, 0.24, 0.3, 1)
        [HDR] _Arc ("Attention Arc", Color) = (2.6, 2.0, 1.2, 1)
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
                float _TokenRate;
                half4 _Stone;
                half4 _Arc;
            CBUFFER_END

            static const float Bay = 3.0;
            static const float FloorY = -2.0;

            float Vault(float3 p)
            {
                return length(float2(abs(p.x) + 2.5, max(p.y - 1.0, 0.0))) - 6.5;   // < 0 inside the nave
            }

            // mat: 0 stone, 1 floor
            float Map(float3 p, out float mat)
            {
                float v = Vault(p);
                float interior = max(v, FloorY - p.y);
                float solid = -interior;
                float zl = Mod1(p.z, Bay) - Bay * 0.5;
                float rib = max(abs(zl) - 0.12, -(v + 0.35));
                float pillar = length(float2(abs(p.x) - 3.55, zl)) - 0.3;
                pillar = min(pillar, length(float2(abs(p.x) - 3.3, abs(zl) - 0.28)) - 0.12);
                float d = min(min(solid, rib), pillar);
                mat = p.y < FloorY + 0.02 ? 1.0 : 0.0;
                return d;
            }

            float MapD(float3 p) { float m; return Map(p, m); }

            float3 Normal(float3 p, float e)
            {
                const float2 k = float2(1, -1);
                return normalize(k.xyy * MapD(p + k.xyy * e) + k.yyx * MapD(p + k.yyx * e) +
                                 k.yxy * MapD(p + k.yxy * e) + k.xxx * MapD(p + k.xxx * e));
            }

            float3 HeadColor(float head)
            {
                return Palette(Hash12(float2(head, 4.2)), float3(0.55, 0.45, 0.5), float3(0.45, 0.4, 0.45), float3(1, 1, 1), float3(0.0, 0.3, 0.6));
            }

            float Score(float head, float q, float k, float step)
            {
                float s = Hash13(float3(head, q * 8.0 + k, step)) * 3.0;
                if (q == k) s += 1.6;
                if (q == k + 1.0) s += 1.0;
                return s;
            }

            // stained glass for one window; uv in 0..1
            float3 AttentionGlass(float2 uv, float head)
            {
                float step = floor(AL_TIME * _TokenRate + Hash12(float2(head, 1.0)) * 10.0);
                float2 g = uv * 8.0;
                float k = floor(g.x);                // key
                float q = 7.0 - floor(g.y);          // query (row 0 at the top)
                float2 f = frac(g);
                float lead = smoothstep(0.06, 0.12, min(min(f.x, 1.0 - f.x), min(f.y, 1.0 - f.y)));
                float3 hc = HeadColor(head);
                if (k > q) return hc * 0.03 * lead;  // masked: a token cannot see the future
                float sum = 0;
                [unroll] for (int j = 0; j < 8; j++)
                    if (j <= q) sum += exp(Score(head, q, j, step));
                float w = exp(Score(head, q, k, step)) / sum;
                float3 c = lerp(hc * 0.15, hc * 2.2 + 0.3 * w, saturate(w * 1.8));
                return c * lead * (1.0 + AL_PULSE * 0.6);
            }

            float3 Window(float3 p, out float isGlass)
            {
                isGlass = 0;
                float zl = Mod1(p.z + Bay * 0.5, Bay) - Bay * 0.5;   // centred between pillars
                float2 uv = float2((zl + 0.95) / 1.9, (p.y + 0.4) / 4.6);
                // pointed top for the window itself
                float arch = length(float2(abs(uv.x - 0.5) + 0.35, max(uv.y - 0.72, 0.0))) - 0.85;
                if (abs(p.x) < 3.75 || uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || arch > 0.0) return 0;
                isGlass = 1;
                float head = floor((p.z + Bay * 0.5) / Bay) * 2.0 + (p.x > 0 ? 1.0 : 0.0);
                return AttentionGlass(saturate(uv), head);
            }

            float PointGlow(float3 ro, float3 rd, float3 q, float k)
            {
                float3 v = q - ro;
                if (dot(v, rd) <= 0.0) return 0.0;
                return exp(-length(cross(rd, v)) / length(v) * k);
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float3 ro = float3(0.0, 0.2, AL_TIME * _Speed);
                float3 haze = float3(0.35, 0.3, 0.42);

                float t = 0.02, mat = 0;
                bool hit = false;
                int steps = 0;
                [loop] for (steps = 0; steps < 120; steps++)
                {
                    float3 p = ro + rd * t;
                    float d = Map(p, mat);
                    if (d < 0.0008 * t) { hit = true; break; }
                    t += d * 0.9;
                    if (t > 70.0) break;
                }

                float3 col = haze;
                if (hit)
                {
                    float3 p = ro + rd * t;
                    float3 n = Normal(p, 0.001 + 0.0004 * t);
                    float ao = saturate(1.0 - steps / 120.0);
                    float glass;
                    float3 win = Window(p, glass);
                    if (glass > 0.5)
                    {
                        col = win;
                    }
                    else
                    {
                        // stone lit by the nearest windows' colour
                        float head = floor((p.z + Bay * 0.5) / Bay) * 2.0 + (p.x > 0 ? 0.0 : 1.0);
                        float3 spill = HeadColor(head) * 0.14 * saturate(1.0 - abs(p.x) / 6.0);
                        float diff = 0.4 + 0.6 * saturate(dot(n, normalize(float3(-sign(p.x) * 0.6, 0.5, 0.2))));
                        float masonry = 0.85 + 0.15 * step(0.08, frac(p.y * 2.0)) * step(0.06, frac(p.z * 1.0 + floor(p.y * 2.0) * 0.5));
                        col = _Stone.rgb * diff * ao * masonry + spill * ao;
                        if (mat > 0.5)
                        {
                            // polished floor: reflect the windows
                            float3 rr = reflect(rd, float3(0, 1, 0));
                            float tw = (3.8 - abs(p.x)) / max(abs(rr.x), 1e-3);
                            float3 wp = p + rr * tw;
                            float g2;
                            float3 refl = Window(wp + float3(sign(rr.x) * 0.06, 0, 0), g2);
                            float tiles = step(0.5, frac(floor(p.x) * 0.5 + floor(p.z) * 0.5));
                            col = _Stone.rgb * (0.35 + 0.15 * tiles) * ao + refl * g2 * 0.35 * exp(-tw * 0.15);
                        }
                    }
                    col = lerp(col, haze, 1.0 - exp(-t * 0.045));
                }

                // ----- attention arcs across the nave -----
                float baseBay = floor(ro.z / Bay);
                [unroll] for (int k = 0; k < 6; k++)
                {
                    float bay = baseBay + k;
                    float h = Hash12(float2(bay, 2.0));
                    float hop = floor(h * 3.0);
                    float3 a = float3(-3.6, 0.2 + h * 3.0, (bay + 0.5) * Bay);
                    float3 b = float3(3.6, 0.2 + Hash12(float2(bay, 5.0)) * 3.0, (bay + 0.5 + hop) * Bay);
                    float3 c = (a + b) * 0.5 + float3(0, 3.5 + h * 1.5, 0);
                    float strength = pow(0.5 + 0.5 * sin(AL_TIME * (0.8 + h) + h * 20.0), 3.0);
                    float glow = 0;
                    [loop] for (int s = 0; s <= 28; s++)
                    {
                        float u = s / 28.0;
                        float3 q = lerp(lerp(a, c, u), lerp(c, b, u), u);
                        float pulse = exp(-abs(u - frac(AL_TIME * 0.5 + h)) * 12.0);
                        glow = max(glow, PointGlow(ro, rd, q, 160.0) * (0.4 + pulse));
                    }
                    col += _Arc.rgb * glow * strength * 0.8;
                }

                col += PulseRing(rd, float3(0, 0, 1)) * _Arc.rgb * 0.4;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
