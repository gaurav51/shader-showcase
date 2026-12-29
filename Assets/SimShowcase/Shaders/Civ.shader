// The island of Civ.compute. In order: the land, everything built, the forest, fire and smoke, then
// sea and sky and haze, then a lens that makes it look like a model on a table. The last three
// passes are the sun's view, for shadows.
Shader "SimShowcase/Civ"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "SimCommon.hlsl"
        #include "CivCommon.hlsl"

        float3 _EyeO, _EyeX, _EyeY, _EyeZ;       // camera; X and Y reach the picture's edge
        float4x4 _Clip, _ViewClip, _LightClip;
        float3 _Key, _KeyCol, _Sun, _Zenith, _Horizon, _Ember;
        float _Scale, _Texel;
        TEXTURE2D_SHADOW(_ShadowMap);
        SAMPLER_CMP(sampler_LinearClampCompare);

        StructuredBuffer<Part> _Parts;
        StructuredBuffer<Tree> _TreesIn;
        StructuredBuffer<Sprite> _Sprites;

        float Shadow(float3 p, float3 n)
        {
            p += n * _Texel * 1.6 + _Key * _Texel;
            float4 c = mul(_LightClip, float4(p, 1.0));
            float2 uv = c.xy * 0.5 + 0.5;
            #if UNITY_UV_STARTS_AT_TOP
            uv.y = 1.0 - uv.y;
            #endif
            if (any(uv < 0.002) || any(uv > 0.998)) return 1.0;
            const float e = 1.1 / 4096.0;
            float s = SAMPLE_TEXTURE2D_SHADOW(_ShadowMap, sampler_LinearClampCompare, float3(uv, c.z));
            s += SAMPLE_TEXTURE2D_SHADOW(_ShadowMap, sampler_LinearClampCompare, float3(uv + float2(e, e * 0.4), c.z));
            s += SAMPLE_TEXTURE2D_SHADOW(_ShadowMap, sampler_LinearClampCompare, float3(uv + float2(-e * 0.4, e), c.z));
            s += SAMPLE_TEXTURE2D_SHADOW(_ShadowMap, sampler_LinearClampCompare, float3(uv + float2(-e, -e * 0.4), c.z));
            s += SAMPLE_TEXTURE2D_SHADOW(_ShadowMap, sampler_LinearClampCompare, float3(uv + float2(e * 0.4, -e), c.z));
            return s * 0.2;
        }

        float Overcast(float2 p) { return smoothstep(0.50, 0.68, NoiseAt(p / 420.0 + _T * float2(0.006, 0.003)).x + 0.22 * (NoiseAt(p / 95.0 - _T * 0.006).y - 0.5)); }

        // colour of the light people make, by age
        float3 Lamp() { return lerp(float3(1.0, 0.44, 0.13), lerp(float3(1.0, 0.70, 0.40), float3(0.62, 0.86, 1.0), smoothstep(4.8, 5.4, _Age)), smoothstep(3.6, 4.3, _Age)); }

        float3 Light(float3 p, float3 n, float ao)
        {
            float sun = saturate(dot(n, _Key));
            float3 c = _KeyCol * sun * (sun > 0.0 ? Shadow(p, n) : 0.0) * (1.0 - 0.55 * Overcast(p.xz + _Key.xz / _Key.y * (60.0 - p.y)));
            c += _Around.rgb * (0.60 + 0.40 * n.y) * ao;
            float above = max(p.y - GroundAt(p.xz).x, 0.0);
            return c + Lamp() * RealmAt(p.xz).z * _Night * 0.42 * exp(-above * 0.55);
        }

        float3 Sky(float3 d)
        {
            float3 c = lerp(_Horizon, _Zenith, pow(saturate(d.y), 0.45));
            float toward = dot(d, _Sun);
            c += _Ember * exp(-max(d.y, 0.0) * 5.0) * (0.25 + 1.3 * pow(saturate(toward * 0.5 + 0.5), 4.0));
            float day = saturate(_Horizon.b * 1.3 - 0.1);
            c += float3(1.0, 0.72, 0.42) * (pow(saturate(toward), 28.0) * 0.35 + smoothstep(0.9993, 0.9997, toward) * 22.0) * smoothstep(-0.06, 0.05, _Sun.y);
            float3 q = d * 90.0, cell = floor(q);
            float4 h = Hash4(uint(int(cell.x) + 512) + uint(int(cell.y) + 512) * 1033u + uint(int(cell.z) + 512) * 7919u);
            c += smoothstep(0.16, 0.0, length(frac(q) - 0.2 - 0.6 * h.xyz)) * step(0.88, h.w) * (1.0 - day) * _Night * saturate(d.y * 4.0) * 1.3;
            return c;
        }

        struct Full { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

        Full FullVert(uint id : SV_VertexID)
        {
            Full o;
            o.positionCS = GetFullScreenTriangleVertexPosition(id);
            o.uv = GetFullScreenTriangleTexCoord(id);
            return o;
        }

        // ------------------------------------------------------------ shapes

        float3 LandPoint(uint id)
        {
            float2 p = float2(id % 512u, id / 512u) * (MAP / 511.0);
            return float3(p.x, GroundAt(p).x, p.y);
        }

        // a box with a roof: four walls, then two slopes and two gables
        void Block(uint v, Part P, out float3 pos, out float3 n, out float3 uv)
        {
            float2 e = P.b.xz * 0.5;
            float H = P.b.y, R = P.b.w, ridge = P.c.y;
            float3 q;
            if (v < 24u)
            {
                uint c = v % 6u;
                float2 a = float2(c == 1u || c == 2u || c == 4u, c == 2u || c == 4u || c == 5u);
                uint f = v / 6u;
                float2 d = f == 0u ? float2(1, 0) : f == 1u ? float2(0, 1) : f == 2u ? float2(-1, 0) : float2(0, -1);
                float2 side = float2(-d.y, d.x), xz = (d + side * (a.x * 2.0 - 1.0)) * e;
                q = float3(xz.x, a.y * H, xz.y);
                n = float3(d.x, 0.0, d.y);
                uv = float3((a.x - 0.5) * 2.0 * length(side * e), a.y * H, 0.0);
            }
            else
            {
                v -= 24u;
                float over = R > 0.05 && P.c.x < 4.0 ? 1.10 : 1.0;
                e *= over;
                float low = H - (over - 1.0) * R;
                float x = P.b.x * 0.5 * ridge * over, turn = 1.0;
                if ((v >= 6u && v < 12u) || v >= 15u) turn = -1.0;
                if (v < 12u)
                {
                    uint c = v % 6u;
                    q = c == 0u || c == 3u ? float3(-e.x, low, e.y) : c == 1u ? float3(e.x, low, e.y) : c == 2u || c == 4u ? float3(x, H + R, 0.0) : float3(-x, H + R, 0.0);
                    n = normalize(float3(0.0, e.y, R));
                    uv = float3(q.x, c == 2u || c == 4u || c == 5u ? 1.0 : 0.0, 1.0);
                }
                else
                {
                    uint c = v % 3u;
                    q = c == 0u ? float3(e.x, low, e.y) : c == 1u ? float3(e.x, low, -e.y) : float3(x, H + R, 0.0);
                    n = normalize(float3(R, e.x * (1.0 - ridge) + 1e-4, 0.0));
                    uv = float3(q.z, q.y, ridge > 0.95 ? 0.0 : 1.0);
                }
                q.xz *= turn; n.xz *= turn;
            }
            float s, c0;
            sincos(P.a.w, s, c0);
            pos = P.a.xyz + float3(c0 * q.x - s * q.z, q.y, s * q.x + c0 * q.z);
            n = float3(c0 * n.x - s * n.z, n.y, s * n.x + c0 * n.z);
        }

        // five sides, three bands: a fir or a round crown
        void Leaves(uint v, Tree t, out float3 pos, out float3 n)
        {
            static const float2 FIR[4] = { float2(0.10, 0.08), float2(0.42, 0.20), float2(0.23, 0.58), float2(0.0, 1.08) };
            static const float2 OAK[4] = { float2(0.13, 0.12), float2(0.46, 0.42), float2(0.34, 0.76), float2(0.0, 0.92) };
            uint side = v / 15u, k = v % 15u, c = k % 6u, band = k / 6u;
            uint up = c == 2u || c == 4u || c == 5u ? 1u : 0u, right = c == 1u || c == 2u || c == 4u ? 1u : 0u;
            uint ring = band + up;
            float2 r = t.b.y > 0.5 ? FIR[ring] : OAK[ring];
            float a = t.b.z + float(side + right) * TAU / 5.0;
            float3 d = float3(cos(a), 0.0, sin(a));
            float size = t.a.w;
            pos = t.a.xyz + (d * r.x * (0.9 + 0.2 * frac(t.b.x * 7.0)) + float3(0.0, r.y, 0.0)) * size;
            n = normalize(d * (r.x + 0.10) + float3(0.0, (r.y - 0.42) * 0.9, 0.0));
        }
        ENDHLSL

        // 0: the land. Alpha holds the distance, for the sea and the haze.
        Pass
        {
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Varyings { float4 positionCS : SV_POSITION; float3 pos : TEXCOORD0; };

            Varyings vert(uint id : SV_VertexID)
            {
                Varyings o;
                o.pos = LandPoint(id);
                o.positionCS = mul(_Clip, float4(o.pos, 1.0));
                return o;
            }

            float3 Fields(float2 p, float2 dx)
            {
                float2 big = floor(p / 23.0 + (NoiseAt(p / 300.0).xy - 0.5) * 1.6);          // every few fields the pattern turns
                float4 h = Hash4(uint(int(big.x) + 64) * 131u + uint(int(big.y) + 64));
                float s, c;
                sincos(h.x * 1.57, s, c);
                float2 q = float2(c * p.x - s * p.y, s * p.x + c * p.y) / float2(3.4 + 2.0 * h.y, 2.1 + 1.6 * h.z), id = floor(q), f = frac(q);
                float4 g = Hash4(uint(int(id.x) + 4096) * 911u + uint(int(id.y) + 4096) * 7u + uint(h.w * 99.0));
                float season = frac(g.x + _T * 0.05);
                float3 green = lerp(float3(0.10, 0.22, 0.035), float3(0.24, 0.34, 0.06), g.y), gold = lerp(float3(0.62, 0.42, 0.10), float3(0.50, 0.40, 0.16), g.z), soil = float3(0.20, 0.12, 0.065);
                float3 col = season < 0.45 ? lerp(soil, green, smoothstep(0.0, 0.25, season)) : season < 0.85 ? lerp(green, gold, smoothstep(0.45, 0.62, season)) : lerp(gold, soil, smoothstep(0.85, 0.9, season));
                float rows = abs(frac(f.x * 11.0) - 0.5) * 2.0, sharp = saturate(1.0 - length(dx) * 6.0);
                col *= 1.0 - 0.30 * sharp * smoothstep(0.45, 0.8, rows);
                float edge = min(min(f.x, 1.0 - f.x) * 1.4, min(f.y, 1.0 - f.y));
                return lerp(col * 0.55 + float3(0.02, 0.04, 0.01), col, smoothstep(0.02, 0.07, edge));
            }

            float4 frag(Varyings i) : SV_Target
            {
                float2 p = i.pos.xz, uv = p / MAP;
                float4 g = GroundAt(p), nm = _Normal.SampleLevel(sampler_LinearClamp, uv, 0), realm = RealmAt(p);
                float3 n = normalize(nm.xyz);
                float d = length(i.pos - _EyeO), near = saturate(1.5 - d / 110.0);
                float2 dx = fwidth(p);
                float a = NoiseAt(p / 83.0).x, b = NoiseAt(p / 29.0).y, fine = NoiseAt(p / 7.0).z, mid = NoiseAt(p / 37.0).z;
                float bump = lerp(0.12, 0.5, saturate(g.x / 20.0));
                n = normalize(n + float3(NoiseAt((p + float2(0.12, 0)) / 9.0).x - NoiseAt((p - float2(0.12, 0)) / 9.0).x, 0.0, NoiseAt((p + float2(0, 0.12)) / 9.0).x - NoiseAt((p - float2(0, 0.12)) / 9.0).x) * bump * 3.0 * near);

                float3 grass = lerp(float3(0.085, 0.150, 0.030), float3(0.185, 0.220, 0.055), smoothstep(0.3, 0.7, a));
                grass = lerp(grass, float3(0.27, 0.235, 0.095), saturate((0.58 - g.z) * 1.8) * 0.7);
                grass *= 0.72 + 0.30 * b + 0.30 * fine;
                float3 c = lerp(grass, float3(0.075, 0.115, 0.035), smoothstep(0.25, 0.8, g.w) * (1.0 - realm.y) * 0.85);
                float3 rock = lerp(float3(0.20, 0.18, 0.165), float3(0.40, 0.36, 0.32), saturate(b * 0.7 + mid * 0.6 - 0.15)) * (0.65 + 0.7 * nm.w);
                rock *= 0.90 + 0.10 * sin(i.pos.y * 0.9 + a * 26.0 + b * 7.0);
                float bare = smoothstep(0.80, 0.66, nm.y + (b - 0.5) * 0.16) + smoothstep(20.0, 30.0, g.x + (a - 0.5) * 16.0);
                c = lerp(c, rock, saturate(bare));
                float snow = smoothstep(22.0, 26.0, g.x + (b - 0.5) * 9.0 + (nm.w - 0.5) * -5.0) * smoothstep(0.42, 0.60, nm.y + (b - 0.5) * 0.2);
                c = lerp(c, float3(0.86, 0.90, 0.96), snow);
                float3 sand = lerp(float3(0.66, 0.55, 0.36), float3(0.78, 0.68, 0.47), fine);
                c = lerp(sand, c, smoothstep(0.42, 0.80, g.x + (b - 0.5) * 0.35));

                c = lerp(c, Fields(p, dx), smoothstep(0.25, 0.6, realm.y) * (1.0 - smoothstep(0.1, 0.4, realm.x)) * step(0.4, g.x));

                // town ground: trodden earth, then cobbles, then asphalt with its streets drawn in
                float town = smoothstep(0.08, 0.55, realm.x), glow = 0.0;
                int own = int(_Owner.Load(int3(p, 0)));
                if (own >= 0 && town > 0.0)
                {
                    Town t = _Towns[own];
                    float tech = t.b.x, s, k;
                    sincos(-t.a.w, s, k);
                    float2 q = p - t.a.xy;
                    q = float2(k * q.x - s * q.y, s * q.x + k * q.y);
                    float2 street = abs(q - float2(5.0, 6.0) * round((q - float2(0.0, 2.0)) / float2(5.0, 6.0)) - float2(0.0, 2.0));
                    float way = 1.0 - smoothstep(0.34, 0.46, min(street.x, street.y));
                    float3 dirt = float3(0.34, 0.25, 0.155) * (0.75 + 0.5 * fine), cobble = float3(0.36, 0.33, 0.29) * (0.55 + 0.6 * NoiseAt(p / 3.0).w), tar = lerp(float3(0.27, 0.27, 0.26), float3(0.085, 0.09, 0.10), way);
                    float3 pave = lerp(dirt, lerp(cobble, tar, smoothstep(2.9, 3.9, tech)), smoothstep(1.4, 2.4, tech));
                    pave = lerp(pave, lerp(float3(0.13, 0.20, 0.06), float3(0.34, 0.37, 0.40), way), smoothstep(4.9, 5.5, tech) * 0.9);   // gardens between the towers
                    float wild = saturate(_Age - 6.05) * 1.3;
                    pave = lerp(pave, float3(0.10, 0.16, 0.04) * (0.7 + 0.6 * fine), saturate(wild * 1.6 - fine));
                    c = lerp(c, pave, town);
                    glow = way * town * smoothstep(3.7, 4.4, tech) * (1.0 - saturate(wild * 2.0));
                }

                float road = RoadAt(p, _T);
                float wide = lerp(0.24, 0.52, smoothstep(0.5, 3.5, _Age)), blur = 0.10 + dx.x * 0.5;
                float on = 1.0 - smoothstep(wide - blur, wide + blur, road);
                float3 paved = lerp(float3(0.42, 0.32, 0.20), lerp(float3(0.44, 0.41, 0.36), float3(0.13, 0.13, 0.14), smoothstep(3.6, 4.2, _Age)), smoothstep(1.7, 2.6, _Age));
                paved = lerp(paved, float3(0.62, 0.60, 0.48), smoothstep(0.07, 0.03, road) * near * smoothstep(3.9, 4.3, _Age));
                float gone = saturate((_Age - 6.1) * 1.5);
                c = lerp(c, paved, on * (1.0 - gone * saturate(0.5 + fine)));
                float rail = smoothstep(0.30, 0.20, abs(road - 0.95)) * smoothstep(3.0, 3.2, _Age) * smoothstep(5.2, 5.0, _Age) * (1.0 - town);
                c = lerp(c, float3(0.20, 0.17, 0.14), rail * 0.6);
                c = lerp(c, float3(0.035, 0.028, 0.025) * (0.6 + fine), saturate(realm.w * 1.5) * 0.9);

                float ao = lerp(0.55, 1.0, saturate(nm.w * 1.6)) * (1.0 - 0.45 * town * smoothstep(0.9, 2.0, _Age));
                float3 lit = c * Light(i.pos, n, ao);
                lit += Lamp() * _Night * (glow * lerp(0.85, 0.22, smoothstep(4.9, 5.3, _Age)) + on * smoothstep(3.8, 4.3, _Age) * (1.0 - gone) * 0.55 * smoothstep(0.55, 0.0, abs(NoiseAt(p / 11.0).z - 0.5) * 2.0));
                lit += float3(3.0, 0.7, 0.08) * smoothstep(0.62, 0.95, realm.w) * smoothstep(0.35, 0.65, fine);         // embers in the crater

                // rivers are painted on the land they cut
                float wet = smoothstep(0.10, -0.12, g.y) * step(0.0, g.x);
                if (wet > 0.0)
                {
                    float3 v = normalize(i.pos - _EyeO);
                    float2 drift = _T * float2(0.02, 0.014);
                    float3 wn = normalize(float3(NoiseAt(p / 8.0 + drift).x - 0.5, 2.6, NoiseAt(p / 8.0 - drift).y - 0.5));
                    float3 r = reflect(v, wn);
                    r.y = abs(r.y);
                    float f = 0.04 + 0.96 * pow(1.0 - saturate(dot(-v, wn)), 5.0);
                    float3 water = lerp(float3(0.10, 0.17, 0.13), float3(0.020, 0.085, 0.10), smoothstep(0.0, -0.8, g.y)) * (Light(i.pos, float3(0, 1, 0), 1.0)) + Sky(r) * f;
                    water += _KeyCol * pow(saturate(dot(r, _Key)), 260.0) * 6.0 * Shadow(i.pos, n);
                    water += saturate(1.0 - nm.y * 1.03) * 3.0 * fine * _Around.rgb;                       // white where it falls
                    lit = lerp(lit, water, wet * (1.0 - snow * 0.7));
                }
                return float4(lit, d);
            }
            ENDHLSL
        }

        // 1: everything built
        Pass
        {
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Varyings { float4 positionCS : SV_POSITION; float3 pos : TEXCOORD0; float3 n : TEXCOORD1; float3 uv : TEXCOORD2; nointerpolation float4 look : TEXCOORD3; nointerpolation float3 size : TEXCOORD4; };

            Varyings vert(uint v : SV_VertexID, uint id : SV_InstanceID)
            {
                Part P = _Parts[id];
                Varyings o;
                Block(v, P, o.pos, o.n, o.uv);
                o.positionCS = mul(_Clip, float4(o.pos, 1.0));
                o.look = float4(P.c.x, P.c.z, P.c.w, P.b.y);
                o.size = P.b.xyw;
                return o;
            }

            // openings in a wall: x how much of this pixel is glass, y which window, z 1 when they are too small to see
            float3 Panes(float2 uv, float2 cell, float2 open)
            {
                float2 q = uv / cell, f = abs(frac(q) - 0.5) * 2.0, w = max(fwidth(q), 1e-4) * 2.0;
                float2 m = smoothstep(open + w * 0.5, open - w * 0.5, f);
                float blur = saturate(max(w.x, w.y) * 0.9 - 0.5);
                float2 id = floor(q);
                if (blur > 0.6) id = floor(q / float2(2.0, 3.0)) + 900.0;                  // too small to tell apart: whole floors instead
                return float3(lerp(m.x * m.y, open.x * open.y, blur), Hash4(uint(int(id.x) + 256) + uint(int(id.y) + 16) * 517u).x, blur);
            }

            float4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.n), v = normalize(i.pos - _EyeO);
                float2 uv = i.uv.xy;
                bool top = i.uv.z > 0.5;
                int kind = int(i.look.x + 0.5);
                float4 h = Hash4(uint(i.look.y * 65521.0) + 7u);
                float grain = NoiseAt(i.pos.xz / 5.0 + i.pos.y * 0.13).z, fine = 0.86 + 0.28 * grain;
                float3 c = 0.5, glow = 0.0;
                float gloss = 0.0;
                float3 win = 0.0;
                float lamps = saturate(_Night * 1.25), gone = saturate((_Age - 6.0) * 2.2);
                float awake = h.x < gone ? 0.0 : 1.0;
                [branch] if (kind == 0) c = (top ? lerp(float3(0.42, 0.30, 0.13), float3(0.56, 0.44, 0.22), h.y) * (0.7 + 0.5 * frac(uv.x * 9.0 + grain)) : float3(0.30, 0.19, 0.10)) * fine;
                else if (kind == 1)
                {
                    c = lerp(float3(0.70, 0.55, 0.36), float3(0.90, 0.84, 0.72), h.y) * fine;
                    if (top) c *= 0.86; else win = Panes(uv - float2(0.0, 0.10), float2(0.34, 0.42), float2(0.34, 0.42));
                    c *= 1.0 - 0.75 * win.x;
                }
                else if (kind == 2)
                {
                    float3 tile = h.z < 0.62 ? lerp(float3(0.50, 0.14, 0.06), float3(0.66, 0.28, 0.12), h.w) : h.z < 0.82 ? float3(0.20, 0.24, 0.30) : float3(0.36, 0.24, 0.14);
                    c = top ? tile * (0.80 + 0.32 * frac(uv.y * 6.0)) * fine : lerp(float3(0.82, 0.76, 0.64), float3(0.74, 0.60, 0.42), h.x) * fine;
                    if (!top)
                    {
                        float2 beam = abs(frac(uv / float2(0.30, 0.36)) - 0.5);
                        c = lerp(c, float3(0.19, 0.115, 0.065), smoothstep(0.40, 0.45, max(beam.x, beam.y)) * step(h.y, 0.6) * saturate(1.4 - fwidth(uv.x) * 9.0));
                        win = Panes(uv - float2(0.0, 0.02), float2(0.30, 0.36), float2(0.42, 0.46));
                        c *= 1.0 - 0.7 * win.x;
                    }
                }
                else if (kind == 3)
                {
                    float3 brick = lerp(float3(0.34, 0.115, 0.07), float3(0.46, 0.24, 0.15), h.y);
                    c = top ? lerp(float3(0.15, 0.155, 0.17), float3(0.24, 0.20, 0.18), h.z) * fine : brick * (0.78 + 0.35 * step(0.18, frac(uv.y * 13.0))) * fine;
                    if (!top && i.size.x > 0.3) { win = Panes(uv, float2(0.23, 0.33), float2(0.46, 0.56)); c = lerp(c, 0.035, win.x); }
                    if (i.look.w > 2.3 && !top) c *= 1.0 - 0.6 * smoothstep(0.7, 1.0, uv.y / i.look.w);        // soot
                }
                else if (kind == 4 || kind == 5)
                {
                    float3 tint = kind == 4 ? lerp(float3(0.10, 0.16, 0.22), float3(0.14, 0.20, 0.19), h.y) : lerp(float3(0.62, 0.58, 0.52), float3(0.40, 0.38, 0.37), h.y);
                    c = tint;
                    if (n.y > 0.5) c = float3(0.30, 0.30, 0.31) * fine;
                    else { win = Panes(uv, kind == 4 ? float2(0.135, 0.21) : float2(0.17, 0.26), kind == 4 ? float2(0.82, 0.72) : float2(0.56, 0.54)); c = lerp(c, float3(0.035, 0.05, 0.065), win.x); gloss = win.x * 0.85; }
                }
                else if (kind == 6)
                {
                    c = lerp(float3(0.72, 0.75, 0.77), h.x < 0.35 ? float3(0.24, 0.34, 0.42) : h.x < 0.5 ? float3(0.62, 0.50, 0.36) : float3(0.50, 0.58, 0.64), h.y) * (0.94 + 0.1 * grain);
                    gloss = 0.35;
                    if (!top && n.y < 0.5 && i.look.w > 0.3)
                    {
                        win = Panes(uv, float2(0.24, 0.17), float2(0.88, 0.46));
                        c = lerp(c, float3(0.04, 0.075, 0.10), win.x);
                        gloss = lerp(0.35, 0.95, win.x);
                        float edge = i.size.x * 0.5 - abs(uv.x);
                        glow += lerp(float3(0.10, 0.85, 1.0), float3(0.75, 0.30, 1.0), step(0.72, h.z)) * smoothstep(0.045, 0.02, edge) * saturate(1.5 - fwidth(uv.x) * 9.0) * (0.12 + 1.9 * lamps) * awake * (1.0 - gone);
                    }
                    else if (top && i.size.z > 0.6) glow += float3(0.10, 0.75, 1.0) * 0.5 * lamps * smoothstep(0.5, 1.0, uv.y) * (1.0 - gone);
                }
                else if (kind == 7) { c = lerp(float3(0.50, 0.47, 0.42), float3(0.66, 0.62, 0.54), h.y) * (0.72 + 0.4 * grain) * (0.86 + 0.14 * step(0.12, frac(i.pos.y * 4.0))); if (top) c = lerp(c * 0.6, float3(0.20, 0.27, 0.34), 0.7); else win = Panes(uv, float2(0.55, 0.85), float2(0.20, 0.44)) * float3(step(1.0, i.size.y), 1.0, 1.0); c *= 1.0 - 0.7 * win.x; }
                else if (kind == 8) c = lerp(float3(0.22, 0.125, 0.065), float3(0.46, 0.27, 0.15), h.y) * fine;
                else if (kind == 9) c = h.z < 0.25 ? float3(0.70, 0.20, 0.13) : float3(0.90, 0.86, 0.76);
                else if (kind == 10) { c = float3(0.055, 0.06, 0.07); gloss = 0.3; }
                else if (kind == 11) { c = 0.6; glow = float3(0.30, 0.90, 1.2) * (0.25 + 0.9 * _Night) * (1.0 - gone * 0.85); }
                else if (kind == 12) { c = float3(0.95, 0.62, 0.16); gloss = 0.4; }
                else if (kind == 14) c = top || n.y > 0.5 ? lerp(float3(0.10, 0.26, 0.05), float3(0.26, 0.40, 0.10), grain) : float3(0.72, 0.75, 0.74);
                else { float3 p = saturate(abs(frac(h.y + float3(0.0, 0.667, 0.333)) * 6.0 - 3.0) - 1.0); c = lerp(float3(0.75, 0.74, 0.72), p * 0.7 + 0.05, h.z > 0.45 ? 0.8 : 0.08); gloss = 0.25; }

                // someone is home. Early windows are few and dim; later ones fill the towers.
                float busy = kind < 3 || kind == 7 ? 0.45 : kind == 3 ? 0.55 : kind == 6 ? 0.28 + 0.25 * h.x : 0.55;
                float lit = step(win.y * 0.7 + frac(win.y * 91.0 + h.w) * 0.3, busy);
                lit = lerp(lit, busy, win.z * 0.6);
                float3 warm = kind < 4 || kind == 7 ? float3(1.0, 0.50, 0.16) : lerp(float3(1.0, 0.72, 0.40), float3(0.70, 0.88, 1.0), step(0.70, frac(win.y * 37.0 + h.x)));
                glow += warm * win.x * lit * lamps * awake * (kind < 4 || kind == 7 ? 1.5 : kind == 6 ? 1.35 : 1.8) * step(i.look.z, 0.0);

                float wild = saturate((_Age - 6.05) * 1.2);                          // ivy
                c = lerp(c, float3(0.11, 0.18, 0.045) * (0.6 + 0.8 * grain), smoothstep(0.0, 0.25, wild * (0.75 + 0.5 * n.y) - NoiseAt(i.pos.xz / 14.0 + i.pos.y * 0.045).x * 0.9) * (kind == 11 ? 0.0 : 1.0));
                float fire = saturate(i.look.z * 2.0);
                c = lerp(c, 0.02, saturate(i.look.z * 3.0) * 0.85);
                glow += float3(3.0, 0.75, 0.10) * fire * smoothstep(0.5, 0.75, NoiseAt(float2(i.pos.x + i.pos.z, i.pos.y * 0.7 - _T * 1.2) / 6.0).x);

                float above = i.pos.y - GroundAt(i.pos.xz).x;
                float crowd = RealmAt(i.pos.xz).x;
                float ao = lerp(1.0, saturate(0.42 + above * 0.34), crowd * 0.9);
                float3 col = c * Light(i.pos, n, ao);
                if (gloss > 0.0)
                {
                    float3 r = reflect(v, n);
                    float f = gloss * (0.10 + 0.90 * pow(1.0 - saturate(-dot(v, n)), 4.0));
                    col = lerp(col, Sky(float3(r.x, abs(r.y), r.z)) * (r.y < 0.0 ? 0.35 : 1.0), f * (0.4 + 0.6 * ao));
                    col += _KeyCol * pow(saturate(dot(r, _Key)), 90.0) * gloss * 1.6 * Shadow(i.pos, n);
                }
                return float4(col + glow, length(i.pos - _EyeO));
            }
            ENDHLSL
        }

        // 2: the forest
        Pass
        {
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Varyings { float4 positionCS : SV_POSITION; float3 pos : TEXCOORD0; float3 n : TEXCOORD1; float3 col : TEXCOORD2; float up : TEXCOORD3; };

            Varyings vert(uint v : SV_VertexID, uint id : SV_InstanceID)
            {
                Tree t = _TreesIn[id];
                Varyings o;
                Leaves(v, t, o.pos, o.n);
                o.positionCS = mul(_Clip, float4(o.pos, 1.0));
                o.up = (o.pos.y - t.a.y) / t.a.w;
                float turn = NoiseAt(t.a.xz / 190.0).y + (t.b.x - 0.5) * 0.5;
                float3 oak = lerp(float3(0.085, 0.155, 0.030), float3(0.20, 0.25, 0.045), smoothstep(0.3, 0.7, turn));
                oak = lerp(oak, float3(0.36, 0.20, 0.035), smoothstep(0.76, 0.92, turn));
                o.col = (t.b.y > 0.5 ? lerp(float3(0.030, 0.085, 0.045), float3(0.065, 0.125, 0.055), t.b.x) : oak);
                o.col = lerp(o.col, float3(0.75, 0.80, 0.85), smoothstep(17.0, 26.0, t.a.y) * 0.5 * o.up);
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.n);
                float3 col = i.col * (0.75 + 0.5 * NoiseAt(i.pos.xz / 6.0 + i.pos.y * 0.1).z) * Light(i.pos, n, 0.40 + 0.6 * i.up);
                return float4(col, length(i.pos - _EyeO));
            }
            ENDHLSL
        }

        // 3: fire, smoke, lamps. Leaves the distance in alpha alone.
        Pass
        {
            ZWrite Off
            ZTest LEqual
            Blend One OneMinusSrcAlpha
            ColorMask RGB

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; nointerpolation float4 col : TEXCOORD1; float2 grain : TEXCOORD2; };

            Varyings vert(uint v : SV_VertexID, uint id : SV_InstanceID)
            {
                Sprite s = _Sprites[id];
                float2 q = float2(v == 1u || v == 2u || v == 4u, v == 2u || v == 4u || v == 5u) * 2.0 - 1.0;
                float3 x = normalize(_EyeX), y = normalize(_EyeY);
                float d = max(dot(s.a.xyz - _EyeO, _EyeZ), 0.01), tiny = d * 0.0016;           // never thinner than a pixel, only fainter
                float size = max(s.a.w * 0.5, tiny);
                Varyings o;
                float3 p = s.a.xyz + (x * q.x + y * q.y) * size - _EyeZ * min(size * 0.4, 1.0);
                o.positionCS = mul(_Clip, float4(p, 1.0));
                o.uv = q;
                o.col = s.b * min(1.0, s.a.w * 0.5 / tiny) * saturate(d * 0.25 - 0.3);
                o.grain = s.a.xz * 0.05 + q * 0.09 + s.a.y * 0.02;
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float r = dot(i.uv, i.uv);
                float a = saturate(1.0 - r);
                a *= a;
                if (i.col.a > 0.0) a = saturate(a * (0.55 + 1.3 * (NoiseAt(i.grain).x - 0.15)) * 1.2);
                return i.col * a;
            }
            ENDHLSL
        }

        // 4: sea, sky, clouds and haze
        Pass
        {
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma vertex FullVert
            #pragma fragment frag

            Texture2D<float4> _Scene;

            float3 Clouds(float3 back, float3 ro, float3 rd, float far)
            {
                if (_Scale < 90.0) return back;
                for (int k = 0; k < 4; k++)                       // four slices are enough from far away
                {
                    float t = (58.0 - k * 2.2 - ro.y) / rd.y;
                    if (rd.y > 0.0) t = (51.4 + k * 2.2 - ro.y) / rd.y;
                    if (t < 0.0 || t > far || t > 1500.0) continue;
                    float2 p = ro.xz + rd.xz * t;
                    float want = 0.585 + 0.028 * k - 0.05 * smoothstep(150.0, 340.0, length(p - 256.0));
                    float c = NoiseAt(p / 420.0 + _T * float2(0.006, 0.003)).x + 0.22 * (NoiseAt(p / 95.0 - _T * 0.006).y - 0.5) + 0.05 * (NoiseAt(p / 31.0).x - 0.5);
                    float a = smoothstep(want, want + 0.10, c) * 0.30 * smoothstep(0.85, 1.35, t / _Scale) * smoothstep(90.0, 170.0, _Scale) * smoothstep(1500.0, 500.0, t);
                    float3 lit = _Around.rgb * 0.75 + _KeyCol * (0.13 + 0.08 * (3 - k));
                    back = lerp(back, lit, a);
                }
                return back;
            }

            float4 frag(Full i) : SV_Target
            {
                float2 s = i.uv * 2.0 - 1.0;
                float3 rd = normalize(_EyeZ + _EyeX * s.x + _EyeY * s.y), ro = _EyeO;
                float4 b = _Scene.Load(int3(i.positionCS.xy, 0));
                float far = b.a;
                float3 col = b.rgb;
                float sea = rd.y < -1e-4 ? -ro.y / rd.y : 1e9;
                if (far > 1900.0) col = Sky(rd);
                [branch] if (sea < far)
                {
                    float3 p = ro + rd * sea;
                    bool open = any(p.xz < 1.0) || any(p.xz > MAP - 1.0);
                    float deep = open ? 18.0 : max(-GroundAt(p.xz).x, 0.0);
                    float calm = 1.0 / (1.0 + sea * 0.010);
                    float2 w = 0.0;
                    const float e = 0.0035;
                    for (int k = 0; k < 3; k++)
                    {
                        float2 q = p.xz / (k == 0 ? 71.0 : k == 1 ? 26.0 : 9.5) + _T * (k == 1 ? float2(-0.010, 0.012) : float2(0.009, 0.007)) * (1.0 + k * 0.7);
                        float o = NoiseAt(q).x;
                        w += float2(NoiseAt(q + float2(e, 0)).x - o, NoiseAt(q + float2(0, e)).x - o) / e * (k == 2 ? 0.016 * calm : 0.022);
                    }
                    float3 n = normalize(float3(-w.x, 1.0, -w.y));
                    float slant = max(-rd.y, 0.15);
                    float3 through = exp(-float3(0.62, 0.17, 0.135) * deep * (1.0 + 0.6 / slant));
                    float3 light = _KeyCol * saturate(_Key.y) * (1.0 - 0.55 * Overcast(p.xz + _Key.xz / _Key.y * 60.0)) + _Around.rgb;
                    float3 body = lerp(float3(0.010, 0.060, 0.095), float3(0.05, 0.34, 0.33), exp(-deep * 0.33)) * light * 0.55;
                    float3 under = open || far > 1900.0 ? body : lerp(body, col, through);

                    float3 r = reflect(rd, n);
                    r.y = max(r.y, 0.02);
                    r = normalize(r);
                    float3 mirror = Sky(r);
                    // walk the reflected ray across the picture; it finds the coast and its lights
                    float reach = _Scale * 0.9, last = 0.0;
                    float grain = frac(52.9829189 * frac(dot(i.positionCS.xy, float2(0.06711056, 0.00583715))));
                    [loop] for (int j = 0; j < 26; j++)
                    {
                        float u = (j + grain) / 26.0, t = reach * u * u + 0.05;
                        float3 q = p + r * t;
                        float4 c = mul(_ViewClip, float4(q, 1.0));
                        if (c.w < 0.1) break;
                        float2 at = c.xy / c.w * 0.5 + 0.5;
                        #if UNITY_UV_STARTS_AT_TOP
                        at.y = 1.0 - at.y;
                        #endif
                        if (any(at < 0.0) || any(at > 1.0)) break;
                        float4 hit = _Scene.SampleLevel(sampler_LinearClamp, at, 0);
                        float here = length(q - ro);
                        if (hit.a < here && hit.a > here - (t - last) * 2.0 - 2.0 && ro.y + (q.y - ro.y) / here * hit.a > 0.05)
                        {
                            float2 rim = smoothstep(0.0, 0.08, at) * smoothstep(1.0, 0.92, at);
                            mirror = lerp(mirror, min(hit.rgb, 6.0), rim.x * rim.y);
                            break;
                        }
                        last = t;
                    }
                    float f = 0.025 + 0.975 * pow(1.0 - saturate(dot(-rd, n)), 5.0);
                    col = lerp(under, mirror, f);
                    col += _KeyCol * pow(saturate(dot(r, _Key)), 320.0) * 5.0 * smoothstep(-0.03, 0.08, abs(_Sun.y + 0.03));
                    float swash = sin(deep * 5.0 - _T * 1.5 + NoiseAt(p.xz / 40.0).x * 22.0) * 0.5 + 0.5, lace = NoiseAt(p.xz / 5.0 + _T * 0.01).w;
                    float foam = smoothstep(0.55, 0.15, deep) * smoothstep(0.35, 0.9, swash * 0.7 + lace * 0.6) + smoothstep(0.14, 0.0, deep) * 0.5;
                    col = lerp(col, light * 0.42, saturate(foam) * 0.75 * (open ? 0.0 : 1.0));
                    far = sea;
                }

                // town light caught in the low air
                float reach2 = min(far, _Scale * 3.0), sum = 0.0;
                float jitter = frac(52.9829189 * frac(dot(i.positionCS.xy + 31.0, float2(0.06711056, 0.00583715))));
                float start = rd.y < -0.01 ? max(0.0, (ro.y - 16.0) / -rd.y) : 0.0;
                if (reach2 > start)
                    for (int m = 0; m < 9; m++)
                    {
                        float t = lerp(start, reach2, (m + jitter) / 9.0);
                        float3 p = ro + rd * t;
                        if (all(p.xz > 0.0) && all(p.xz < MAP)) sum += RealmAt(p.xz).z * exp(-max(p.y, 0.0) * 0.16);
                    }
                col += Lamp() * _Night * sum / 9.0 * min((reach2 - start) * 0.012, 0.35);

                float thick = 1.0 - exp(-far / (_Scale * 11.0 + 500.0) - pow(far / (_Scale * 4.5 + 600.0), 3.0));
                float3 air = Sky(normalize(float3(rd.x, 0.03, rd.z)));
                if (b.a < 1900.0 || sea < 1e8) col = lerp(col, air, saturate(thick));
                col = Clouds(col, ro, rd, far);
                return float4(min(col, 40.0), min(far, 2000.0));
            }
            ENDHLSL
        }

        // 5: the lens. Only what is as far away as the town is sharp.
        Pass
        {
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma vertex FullVert
            #pragma fragment frag

            Texture2D<float4> _Mid;

            float Blur(float d) { return clamp((abs(d - _Scale) / max(d, 1.0) - 0.16) * 11.0, 0.0, 8.0); }

            half4 frag(Full i) : SV_Target
            {
                const float2 px = float2(1.0 / 1920.0, 1.0 / 1080.0);
                float4 mid = _Mid.SampleLevel(sampler_LinearClamp, i.uv, 0);
                float own = Blur(mid.a), total = 1.0, r = 1.0, a = 0.0;
                float3 sum = min(mid.rgb, 12.0);
                [loop] for (int k = 0; k < 44 && r < 8.0; k++)
                {
                    a += 2.39996323;
                    float4 s = _Mid.SampleLevel(sampler_LinearClamp, i.uv + float2(cos(a), sin(a)) * r * px, 0);
                    float size = Blur(s.a);
                    if (s.a > mid.a) size = min(size, own * 2.0);
                    sum += lerp(sum / total, min(s.rgb, 12.0), smoothstep(r - 0.5, r + 0.5, size));
                    total += 1.0;
                    r += 0.72 / r;
                }
                return half4(sum / total, 1.0);
            }
            ENDHLSL
        }

        // 6, 7, 8: the same shapes seen from the sun
        Pass
        {
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(uint id : SV_VertexID) : SV_POSITION { return mul(_Clip, float4(LandPoint(id), 1.0)); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(uint v : SV_VertexID, uint id : SV_InstanceID) : SV_POSITION { float3 p, n, uv; Block(v, _Parts[id], p, n, uv); return mul(_Clip, float4(p, 1.0)); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(uint v : SV_VertexID, uint id : SV_InstanceID) : SV_POSITION { float3 p, n; Leaves(v, _TreesIn[id], p, n); return mul(_Clip, float4(p, 1.0)); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
