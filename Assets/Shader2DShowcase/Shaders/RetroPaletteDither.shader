// Retro pixel palette. Snaps UVs to a low-res pixel grid, then maps each pixel to the nearest
// colour of a 4-colour palette after adding a 4x4 Bayer ordered-dither offset, the way old
// handhelds and 8-bit consoles faked gradients. A moving wipe compares against the original
// (the pointer drags it); palettes cycle on a timer and each click jumps to the next one.
Shader "Shader2D/Retro Palette Dither"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        _MainTex ("Texture", 2D) = "white" {}
        _Pixels ("Pixel Resolution", Float) = 96
        _DitherAmount ("Dither Amount", Range(0, 1)) = 0.9
        _PaletteSeconds ("Seconds per Palette", Float) = 4
        _ShowWipe ("Show Before/After Wipe", Range(0, 1)) = 1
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

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                SHADER2D_POINTER_PROPS
                float4 _MainTex_ST;
                float _Pixels;
                float _DitherAmount;
                float _PaletteSeconds;
                float _ShowWipe;
            CBUFFER_END

            // Four 4-colour palettes, dark to light.
            static const float3 kPal[16] =
            {
                float3(0.06, 0.22, 0.06), float3(0.19, 0.38, 0.19), float3(0.55, 0.67, 0.06), float3(0.61, 0.74, 0.06),   // handheld green
                float3(0.10, 0.04, 0.18), float3(0.53, 0.10, 0.36), float3(0.98, 0.45, 0.25), float3(1.00, 0.88, 0.55),   // synth sunset
                float3(0.02, 0.05, 0.16), float3(0.10, 0.30, 0.58), float3(0.36, 0.72, 0.92), float3(0.90, 0.97, 1.00),   // ice
                float3(0.13, 0.11, 0.10), float3(0.45, 0.33, 0.25), float3(0.78, 0.64, 0.46), float3(0.98, 0.94, 0.84)    // sepia
            };

            float3 Quantize(float3 c, float2 pixel, int pal)
            {
                // Palettes are authored in sRGB, so pick the level in gamma space and convert back.
                float l = Luma(LinearToGamma2D(saturate(c)));
                l = saturate((l - 0.12) * 1.35 + (Bayer4(pixel) - 0.5) * (_DitherAmount / 3.0));
                int idx = (int)min(floor(l * 4.0), 3.0);
                return GammaToLinear2D(kPal[pal * 4 + idx]);
            }

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _Time.y;
                float2 pixel = floor(uv * _Pixels);
                float2 puv = (pixel + 0.5) / _Pixels;

                half4 orig = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                half4 low = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, puv);

                int pal = (int)fmod(floor(t / _PaletteSeconds) + _Click.w, 4.0);
                float3 retro = Quantize(low.rgb, pixel, pal);

                float wipe = lerp(0.5 + 0.38 * sin(t * 0.6), _Pointer.x, _Pointer.z);
                float side = step(wipe, uv.x);
                float mixAmt = lerp(1.0, side, _ShowWipe);
                float3 rgb = lerp(orig.rgb, retro, mixAmt);
                float a = lerp(orig.a, step(0.5, low.a), mixAmt);

                // Wipe divider line with a little glow.
                float lineD = abs(uv.x - wipe);
                rgb += float3(1.0, 0.9, 0.6) * (exp(-lineD * 900.0) * 1.5 + exp(-lineD * 60.0) * 0.15) * _ShowWipe;
                return half4(rgb * a * i.color.rgb, a * i.color.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
