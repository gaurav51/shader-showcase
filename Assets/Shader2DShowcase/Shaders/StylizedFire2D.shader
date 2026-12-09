// Stylised 2D campfire. A teardrop gradient is eroded by fbm that scrolls upward faster than it
// drifts sideways; the result is posterised into hard cartoon bands (white core, yellow, orange,
// red rim) with a thin smooth edge. The flame leans toward the pointer like wind. Two smaller
// side tongues, crossed logs, a glowing ember bed and rising sparks complete the fire.
Shader "Shader2D/Stylized Fire 2D"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        [HDR] _CoreColor ("Core", Color) = (3.0, 2.7, 1.6, 1)
        [HDR] _MidColor ("Middle", Color) = (2.6, 1.25, 0.15, 1)
        [HDR] _OuterColor ("Outer", Color) = (1.8, 0.32, 0.06, 1)
        _Bands ("Toon Bands (0 = smooth)", Range(0, 1)) = 1
        _Speed ("Rise Speed", Float) = 2.6
        _Height ("Flame Height", Range(0.2, 1)) = 0.62
        _Background ("Night Background", Color) = (0.04, 0.03, 0.07, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert2D
            #pragma fragment frag
            #include "Shader2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                SHADER2D_POINTER_PROPS
                half4 _CoreColor;
                half4 _MidColor;
                half4 _OuterColor;
                float _Bands;
                float _Speed;
                float _Height;
                half4 _Background;
            CBUFFER_END

            // Returns flame "heat" (0..1+) for a flame rooted at base with given width/height.
            float Flame(float2 uv, float2 base, float width, float height, float lean, float seed)
            {
                float t = _Time.y * _Speed;
                float2 p = uv - base;
                float y = p.y / height;
                p.x -= lean * y * y * height;                        // wind lean grows with height
                float n = GFbm(float2(p.x * 7.0 + seed, p.y * 4.5 - t), 4);
                float n2 = GradientNoise(float2(p.x * 3.0 - seed, p.y * 2.0 - t * 0.6));
                p.x += (n2 - 0.5) * 0.08 * saturate(y);
                float w = width * pow(saturate(1.0 - y), 0.55) * smoothstep(-0.15, 0.08, y);
                float shape = 1.0 - abs(p.x) / max(w, 1e-4);
                float heat = shape * 0.9 + (n - 0.5) * 1.3 - y * 0.75;
                // Clamp to -1 and use -1 outside the flame: no zero-crossing at the mask edge and no
                // huge jump for fwidth() to turn into a visible line.
                return lerp(-1.0, max(heat, -1.0), step(-0.05, y) * step(y, 1.0));
            }

            float3 Shade(float heat, out float a)
            {
                float smoothHeat = saturate(heat * 1.6);
                // Cartoon bands with tiny AA so edges stay crisp at any zoom.
                float aa = max(fwidth(heat), 1e-4) * 0.75;
                float b1 = smoothstep(0.0 - aa, 0.0 + aa, heat);
                float b2 = smoothstep(0.22 - aa, 0.22 + aa, heat);
                float b3 = smoothstep(0.45 - aa, 0.45 + aa, heat);
                float b4 = smoothstep(0.68 - aa, 0.68 + aa, heat);
                float3 toon = _OuterColor.rgb * b1;
                toon = lerp(toon, lerp(_OuterColor.rgb, _MidColor.rgb, 0.5), b2);
                toon = lerp(toon, _MidColor.rgb, b3);
                toon = lerp(toon, _CoreColor.rgb, b4);
                float3 smoothCol = FireRamp(smoothHeat) * smoothstep(0.0, 0.15, heat);
                a = lerp(saturate(heat * 4.0), b1, _Bands);
                return lerp(smoothCol, toon, _Bands);
            }

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _Time.y;
                float lean = lerp(sin(t * 0.8) * 0.25 + sin(t * 2.3) * 0.08, (_Pointer.x - 0.5) * 2.2, _Pointer.z);
                float flick = 0.92 + 0.08 * sin(t * 13.0) * sin(t * 7.3);

                float2 base = float2(0.5, 0.2);
                float3 col = _Background.rgb;
                // Ground and warm light pool.
                float ground = smoothstep(0.205, 0.195, uv.y);
                col = lerp(col, float3(0.06, 0.04, 0.05), ground);
                float pool = exp(-length((uv - base) * float2(1.0, 2.6)) * 4.0);
                col += float3(1.0, 0.42, 0.12) * pool * 0.55 * flick;

                // Logs (two crossed rounded bars) with lit tops.
                float2 lp = uv - float2(0.5, 0.17);
                float log1 = SdRoundBox(mul(Rot2(0.32), lp), float2(0.22, 0.03), 0.03);
                float log2 = SdRoundBox(mul(Rot2(-0.32), lp), float2(0.22, 0.03), 0.03);
                float logs = FillAA(min(log1, log2));
                float3 wood = float3(0.16, 0.08, 0.04) + float3(1.4, 0.45, 0.08) * smoothstep(0.08, 0.2, uv.y) * 0.6;
                float rings = step(0.94, frac(Fbm(lp * 30.0, 2) * 6.0));
                wood += float3(1.8, 0.5, 0.1) * rings * 0.5;
                col = lerp(col, wood, logs);

                // Ember bed glow, pulsing in patches.
                float ember = smoothstep(0.55, 0.75, GFbm(uv * 18.0 + t * 0.3, 2)) * exp(-length((uv - base) * float2(1.8, 7.0)) * 3.0);
                col += FireRamp(0.7) * ember * 1.2;

                // Three flames: main and two side tongues.
                float a1, a2, a3;
                float3 f1 = Shade(Flame(uv, base, 0.2, _Height * flick, lean, 0.0), a1);
                float3 f2 = Shade(Flame(uv, base + float2(-0.12, -0.01), 0.09, _Height * 0.5, lean * 1.2 - 0.25, 13.0), a2);
                float3 f3 = Shade(Flame(uv, base + float2(0.12, -0.01), 0.09, _Height * 0.45, lean * 1.2 + 0.25, 29.0), a3);
                col = lerp(col, f2, a2);
                col = lerp(col, f3, a3);
                col = lerp(col, f1, a1);

                // Rising sparks.
                [unroll] for (int k = 0; k < 2; k++)
                {
                    float2 g = (uv - float2(0.0, t * (0.35 + k * 0.15))) * float2(14.0, 9.0) + k * 7.3;
                    float2 c = floor(g);
                    float2 h = Hash22(c);
                    float2 f = frac(g) - 0.5;
                    f.x -= sin(t * 2.0 + h.y * 12.0) * 0.25 + (h.x - 0.5) * 0.4;
                    float spark = exp(-dot(f, f) * 110.0) * step(0.78, h.y);
                    float fall = exp(-abs(uv.x - 0.5 - lean * (uv.y - 0.2) * 0.4) * 7.0) * smoothstep(0.95, 0.35, uv.y) * step(0.25, uv.y);
                    col += FireRamp(0.75 + h.x * 0.25) * spark * fall * 1.4;
                }

                return half4(col * i.color.rgb, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
