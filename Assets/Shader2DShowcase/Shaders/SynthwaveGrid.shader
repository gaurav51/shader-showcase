// Synthwave horizon. A banded sun sits on a two-layer mountain silhouette; below the horizon a
// perspective grid scrolls toward the camera, with a neon centre line and a sun reflection.
// The pointer slides the sun along the sky. A click sends a pulse down the road.
Shader "Shader2D/Synthwave Grid"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        [HDR] _SunColor ("Sun", Color) = (2.6, 1.15, 0.35, 1)
        [HDR] _GridColor ("Grid", Color) = (1.8, 0.25, 0.85, 1)
        [HDR] _RoadColor ("Road", Color) = (0.35, 1.4, 1.8, 1)
        _Horizon ("Horizon", Range(0.3, 0.7)) = 0.55
        _Scroll ("Scroll Speed", Float) = 0.45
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
                half4 _SunColor;
                half4 _GridColor;
                half4 _RoadColor;
                float _Horizon;
                float _Scroll;
            CBUFFER_END

            float ThinLine(float coord)
            {
                float w = max(fwidth(coord) * 1.35, 0.015);
                float d = abs(frac(coord + 0.5) - 0.5);
                return 1.0 - smoothstep(w, w * 2.4, d);
            }

            float Ridge(float x, float seed, float amp)
            {
                return (Fbm(float2(x * 3.2 + seed, 2.7), 5) - 0.38) * amp;
            }

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 uv = i.uv;
                float yH = _Horizon;
                float sunX = lerp(0.5 + sin(_Time.y * 0.15) * 0.08, _Pointer.x, _Pointer.z);
                float2 sun = float2(sunX, yH + 0.1);

                // Sky: hot at the horizon, violet overhead.
                float skyT = smoothstep(yH - 0.02, 1.0, uv.y);
                float3 sky = lerp(float3(0.55, 0.08, 0.28), float3(0.03, 0.0, 0.08), skyT);
                sky += float3(0.45, 0.12, 0.05) * exp(-abs(uv.y - yH) * 7.0) * 0.6;

                float2 sd = (uv - sun) * float2(1.0, 1.2);
                float sunD = length(sd);
                float disk = smoothstep(0.125, 0.112, sunD);
                // Horizontal cuts, thicker toward the bottom of the disc.
                float below = saturate((sun.y - uv.y) / 0.13);
                float period = lerp(0.008, 0.032, below);
                float sy = frac((sun.y - uv.y) / period);
                float gap = lerp(0.25, 0.72, below);
                float stripe = smoothstep(gap, gap - 0.12, sy);
                float cut = lerp(1.0, stripe, smoothstep(0.0, 0.02, below));
                float glow = exp(-sunD * 7.5);

                float3 col = sky;
                col += _SunColor.rgb * glow * 0.45;
                col += _SunColor.rgb * disk * cut;

                // Stars above the ridge line, kept out of the sun.
                float2 sg = uv * float2(36.0, 22.0);
                float2 sc = floor(sg);
                float2 sf = frac(sg) - 0.5;
                float sh = Hash21(sc);
                float star = exp(-dot(sf, sf) * lerp(40.0, 140.0, sh)) * step(0.965, sh);
                star *= step(yH + 0.08, uv.y) * (1.0 - disk) * (0.55 + 0.45 * sin(_Time.y * 2.0 + sh * 30.0));
                col += star * float3(0.85, 0.9, 1.1) * 0.9;

                // Two ridges sitting on the horizon. Fill only the sky side so the floor stays a grid.
                float back = yH + 0.015 + Ridge(uv.x, 2.0, 0.16);
                float front = yH + Ridge(uv.x + 4.0, 9.0, 0.22);
                float backM = step(uv.y, back) * step(yH, uv.y);
                float frontM = step(uv.y, front) * step(yH, uv.y);
                float backRim = StrokeAA(uv.y - back, 0.003) * step(yH, back);
                float frontRim = StrokeAA(uv.y - front, 0.0035) * step(yH - 0.005, front);
                col = lerp(col, float3(0.08, 0.02, 0.1), backM);
                col += _GridColor.rgb * backRim * 0.45;
                col = lerp(col, float3(0.03, 0.01, 0.05), frontM);
                col += _RoadColor.rgb * frontRim * 0.85;

                // Perspective floor: 1/depth packs lines into the horizon and spreads them at the camera.
                float depth = saturate((yH - uv.y) / max(yH, 0.2));
                float z = 1.0 / max(depth, 0.025);
                float x = (uv.x - 0.5) * z;
                float fade = smoothstep(0.0, 0.07, depth);
                float grid = max(ThinLine(x * 4.5), ThinLine(z * 0.85 - _Time.y * _Scroll));
                grid *= fade * step(uv.y, yH);
                float road = exp(-abs(uv.x - 0.5) * (6.0 + (1.0 - depth) * 18.0)) * fade * step(uv.y, yH);
                // A click sends a bright band from the horizon toward the camera.
                float pulseZ = lerp(28.0, 1.0, saturate(_Click.z / 1.35));
                float pulse = exp(-abs(z - pulseZ) * 0.22) * saturate(1.0 - _Click.z / 1.5) * step(0.5, _Click.w);
                pulse *= fade * step(uv.y, yH);

                col += _GridColor.rgb * grid * (0.55 + 0.45 * fade);
                col += _RoadColor.rgb * road * 0.55;
                col += _SunColor.rgb * exp(-abs(uv.x - sunX) * 22.0) * smoothstep(yH, yH - 0.22, uv.y) * smoothstep(yH - 0.42, yH - 0.05, uv.y) * 0.4;
                col += _RoadColor.rgb * pulse * (0.4 + road * 2.0);

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
