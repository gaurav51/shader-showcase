Shader "Aeon/Thing"
{
    // Everything that lives, is built, or falls down. One mesh per kind; the CPU says where, how grown and how ruined.
    // Vertex colour a: 0 matte, 0.25 leaf, 0.5 facade with windows, 1 light.
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        HLSLINCLUDE
        #pragma target 4.5
        #include "Aeon.hlsl"
        struct Inst { float4 place; float4 size; float4 tint; };     // xyz yaw | sx sy seed age | rgb ruin
        StructuredBuffer<Inst> _Inst; float _Move;                    // 0 still, 1 sway, 2 walk, 3 wings, 4 rotor
        struct A { float3 p : POSITION; float3 n : NORMAL; float4 c : COLOR; float2 uv : TEXCOORD0; uint id : SV_InstanceID; };
        struct V { float4 clip : SV_POSITION; float3 p : TEXCOORD0; float3 n : TEXCOORD1; float4 c : TEXCOORD2; float3 o : TEXCOORD3; float4 s : TEXCOORD4; float3 on : TEXCOORD5; };

        V Build(A i)
        {
            Inst k = _Inst[i.id]; float3 p = i.p, n = i.n; float w = _AeonClock, seed = k.size.z;
            if (_Move > 3.5) { float a = (w * 1.3 + seed * 6.0) * i.uv.y, s = sin(a), c = cos(a); float2 q = p.xy - float2(0, 0.86); p.xy = lerp(p.xy, float2(q.x * c - q.y * s, q.x * s + q.y * c) + float2(0, 0.86), step(0.5, i.uv.y)); }
            else if (_Move > 2.5) p.y += sin(w * 9.0 + seed * 40.0) * abs(p.x) * 0.75;
            else if (_Move > 1.5) { p.z += sin(w * 3.0 + seed * 30.0 + i.uv.x * 6.2832) * 0.13 * i.uv.y; p.y += abs(sin(w * 3.0 + seed * 30.0)) * 0.012; }
            else if (_Move > 0.5) { float b = p.y * p.y * 0.05; p.x += sin(w * 1.5 + k.place.x * 0.9 + seed * 5.0) * b; p.z += sin(w * 1.2 + k.place.z * 0.8 + seed * 9.0) * b; }
            V o; o.o = p * k.size.xyx; o.on = n;
            float s = sin(k.place.w), c = cos(k.place.w);
            p = o.o; p.xz = float2(p.x * c + p.z * s, p.z * c - p.x * s); n = n / max(k.size.xyx, 1e-3); n.xz = float2(n.x * c + n.z * s, n.z * c - n.x * s);
            o.p = p + k.place.xyz; o.n = normalize(n);
            o.c = float4(i.c.rgb * k.tint.rgb, i.c.a); o.s = float4(seed, k.size.w, k.tint.w, k.size.y); o.clip = 0;
            return o;
        }
        V Vert(A i) { V o = Build(i); o.clip = ToClip(o.p); return o; }
        V VertShadow(A i) { V o = Build(i); o.clip = ShadowClip(o.p, o.n); return o; }

        // Ruin eats from the top down and leaves ragged edges.
        void Decay(V i) { if (i.s.z > 0.001) clip(1.15 - i.s.z * (0.3 + 1.5 * i.o.y / max(i.s.w, 0.01)) - Value(float2(i.o.x + i.o.z, i.o.y) * 5.0 + i.s.x * 30.0) * 0.55 * saturate(i.s.z * 3.0)); }

        float4 Frag(V i, bool front : SV_IsFrontFace) : SV_Target
        {
            Decay(i);
            float3 n = normalize(i.n) * (front ? 1 : -1), alb = i.c.rgb, glow = 0; float a = i.c.a, age = i.s.y, seed = i.s.x, ruin = i.s.z;
            float gloss = 0, leaf = 0;
            if (a > 0.9) { glow = alb * 2.6 * (1.0 - saturate(ruin * 2.5)); alb *= 0.2; }
            else if (a > 0.4)
            {
                float2 q = float2(abs(i.on.x) > 0.5 ? i.o.z : i.o.x, i.o.y) / float2(0.078, 0.088); float2 id = floor(q), f = frac(q);
                float pane = step(0.16, f.x) * step(f.x, 0.84) * step(0.24, f.y) * step(f.y, 0.86) * step(abs(i.on.y), 0.5) * step(0.05, i.o.y);
                float lit = step(0.52, Hash(id + floor(seed * 90.0))) * (0.45 + 0.55 * Hash(id * 1.7 + seed));
                float future = smoothstep(8.6, 9.2, age);
                float3 lamp = lerp(float3(1.9, 1.10, 0.42), lerp(float3(0.25, 1.35, 1.9), float3(1.5, 0.35, 1.6), step(0.75, Hash(float2(seed, id.y * 0.1)))), future);
                float alive = 1.0 - smoothstep(9.75, 10.05, age);
                alb = lerp(alb, float3(0.03, 0.05, 0.07), pane); gloss = pane * 0.5 * alive;
                glow = lamp * pane * lit * alive * 0.85;
            }
            else if (a > 0.1) { leaf = 0.55; alb *= 0.8 + 0.4 * saturate(i.o.y / max(i.s.w, 0.01)); }
            if (ruin > 0.001) alb = lerp(alb, float3(0.10, 0.20, 0.05) * (0.6 + Value(i.o.xy * 9.0 + i.o.z * 5.0)), saturate(ruin * 3.0) * smoothstep(0.35, 0.75, Value(float2(i.o.x + i.o.z, i.o.y) * 3.0 + seed * 9.0) + 0.35 * n.y));
            float3 c = Light3(alb, n, i.p, i.clip, gloss, leaf) + glow;
            float2 T = TimeAt(i.p.xz);
            c += T.g * _AeonBrushTint.rgb * 0.10 * (0.4 + pow(1.0 - saturate(dot(n, ToEye(i.p))), 2.0));
            return float4(c, 1);
        }
        float4 FragNormal(V i, bool front : SV_IsFrontFace) : SV_Target { Decay(i); return float4(normalize(i.n) * (front ? 1 : -1), 0); }
        float4 FragDepth(V i) : SV_Target { Decay(i); return 0; }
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
