// 2D lake reflection. The upper half is a procedural moonlit scene (sky gradient, stars,
// moon, two fbm mountain ranges, a cabin light). The lower half mirrors that same scene
// function about the horizon with a UV offset from layered waves that grow toward the viewer
// (fake perspective), darkens with depth, and adds a glittering moon path. Clicking drops a
// pebble: an elliptical ripple ring that bends the reflection as it spreads.
Shader "Shader2D/Water Reflection 2D"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        _Horizon ("Horizon Height", Range(0.2, 0.8)) = 0.44
        _WaveStrength ("Wave Distortion", Range(0, 0.05)) = 0.012
        _WaveSpeed ("Wave Speed", Float) = 1
        [HDR] _MoonColor ("Moon Colour", Color) = (2.2, 2.0, 1.6, 1)
        _WaterTint ("Water Tint", Color) = (0.05, 0.12, 0.2, 1)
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
                float _Horizon;
                float _WaveStrength;
                float _WaveSpeed;
                half4 _MoonColor;
                half4 _WaterTint;
            CBUFFER_END

            static const float2 kMoon = float2(0.68, 0.78);

            float Ridge(float x, float seed, float height, float rough)
            {
                return height + (Fbm(float2(x * rough, seed), 5) - 0.5) * 0.28;
            }

            float3 Scene(float2 uv)
            {
                float hz = _Horizon;
                float y = (uv.y - hz) / (1.0 - hz); // 0 at horizon, 1 at the top
                float3 sky = lerp(float3(0.55, 0.28, 0.35), float3(0.12, 0.1, 0.3), smoothstep(0.0, 0.45, y));
                sky = lerp(sky, float3(0.02, 0.03, 0.09), smoothstep(0.35, 1.0, y));

                // Stars.
                float2 sg = uv * float2(70.0, 70.0);
                float2 sc = floor(sg);
                float2 sh = Hash22(sc);
                float sd = length(frac(sg) - 0.5 - (sh - 0.5) * 0.6);
                float tw = 0.6 + 0.4 * sin(_Time.y * (2.0 + sh.x * 4.0) + sh.y * 30.0);
                sky += step(0.86, sh.x) * exp(-sd * sd * 120.0) * tw * smoothstep(0.15, 0.6, y) * 1.4;

                // Moon with halo.
                float md = length((uv - kMoon) * float2(1.0, 1.0));
                float moon = FillAA(md - 0.075);
                float crater = Fbm(uv * 30.0, 3);
                sky += _MoonColor.rgb * exp(-md * 7.0) * 0.25;
                sky = lerp(sky, _MoonColor.rgb * (0.82 + crater * 0.25), moon);

                // Far and near mountains.
                float far = Ridge(uv.x, 3.0, hz + 0.16, 3.0);
                float nearR = Ridge(uv.x + 0.3, 11.0, hz + 0.07, 5.0);
                float farMask = FillAA(uv.y - far);
                float nearMask = FillAA(uv.y - nearR);
                float3 farCol = float3(0.16, 0.12, 0.28) + float3(0.25, 0.15, 0.2) * smoothstep(far - 0.12, far, uv.y) * 0.4;
                float3 nearCol = float3(0.05, 0.05, 0.12);
                sky = lerp(sky, farCol, farMask);
                sky = lerp(sky, nearCol, nearMask);

                // Cabin with a warm window on the near shore.
                float2 cb = uv - float2(0.24, hz + 0.035);
                float cabin = FillAA(SdBox(cb, float2(0.035, 0.022)));
                float roof = FillAA(max(abs(cb.x) * 0.9 + (cb.y - 0.06), -(cb.y - 0.02)));
                sky = lerp(sky, float3(0.03, 0.025, 0.05), max(cabin, roof));
                float win = FillAA(SdBox(cb - float2(0.012, 0.0), float2(0.009, 0.008)));
                float flick = 0.85 + 0.15 * sin(_Time.y * 9.0) * sin(_Time.y * 3.7);
                sky += float3(2.4, 1.3, 0.4) * (win + exp(-length(cb) * 40.0) * 0.15) * flick;
                return sky;
            }

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 uv = i.uv;
                float hz = _Horizon;
                float t = _Time.y * _WaveSpeed;
                // Both halves are evaluated and blended (no branch) so screen derivatives stay valid.
                float3 above = Scene(uv);

                float depth = saturate((hz - uv.y) / hz);  // 0 at horizon, 1 at the bottom edge
                float persp = 1.0 / (0.08 + depth);         // waves compress toward the horizon
                float2 wp = float2(uv.x * 6.0 * (0.4 + depth), persp * 1.2);
                float w1 = GradientNoise(wp + float2(t * 0.2, -t * 1.2)) - 0.5;
                float w2 = sin(persp * 4.0 - t * 2.4 + uv.x * 3.0) * 0.5;
                float wave = (w1 * 1.2 + w2 * 0.6) * (0.25 + depth);

                // Click ripple: an ellipse (flattened by perspective).
                float2 rd = (uv - _Click.xy) * float2(1.0, 2.6);
                float rr = length(rd);
                float rt = _Click.z;
                float rx = rr - rt * 0.25;
                float ring = sin(rx * 90.0) * exp(-pow(rx / 0.05, 2.0)) * saturate(1.0 - rt / 2.5) * step(0.5, _Click.w) * step(_Click.y, hz);
                wave += ring * 2.5;

                float2 ruv = float2(uv.x + wave * _WaveStrength * 0.6, 2.0 * hz - uv.y + wave * _WaveStrength * 1.4);
                ruv.y = max(ruv.y, hz + 0.001);
                float3 refl = Scene(ruv);

                float fres = lerp(0.85, 0.45, depth);
                float3 below = lerp(_WaterTint.rgb, refl, fres);

                // Moon glitter path.
                float path = exp(-pow((uv.x - kMoon.x) / (0.03 + depth * 0.09), 2.0));
                float glit = smoothstep(0.62, 0.8, GradientNoise(float2(uv.x * 80.0, persp * 10.0 - t * 2.0)));
                below += _MoonColor.rgb * path * glit * (0.5 + depth) * 0.9;
                below += float3(0.6, 0.8, 1.0) * saturate(ring) * 0.25;
                // Shore line right at the horizon.
                below += float3(0.4, 0.4, 0.55) * exp(-max(hz - uv.y, 0.0) * 300.0) * 0.5;

                float3 col = uv.y >= hz ? above : below;
                return half4(col * i.color.rgb, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
