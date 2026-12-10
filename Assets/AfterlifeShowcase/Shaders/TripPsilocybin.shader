// Trip III: psilocybin, the mycelium grove. Nature feels alive, connected and breathing. A grove
// of giant mushrooms (domain-repeated with a per-cell hash for size, lean and hue) sways and
// breathes; their gills glow. Underfoot the mycelium network is the edges of a Voronoi pattern,
// with pulses of light running through it like messages. Space melts gently (a warp that grows
// with the trip), and the canopy above ripples with slow patterns.
Shader "Psychedelics/Psilocybin"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Speed ("Walk Speed", Float) = 0.6
        _Cell ("Grove Spacing", Float) = 4.0
        [HDR] _Glow ("Bioluminescence", Color) = (0.4, 2.2, 2.0, 1)
        [HDR] _Gill ("Gill Glow", Color) = (2.2, 0.8, 2.4, 1)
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
                half4 _Glow;
                half4 _Gill;
            CBUFFER_END

            float Ellipsoid(float3 p, float3 r)
            {
                float k0 = length(p / r);
                float k1 = length(p / (r * r));
                return k0 * (k0 - 1.0) / k1;
            }

            // mat: 0 ground, 1 stem, 2 cap top, 3 gills. cellH: hash of the mushroom.
            float Map(float3 p, out float mat, out float cellH)
            {
                // melting warp
                p.xz += sin(p.yx * 1.7 + AL_TIME * 0.8) * 0.06 * (0.3 + AL_TRIP);

                float ground = p.y - 0.12 * sin(p.x * 0.7) * cos(p.z * 0.6);
                float2 id = floor(p.xz / _Cell);
                float h = Hash12(id);
                cellH = h;
                float2 c = (id + 0.5) * _Cell + (float2(Hash12(id + 3.1), Hash12(id + 7.7)) - 0.5) * _Cell * 0.3;
                float3 q = p - float3(c.x, 0, c.y);
                float height = 1.6 + h * 1.6;
                float breathe = 1.0 + 0.06 * sin(AL_TIME * 1.1 + h * 20.0) + AL_PULSE * 0.08;
                float sway = sin(AL_TIME * 0.7 + h * 10.0) * 0.12 * saturate(q.y / height);
                q.x -= sway * q.y;
                float stem = length(q.xz) - (0.14 + 0.08 * h) * (1.0 + 0.4 * smoothstep(0.5, 0.0, q.y));
                stem = max(stem, q.y - height);
                float capR = (0.8 + h * 0.7) * breathe;
                float3 cq = q - float3(0, height, 0);
                float cap = Ellipsoid(cq, float3(capR, capR * 0.55, capR));
                float under = -cq.y + 0.02;
                float capTop = max(cap, under);
                float gills = max(Ellipsoid(cq, float3(capR * 0.97, capR * 0.2, capR * 0.97)), cq.y);
                float d = ground;
                mat = 0;
                if (stem < d) { d = stem; mat = 1; }
                if (capTop < d) { d = capTop; mat = 2; }
                if (gills < d) { d = gills; mat = 3; }
                return d;
            }

            float MapD(float3 p) { float m, h; return Map(p, m, h); }

            float3 Normal(float3 p, float e)
            {
                const float2 k = float2(1, -1);
                return normalize(k.xyy * MapD(p + k.xyy * e) + k.yyx * MapD(p + k.yyx * e) +
                                 k.yxy * MapD(p + k.yxy * e) + k.xxx * MapD(p + k.xxx * e));
            }

            // distance to the nearest Voronoi edge in the ground plane, and that cell's id
            float VoronoiEdge(float2 x, out float2 cellId)
            {
                float2 n = floor(x), f = frac(x);
                float2 mg = 0, mr = 0;
                float md = 8.0;
                [unroll] for (int j = -1; j <= 1; j++)
                [unroll] for (int i = -1; i <= 1; i++)
                {
                    float2 g = float2(i, j);
                    float2 o = float2(Hash12(n + g), Hash12(n + g + 19.3));
                    float2 r = g + o - f;
                    float d = dot(r, r);
                    if (d < md) { md = d; mr = r; mg = g; }
                }
                cellId = n + mg;
                md = 8.0;
                [unroll] for (int j2 = -1; j2 <= 1; j2++)
                [unroll] for (int i2 = -1; i2 <= 1; i2++)
                {
                    float2 g = mg + float2(i2, j2);
                    float2 o = float2(Hash12(n + g), Hash12(n + g + 19.3));
                    float2 r = g + o - f;
                    if (dot(mr - r, mr - r) > 0.00001) md = min(md, dot(0.5 * (mr + r), normalize(r - mr)));
                }
                return md;
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float z0 = AL_TIME * _Speed;
                float3 ro = float3(0.0 + sin(AL_TIME * 0.1) * 0.25, 0.75, z0);

                // canopy sky
                float3 sky = lerp(float3(0.02, 0.05, 0.06), float3(0.08, 0.03, 0.12), saturate(rd.y));
                float2 cp = rd.xz / max(rd.y, 0.08);
                float wave = sin(cp.x * 1.5 + Fbm3(float3(cp * 0.6, AL_TIME * 0.1)) * 6.0 + AL_TIME * 0.4);
                sky += Spectrum(cp.x * 0.05 + AL_TIME * 0.03 + wave * 0.1) * pow(0.5 + 0.5 * wave, 8.0) * 0.25 * saturate(rd.y * 3.0);
                float3 col = sky;
                float3 fog = float3(0.03, 0.08, 0.09);

                float t = 0.02, mat = 0, ch = 0;
                bool hit = false;
                int steps = 0;
                float3 glow = 0;
                [loop] for (steps = 0; steps < 120; steps++)
                {
                    float3 p = ro + rd * t;
                    float d = Map(p, mat, ch);
                    if (mat > 2.5) glow += _Gill.rgb * exp(-max(d, 0.0) * 20.0) * 0.01;
                    if (d < 0.001 * t) { hit = true; break; }
                    t += d * 0.6;
                    if (t > 40.0) break;
                }
                if (hit)
                {
                    float3 p = ro + rd * t;
                    float3 n = Normal(p, 0.001 + 0.0005 * t);
                    float ao = saturate(1.0 - steps / 120.0);
                    float3 hue = Spectrum(ch * 0.7 + AL_TIME * 0.02 * (1.0 + AL_TRIP * 2.0));
                    float diff = saturate(dot(n, normalize(float3(0.2, 1.0, 0.3)))) * 0.6 + 0.2;
                    float rim = pow(1.0 - saturate(dot(n, -rd)), 3.0);
                    if (mat < 0.5)
                    {
                        float2 cid;
                        float e = VoronoiEdge(p.xz * 1.2, cid);
                        float pulse = 0.5 + 0.5 * sin(length(p.xz - ro.xz) * 2.0 - AL_TIME * 3.0 + Hash12(cid) * 6.0);
                        col = float3(0.03, 0.025, 0.03) * diff + _Glow.rgb * exp(-e * 30.0) * (0.25 + pulse * 0.9) * (1.0 + AL_PULSE);
                    }
                    else if (mat < 1.5)
                    {
                        col = float3(0.75, 0.7, 0.62) * diff * ao * 0.5 + _Glow.rgb * rim * 0.3;
                    }
                    else if (mat < 2.5)
                    {
                        float spots = smoothstep(0.62, 0.66, Noise3(p * 3.0 + ch * 10.0));
                        float3 capCol = lerp(hue * 0.7, float3(1.0, 0.95, 0.85), spots * 0.8);
                        col = capCol * diff * ao + rim * hue * 0.8 + hue * 0.15 * (0.5 + 0.5 * sin(AL_TIME * 1.1 + ch * 20.0));
                    }
                    else
                    {
                        float ang = atan2(p.z - (floor(p.z / _Cell) + 0.5) * _Cell, p.x - (floor(p.x / _Cell) + 0.5) * _Cell);
                        float lines = pow(0.5 + 0.5 * cos(ang * 60.0), 4.0);
                        col = _Gill.rgb * (0.3 + lines * 0.9) * (0.8 + 0.4 * sin(AL_TIME * 2.0 + ch * 9.0));
                    }
                    col = lerp(col, fog, 1.0 - exp(-t * 0.06));
                }
                col += glow;

                // drifting spores
                float3 g = rd * 45.0 + float3(0, -AL_TIME * 0.6, AL_TIME * 0.3);
                float sh = Hash13(floor(g));
                col += _Glow.rgb * step(0.94, sh) * exp(-dot(frac(g) - 0.5, frac(g) - 0.5) * 120.0) * 0.6;

                col += PulseRing(rd, float3(0, 0, 1)) * _Glow.rgb * 0.4;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
