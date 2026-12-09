// Hologram glitch for sprites. Random bursts (hashed per time slice) shear horizontal blocks,
// split the RGB channels apart and flash the whole sprite; between bursts it stays a stable
// hologram with scanlines, a travelling scan bar, edge glow and flicker. Hover = more glitch.
Shader "Shader2D/Sprite Holo Glitch"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        _MainTex ("Sprite", 2D) = "white" {}
        [HDR] _HoloColor ("Hologram Tint", Color) = (0.3, 1.4, 2.0, 1)
        _HoloAmount ("Hologram Amount", Range(0, 1)) = 0.55
        _GlitchRate ("Glitch Bursts / s", Float) = 7
        _GlitchChance ("Glitch Chance", Range(0, 1)) = 0.28
        _BlockShift ("Block Shift", Range(0, 0.3)) = 0.09
        _RgbSplit ("RGB Split", Range(0, 0.05)) = 0.018
        _ScanlineDensity ("Scanline Density", Float) = 180
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert2D
            #pragma fragment frag
            #include "Shader2DCommon.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                SHADER2D_POINTER_PROPS
                float4 _MainTex_ST;
                half4 _HoloColor;
                float _HoloAmount;
                float _GlitchRate;
                float _GlitchChance;
                float _BlockShift;
                float _RgbSplit;
                float _ScanlineDensity;
            CBUFFER_END

            half4 S(float2 uv) { return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv); }

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _Time.y;
                float hover = _Pointer.z;
                float slice = floor(t * _GlitchRate);
                float chance = saturate(_GlitchChance + hover * 0.45);
                float g = step(1.0 - chance, Hash11(slice * 1.37));
                g = max(g, step(_Click.z, 0.35) * step(0.5, _Click.w)); // a click forces a burst
                float strength = g * (0.5 + 0.5 * Hash11(slice + 4.1));

                // Block displacement: random row bands get sheared sideways.
                float rows = 6.0 + floor(Hash11(slice + 9.7) * 18.0);
                float band = floor(uv.y * rows);
                float bh = Hash21(float2(band, slice));
                float shift = (bh - 0.5) * 2.0 * _BlockShift * strength * step(0.55, bh);
                // Fine jitter on every line, always on a little.
                shift += (Hash21(float2(floor(uv.y * 240.0), floor(t * 30.0))) - 0.5) * 0.004 * (0.3 + strength * 3.0);
                float2 suv = uv + float2(shift, 0.0);

                float split = _RgbSplit * (0.15 + strength * 1.6);
                half4 cr = S(suv + float2(split, 0.0));
                half4 cg = S(suv);
                half4 cb = S(suv - float2(split, split * 0.3));
                float3 base = float3(cr.r, cg.g, cb.b);
                float alpha = max(max(cr.a, cg.a), cb.a);

                // Hologram look.
                float lum = Luma(cg.rgb);
                float3 holo = _HoloColor.rgb * (0.35 + lum * 1.1);
                float3 rgb = lerp(base, holo, _HoloAmount);

                float scan = 0.72 + 0.28 * sin((uv.y * _ScanlineDensity - t * 6.0) * TAU * 0.5);
                float barPos = frac(t * 0.45);
                float bar = exp(-pow((uv.y - (1.1 - barPos * 1.2)) / 0.035, 2.0));
                float flicker = 0.9 + 0.1 * sin(t * 60.0) * sin(t * 13.0);

                // Edge glow from alpha gradient.
                float2 d = float2(ddx(cg.a), ddy(cg.a));
                float edge = saturate(length(d) * 6.0);

                rgb = rgb * scan * flicker + _HoloColor.rgb * (bar * 0.9 + edge * 0.8);
                rgb += strength * 0.25 * _HoloColor.rgb; // burst flash
                // Glitch dropouts: some blocks vanish during strong bursts.
                alpha *= 1.0 - step(0.93, bh) * g;
                alpha *= 0.82 + 0.18 * scan;
                alpha *= i.color.a;
                return half4(rgb * alpha * i.color.rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
