Shader "Aeon/Land"
{
    Properties { [Enum(Ground,0,Sea,1,Side,2)] _Part ("Part", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        HLSLINCLUDE
        #pragma target 4.5
        #include "Aeon.hlsl"
        float _Part;
        struct A { float3 p : POSITION; float2 uv : TEXCOORD0; };
        struct V { float4 clip : SV_POSITION; float3 p : TEXCOORD0; float2 uv : TEXCOORD1; };

        float Waves(float2 p, float t) { return (sin(p.x * 2.1 + _AeonClock * 1.1) + sin(p.y * 2.7 - _AeonClock * 0.9 + p.x) + sin((p.x + p.y) * 4.3 + _AeonClock * 1.7) * 0.5) * 0.018 * Window(1.6, 2.0, 11.0, 11.3, t) * (1.0 - Window(4.8, 5.0, 5.4, 5.7, t)); }

        float3 Place(A i)
        {
            float2 xz = i.p.xz; float t = TimeAt(xz).r;
            float land = HeightOf(LandAt(xz), xz, t), water = WaterOf(t) + Waves(xz, t), top = max(land, water), v = saturate(i.uv.y), a = i.uv.x;
            float rough = Fbm(float2(a * 26.0, v * 5.0)) - 0.5;
            float r = 1.0 - 0.86 * pow(v, 2.2) + rough * 0.15 * smoothstep(0.12, 0.35, v);
            float3 side = float3(xz.x * r, lerp(top, -14.0 - 5.0 * Fbm(float2(a * 15.0, 3.0)), v), xz.y * r);
            return _Part < 0.5 ? float3(xz.x, land, xz.y) : _Part < 1.5 ? float3(xz.x, water, xz.y) : side;
        }
        V Vert(A i) { V o; o.p = Place(i); o.uv = i.uv; o.clip = ToClip(o.p); return o; }
        V VertShadow(A i) { V o; o.p = Place(i); o.uv = i.uv; o.clip = ShadowClip(o.p, float3(0, 1, 0)); return o; }

        float3 GroundNormal(float2 xz) { float e = 0.05; float h = HeightAt(xz); return normalize(float3(h - HeightAt(xz + float2(e, 0)), e, h - HeightAt(xz + float2(0, e)))); }

        void Cut(V i)
        {
            if (_Part > 0.5 && _Part < 1.5) { float t = TimeAt(i.p.xz).r; clip(i.p.y + 0.03 - HeightOf(LandAt(i.p.xz), i.p.xz, t)); }
        }
        float3 NormalOf(V i) { return _Part < 0.5 ? GroundNormal(i.p.xz) : _Part < 1.5 ? float3(0, 1, 0) : normalize(cross(ddy(i.p), ddx(i.p))); }

        float3 GroundAlbedo(float2 xz, float y, float3 n, float t, float town, out float3 glow)
        {
            float a = Fbm(xz * 0.9), b = Fbm(xz * 5.3 + 2.0), s = clamp(t + (a - 0.5) * 0.7, 0.0, 11.999);
            int i = (int)s; float f = smoothstep(0.15, 0.85, s - i);
            float3 low = lerp(_AeonLow[i].rgb, _AeonLow[i + 1].rgb, f), high = lerp(_AeonHigh[i].rgb, _AeonHigh[i + 1].rgb, f);
            float steep = smoothstep(0.86, 0.66, n.y + (b - 0.5) * 0.25);
            float3 c = lerp(low, high, steep) * (0.72 + 0.56 * b);
            c = lerp(c, high * 0.55 + float3(0.24, 0.20, 0.13), smoothstep(0.10, 0.0, y) * Window(1.9, 2.3, 10.9, 11.3, s) * 0.8);
            float snow = Window(4.95, 5.15, 5.35, 5.75, s) + smoothstep(2.5, 3.1, y + a) * Window(2.6, 3.4, 10.6, 11.2, s);
            c = lerp(c, float3(0.76, 0.82, 0.92) * (0.9 + 0.2 * b), saturate(snow) * (1.0 - 0.75 * steep));
            glow = Lava(xz) * (1.0 - smoothstep(0.55, 1.35, s + b * 0.4)) * (0.25 + 0.75 * smoothstep(1.4, -0.2, y));
            glow += float3(1.8, 0.35, 0.05) * smoothstep(11.55, 12.0, s) * smoothstep(0.06, 0.0, abs(a - 0.5));

            // farmland: turned patches of crop around the town
            float2 q = mul(float2x2(0.92, 0.39, -0.39, 0.92), xz) / float2(1.5, 1.05); float2 id = floor(q), w = frac(q);
            float field = Window(6.15, 6.5, 7.9, 8.3, t) * step(0.42, Hash(id + 3.0)) * smoothstep(0.93, 0.98, n.y) * smoothstep(0.12, 0.2, y) * smoothstep(10.5, 8.5, length(xz - _AeonTown.xy)) * (1.0 - town);
            float edge = step(0.06, min(min(w.x, 1 - w.x), min(w.y, 1 - w.y)));
            float3 crop = lerp(float3(0.52, 0.40, 0.10), lerp(float3(0.20, 0.33, 0.07), float3(0.30, 0.17, 0.09), step(0.5, Hash(id + 9.0))), step(0.4, Hash(id + 5.0)));
            c = lerp(c, crop * (0.78 + 0.22 * sin(w.x * 60.0)) * (0.4 + 0.6 * edge), field * 0.9);

            // streets, and the traffic on them
            float2 g = (xz - _AeonTown.xy) / _AeonTown.w, r = abs(frac(g) - 0.5); float road = 0.5 - max(r.x, r.y);
            float paved = town * Window(7.55, 7.9, 10.0, 10.9, t + (b - 0.5) * 0.5);
            c = lerp(c, lerp(float3(0.05, 0.05, 0.06), float3(0.27, 0.27, 0.28), smoothstep(0.085, 0.10, road)), paved);
            float lane = smoothstep(0.02, 0.0, abs(road - 0.045)) * paved * Window(7.8, 8.2, 9.8, 10.1, t);
            glow += lane * lerp(float3(1.6, 0.75, 0.22), float3(0.10, 1.1, 1.7), smoothstep(8.6, 9.1, t)) * 0.8;
            return c;
        }

        float4 Frag(V i) : SV_Target
        {
            Cut(i);
            float2 T = TimeAt(i.p.xz); float t = T.r; float4 land = LandAt(i.p.xz);
            float3 n = NormalOf(i), glow = 0, c, v = ToEye(i.p);
            if (_Part < 0.5) c = Light3(GroundAlbedo(i.p.xz, i.p.y, n, t, land.a, glow), n, i.p, i.clip, 0.0, 0.0) + glow;
            else if (_Part < 1.5)
            {
                float2 p = i.p.xz; float deep = max(i.p.y - HeightOf(land, p, t), 0.0);
                float e = 0.03, k = Waves(p, t);
                n = normalize(float3(k - Waves(p + float2(e, 0), t), e * 2.6, k - Waves(p + float2(0, e), t)) + 0.035 * float3(Value(p * 4.0 + _AeonClock * 0.6) - 0.5, 0, Value(p * 4.0 + 9.0 - _AeonClock * 0.5) - 0.5));
                float3 bed = GroundAlbedo(p, i.p.y - deep, float3(0, 1, 0), t, land.a, glow) * 0.7;
                float3 body = lerp(float3(0.012, 0.11, 0.20), float3(0.05, 0.46, 0.46), exp(-deep * 1.1));
                float3 alb = lerp(body, bed, exp(-deep * 4.5));
                float fres = 0.03 + 0.97 * pow(1.0 - saturate(dot(n, v)), 5.0);
                float3 sea = Light3(alb, n, i.p, i.clip, 0.3, 0.0); sea = lerp(sea, SkyColor(reflect(-v, n)), fres * 0.8);
                float foam = smoothstep(0.62, 0.85, Value(p * 9.0 + _AeonClock * 0.4) * 0.7 + 0.6 * exp(-deep * 22.0) + 0.16 * sin(deep * 38.0 - _AeonClock * 2.0) * exp(-deep * 6.0)) * exp(-deep * 9.0);
                sea = lerp(sea, _AeonHorizon.rgb * 0.8 + _MainLightColor.rgb * 0.35, foam * 0.7);
                float crack = smoothstep(0.05, 0.0, abs(Fbm(p * 1.7) - 0.5));
                float3 ice = Light3(lerp(float3(0.62, 0.76, 0.86), float3(0.18, 0.42, 0.55), crack * 0.8 + 0.25 * Fbm(p * 6.0)), float3(0, 1, 0), i.p, i.clip, 0.5, 0.0);
                sea = lerp(sea, ice, Window(4.75, 5.05, 5.4, 5.75, t + (Fbm(p * 2.0) - 0.5) * 0.4));
                float hot = 1.0 - smoothstep(0.95, 1.55, t + (Fbm(p * 1.4) - 0.5) * 0.5);
                c = lerp(sea, float3(0.03, 0.015, 0.012) + Lava(p) * 1.25, hot);
            }
            else
            {
                float y = i.p.y, g = HeightOf(land, i.p.xz, t);
                float2 rim = normalize(i.p.xz) * ISLAND; float tr = TimeAt(rim).r, hr = HeightOf(LandAt(rim), rim, tr);
                float a = i.uv.x * 60.0, warp = Fbm(float2(a, y * 0.6)) * 0.9, band = frac((y + warp) * 1.4); float id = floor((y + warp) * 1.4);
                float3 rock = lerp(float3(0.20, 0.13, 0.10), float3(0.42, 0.31, 0.22), Hash(float2(id, 4.0))) * (0.65 + 0.5 * band) * (0.7 + 0.6 * Fbm(float2(a * 3.0, y * 5.0)));
                rock = lerp(rock, _AeonLow[clamp((int)(tr + 0.5), 0, 12)].rgb, smoothstep(hr - 0.22, hr - 0.1, y));
                float core = smoothstep(-6.0, -15.0, y);
                glow = Lava(float2(a * 0.35, y * 0.7)) * core * 0.9;
                c = Light3(rock, n, i.p, i.clip, 0.0, 0.0) + glow;
                float hot = 1.0 - smoothstep(0.95, 1.55, tr);
                float depth = saturate((WaterOf(tr) - y) / max(WaterOf(tr) - hr, 0.05));
                float3 sea = lerp(float3(0.10, 0.52, 0.55), float3(0.01, 0.07, 0.15), sqrt(depth)) * (_AeonHorizon.rgb * 0.7 + _AeonTop.rgb + 0.22 * _MainLightColor.rgb) + 0.10 * pow(saturate(1 - depth), 8.0);
                sea = lerp(sea, Lava(float2(a * 0.35, y)) * 1.2 + float3(0.4, 0.04, 0.0), hot);
                c = lerp(c, sea, step(hr, y) * step(i.uv.y, 0.4));
            }
            // where time is moving, the land shimmers
            float fine = Value(i.p.xz * 14.0 + _AeonClock * 3.0);
            if (_Part < 1.5)
            {
                c += T.g * _AeonBrushTint.rgb * (0.10 + 0.9 * smoothstep(0.72, 0.95, fine));
                float d = length(i.p.xz - _AeonBrush.xz) - _AeonBrush.w;
                c += _AeonBrushTint.rgb * _AeonBrushTint.a * (exp(-d * d * 900.0) * 1.3 + 0.07 * step(d, 0.0) * exp(d * 1.6));
            }
            return float4(c, 1);
        }
        float4 FragNormal(V i) : SV_Target { Cut(i); return float4(NormalOf(i), 0); }
        float4 FragDepth(V i) : SV_Target { Cut(i); return 0; }
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" } ColorMask 0
            HLSLPROGRAM
            #pragma vertex VertShadow
            #pragma fragment FragDepth
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDepth
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragNormal
            ENDHLSL
        }
    }
}
