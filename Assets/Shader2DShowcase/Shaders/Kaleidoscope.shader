// Kaleidoscope. Polar coordinates are folded into one mirrored wedge (abs of the angle modulo
// the segment), then the wedge is zoomed and rotated over time and filled with animated
// Voronoi "glass" cells over domain-warped fbm, so every wedge repeats the same stained glass.
// Lead lines come from the Voronoi border distance. The pointer sets the segment count.
Shader "Shader2D/Kaleidoscope"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        _Segments ("Segments", Range(3, 16)) = 8
        _Zoom ("Zoom", Float) = 3.2
        _Speed ("Speed", Float) = 0.25
        _Saturation ("Saturation", Range(0, 1.5)) = 1
        _LeadWidth ("Lead Line Width", Range(0, 0.15)) = 0.05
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
                float _Segments;
                float _Zoom;
                float _Speed;
                float _Saturation;
                float _LeadWidth;
            CBUFFER_END

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float t = _Time.y * _Speed;
                float r = length(p);
                float a = atan2(p.y, p.x) + t * 0.6;

                float segs = floor(lerp(_Segments, 3.0 + _Pointer.x * 13.0, _Pointer.z) + 0.5);
                float w = TAU / segs;
                a = abs(fmod(a + 100.0 * w, w) - w * 0.5);
                float2 q = float2(cos(a), sin(a)) * r;

                // Breathing zoom; content flows outward.
                float2 c = q * _Zoom * (0.9 + 0.1 * sin(t * 1.7)) - float2(t * 1.3, 0.0);
                float2 warp = float2(GFbm(c * 0.6 + t, 3), GFbm(c * 0.6 - t + 4.0, 3)) - 0.5;
                c += warp * 1.2;

                float3 v = Voronoi(c, t * 2.0);
                float hue = frac(v.z * 0.6 + t * 0.15 + r * 0.25);
                float3 glass = HsvToRgb(float3(hue, 0.75 * _Saturation, 1.0));
                float shade = 0.55 + 0.45 * (1.0 - v.x);              // cells brighter at their centre
                float3 col = glass * shade * (0.8 + 0.6 * GFbm(c * 2.0, 2));

                float lead = 1.0 - smoothstep(_LeadWidth * 0.5, _LeadWidth, v.y);
                col = lerp(col, float3(0.02, 0.015, 0.03), lead);

                // Central jewel and radial light.
                float jewel = 1.0 - smoothstep(0.08, 0.1, r);
                col = lerp(col, Rainbow(t * 0.5) * 1.6 + 0.3, jewel);
                col += Rainbow(t * 0.3 + r) * exp(-r * 3.0) * 0.35;
                // Circular frame.
                float frame = smoothstep(0.92, 0.94, r);
                col = lerp(col, float3(0.03, 0.02, 0.05), frame);
                col += float3(0.9, 0.7, 0.4) * StrokeAA(r - 0.93, 0.006) * 1.2;
                return half4(col * i.color.rgb, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
