// Exhibit frame: a rounded panel with a dark inset, a thin border whose gradient flows around
// the perimeter and a soft outer glow. _Highlight (0..1, set per panel) brightens the border
// and glow when the panel is hovered or focused.
Shader "Shader2D/Panel Frame"
{
    Properties
    {
        _FillColor ("Fill", Color) = (0.02, 0.018, 0.04, 1)
        [HDR] _BorderA ("Border A", Color) = (0.3, 0.8, 1.8, 1)
        [HDR] _BorderB ("Border B", Color) = (1.6, 0.35, 1.4, 1)
        _Aspect ("Aspect (w/h)", Float) = 1
        _Inner ("Inner Half Size (UV)", Range(0.3, 0.5)) = 0.44
        _Corner ("Corner Radius", Range(0, 0.2)) = 0.05
        _Highlight ("Highlight", Range(0, 1)) = 0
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
                half4 _FillColor;
                half4 _BorderA;
                half4 _BorderB;
                float _Aspect;
                float _Inner;
                float _Corner;
                float _Highlight;
            CBUFFER_END

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 p = (i.uv - 0.5) * float2(_Aspect, 1.0);
                float t = _Time.y;
                float2 hs = float2(_Inner * _Aspect, _Inner) + 0.012;
                float d = SdRoundBox(p, hs, _Corner);

                float hl = _Highlight;
                float ang = atan2(p.y, p.x) / TAU;
                float flow = 0.5 + 0.5 * sin((ang - t * 0.12) * TAU * 2.0);
                float3 border = lerp(_BorderA.rgb, _BorderB.rgb, flow) * (0.45 + hl * 1.1);

                float fill = FillAA(d);
                float lineW = 0.006 + hl * 0.004;
                float stroke = StrokeAA(d, lineW);
                float glow = exp(-max(d, 0.0) * (60.0 - hl * 35.0)) * (0.12 + hl * 0.55) * (1.0 - fill);

                float3 inset = _FillColor.rgb * (1.0 + 0.6 * smoothstep(-0.05, 0.0, d));
                float3 rgb = inset * fill;
                float alpha = fill;
                rgb = lerp(rgb, border * 1.4, stroke);
                alpha = max(alpha, stroke);
                rgb += border * glow;
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
