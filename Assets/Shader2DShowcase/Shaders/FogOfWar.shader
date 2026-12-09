// Fog of war over a map texture. Light sources (a wandering torch, and the pointer as a
// lantern) carve a visibility mask whose edge is wobbled by noise. Visible ground is warmly
// lit with flicker; hidden ground is dimmed, desaturated and buried under two layers of
// drifting fbm fog with lit wisps along the reveal edge. Click to drop a flare that fades out.
Shader "Shader2D/Fog of War"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        _MainTex ("Map", 2D) = "white" {}
        _FogColor ("Fog Colour", Color) = (0.08, 0.09, 0.14, 1)
        _FogLight ("Fog Highlight", Color) = (0.35, 0.38, 0.5, 1)
        [HDR] _TorchColor ("Torch Light", Color) = (2.0, 1.25, 0.6, 1)
        _RevealRadius ("Lantern Radius", Range(0.05, 0.5)) = 0.2
        _EdgeNoise ("Edge Noise", Range(0, 0.2)) = 0.07
        _ExploredBrightness ("Explored Brightness", Range(0, 1)) = 0.16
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
                half4 _FogColor;
                half4 _FogLight;
                half4 _TorchColor;
                float _RevealRadius;
                float _EdgeNoise;
                float _ExploredBrightness;
            CBUFFER_END

            float Light(float2 uv, float2 pos, float radius, float edgeN)
            {
                float d = length(uv - pos) + (edgeN - 0.5) * _EdgeNoise * 2.0;
                return 1.0 - smoothstep(radius * 0.55, radius, d);
            }

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _Time.y;
                half4 map = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);

                float edgeN = GFbm(uv * 9.0 + t * 0.25, 3);
                float flick = 0.88 + 0.12 * sin(t * 11.0) * sin(t * 4.3 + 1.0);

                // Wandering torch on a Lissajous path.
                float2 torch = float2(0.5 + 0.3 * sin(t * 0.37), 0.5 + 0.28 * sin(t * 0.53 + 1.2));
                float vis = Light(uv, torch, 0.17 * flick, edgeN);
                float lit = exp(-length(uv - torch) * 7.0) * flick;
                // Pointer lantern.
                float lv = Light(uv, _Pointer.xy, _RevealRadius, edgeN) * _Pointer.z;
                vis = max(vis, lv);
                lit = max(lit, exp(-length(uv - _Pointer.xy) * 5.0) * _Pointer.z);
                // Click flare, burning out over 4 s.
                float flare = step(0.5, _Click.w) * saturate(1.0 - _Click.z / 4.0);
                vis = max(vis, Light(uv, _Click.xy, 0.25 * flare + 0.001, edgeN) * step(0.01, flare));
                lit = max(lit, exp(-length(uv - _Click.xy) * 5.0) * flare);

                // Lit ground.
                float3 ground = map.rgb * (0.35 + _TorchColor.rgb * lit * 0.9);
                // Remembered ground (under thin fog): dim + desaturated.
                float3 explored = lerp(Luma(map.rgb).xxx, map.rgb, 0.3) * _ExploredBrightness;
                float3 col = lerp(explored, ground, vis);

                // Fog layers.
                float f1 = GFbm(uv * 3.0 + float2(t * 0.05, t * 0.02), 5);
                float f2 = GFbm(uv * 6.0 - float2(t * 0.08, -t * 0.03) + 5.0, 4);
                float fog = saturate(f1 * 0.7 + f2 * 0.5 - 0.15);
                float3 fogCol = lerp(_FogColor.rgb, _FogLight.rgb, smoothstep(0.35, 0.9, fog));
                float density = (1.0 - vis) * (0.55 + 0.45 * fog);
                // Wisps glow where the fog meets the light.
                float rim = saturate(vis * (1.0 - vis) * 4.0) * fog;
                fogCol += _TorchColor.rgb * rim * 0.25;
                col = lerp(col, fogCol, density);
                col += _TorchColor.rgb * rim * 0.12;
                return half4(col * i.color.rgb, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
