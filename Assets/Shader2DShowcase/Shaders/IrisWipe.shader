// Iris wipe. Two pictures trade places through a circle centred on the pointer, with a hard
// rim and a pixelated crumb along the edge, the room-to-room transition used across 2D games.
// The circle opens and closes on its own. Click punches it fully open.
Shader "Shader2D/Iris Wipe"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        _MainTex ("Outside", 2D) = "black" {}
        _NextTex ("Inside", 2D) = "white" {}
        _Pixels ("Edge Pixels", Float) = 42
        _Cycle ("Open Cycle (s)", Float) = 4.5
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
            TEXTURE2D(_NextTex); SAMPLER(sampler_NextTex);

            CBUFFER_START(UnityPerMaterial)
                SHADER2D_POINTER_PROPS
                float4 _MainTex_ST;
                float4 _NextTex_ST;
                float _Pixels;
                float _Cycle;
            CBUFFER_END

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 uv = i.uv;
                float period = max(_Cycle, 0.5);
                float phase = frac(_Time.y / period);
                // Open through the first half, close through the second.
                float open = phase < 0.5 ? smoothstep(0.0, 0.42, phase) : smoothstep(1.0, 0.58, phase);
                open = lerp(open, 1.0, exp(-max(_Click.z, 0.0) * 2.2) * step(0.5, _Click.w));

                float2 center = lerp(float2(0.5, 0.5), _Pointer.xy, _Pointer.z);
                float radius = lerp(0.02, 0.72, open);
                float d = length(uv - center);

                float3 outside = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
                float3 inside = SAMPLE_TEXTURE2D(_NextTex, sampler_NextTex, uv).rgb;

                // Pixel crumbs only near the boundary; the rest of the iris stays smooth.
                float cells = max(_Pixels, 4.0);
                float2 snapped = (floor(uv * cells) + 0.5) / cells;
                float dSnap = length(snapped - center);
                float smoothMask = smoothstep(radius - 0.01, radius + 0.01, d);
                float pixelMask = step(radius, dSnap);
                float near = smoothstep(0.08, 0.0, abs(d - radius));
                float mask = lerp(smoothMask, pixelMask, near);

                float3 col = lerp(inside, outside, mask);
                float rim = StrokeAA(d - radius, 0.008);
                col = lerp(col, float3(0.01, 0.0, 0.02), saturate(rim));
                col += float3(1.4, 1.1, 0.7) * rim * 0.35;
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
