// Liquid orb (health globe). The surface line is fill level + a tilt from the slosh value +
// two travelling sine waves whose height scales with slosh, so the liquid settles after a
// shake. Inside: depth gradient, swirling fbm, rising bubbles and a bright meniscus; outside:
// a glass sphere with fresnel edge, highlight and an ornate metal ring. Fill and slosh are
// driven by Shader2DLiquidOrb (spring physics) from the pointer height and clicks.
Shader "Shader2D/Liquid Orb"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        _Fill ("Fill", Range(0, 1)) = 0.6
        _Slosh ("Slosh", Range(-1, 1)) = 0
        _Wobble ("Wobble Amount", Range(0, 1)) = 0.2
        [HDR] _LiquidTop ("Liquid Top", Color) = (2.2, 0.25, 0.35, 1)
        _LiquidDeep ("Liquid Deep", Color) = (0.35, 0.0, 0.06, 1)
        _RingColor ("Ring Metal", Color) = (0.95, 0.7, 0.3, 1)
        _Radius ("Orb Radius", Range(0.2, 0.48)) = 0.36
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
                float _Fill;
                float _Slosh;
                float _Wobble;
                half4 _LiquidTop;
                half4 _LiquidDeep;
                half4 _RingColor;
                float _Radius;
            CBUFFER_END

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _Time.y;
                float2 p = uv - 0.5;
                float r = length(p);
                float R = _Radius;

                // Backdrop.
                float3 col = float3(0.03, 0.025, 0.05) + float3(0.15, 0.03, 0.05) * exp(-r * 4.0);

                // Surface height in orb space (-R..R).
                float level = lerp(-R, R, _Fill);
                float waves = sin(p.x * 22.0 + t * 3.2) * 0.010 + sin(p.x * 13.0 - t * 2.3) * 0.012;
                waves *= 0.4 + _Wobble * 3.0;
                float surface = level + _Slosh * p.x * 0.9 + waves;
                float below = p.y - surface;                          // < 0 : in liquid
                float liquidMask = FillAA(below);
                float sphere = FillAA(r - R);

                // Liquid colouring.
                float depth = saturate(-below / (2.0 * R));
                float swirl = GFbm(mul(Rot2(t * 0.15), p) * 6.0 + float2(0.0, -t * 0.3), 4);
                float3 liquid = lerp(_LiquidTop.rgb, _LiquidDeep.rgb, smoothstep(0.0, 0.8, depth));
                liquid *= 0.75 + swirl * 0.5;
                // Bubbles.
                float2 bg = (p - float2(0.0, -t * 0.12)) * 18.0;
                float2 bc = floor(bg);
                float2 bh = Hash22(bc);
                float2 bf = frac(bg) - 0.5;
                bf.x += sin(t * 3.0 + bh.y * 10.0) * 0.15;
                float bubble = step(0.8, bh.x) * StrokeAA(length(bf) - 0.13 * (0.5 + bh.y * 0.5), 0.03);
                liquid += bubble * 0.6 * _LiquidTop.rgb * 0.4;
                // Meniscus highlight.
                float men = exp(-pow(below / 0.008, 2.0));
                liquid += float3(2.0, 1.2, 1.2) * men * 0.6;
                // Glow from below the surface.
                liquid += _LiquidTop.rgb * exp(-abs(below) * 25.0) * 0.25;

                float3 interior = float3(0.04, 0.03, 0.06) + float3(0.15, 0.03, 0.05) * smoothstep(-R, R, p.y) * 0.3;
                interior = lerp(interior, liquid, liquidMask);

                // Glass: fresnel darkening/brightening at the rim, highlight blob, small sparkle.
                float fres = smoothstep(R * 0.65, R, r);
                interior = interior * (1.0 - fres * 0.45) + fres * float3(0.4, 0.3, 0.6) * 0.35;
                float hl = FillAA(SdCircle((p - float2(-0.12, 0.13)) * float2(1.0, 1.4), 0.07));
                interior += hl * 0.35 * smoothstep(-0.05, 0.1, p.y - p.x * 0.2);
                interior += exp(-length(p - float2(0.14, -0.16)) * 60.0) * 0.6;
                col = lerp(col, interior, sphere);

                // Ornate ring: a band with engraved notches and a metallic gradient.
                float ringD = abs(r - R - 0.025) - 0.022;
                float ring = FillAA(ringD);
                float ang = atan2(p.y, p.x);
                float notches = 0.85 + 0.15 * step(0.5, frac(ang / TAU * 32.0));
                float3 metal = _RingColor.rgb * (0.45 + 0.75 * saturate(0.5 + 0.5 * sin(ang * 2.0 + 0.8))) * notches;
                metal += pow(saturate(1.0 - abs(ringD + 0.011) / 0.011), 3.0) * 0.4;
                col = lerp(col, metal, ring);
                // Four spikes on the ring.
                float spikes = 0.0;
                [unroll] for (int k = 0; k < 4; k++)
                {
                    float a = k * PI * 0.5 + PI * 0.25;
                    float2 dir = float2(cos(a), sin(a));
                    float2 q = float2(dot(p, dir) - (R + 0.07), dot(p, float2(-dir.y, dir.x)));
                    spikes = max(spikes, FillAA(max(abs(q.y) - 0.025 * saturate(1.0 - q.x / 0.06), abs(q.x) - 0.03)));
                }
                col = lerp(col, _RingColor.rgb * 0.9, spikes * (1.0 - sphere));
                return half4(col * i.color.rgb, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
