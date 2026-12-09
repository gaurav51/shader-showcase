// Gallery wall behind the 2D exhibits: deep gradient, slow nebula fbm, a faint dot grid that
// glows near the pointer (_WorldPointer, set globally by the camera), drifting bokeh and a vignette.
Shader "Shader2D/Gallery Backdrop"
{
    Properties
    {
        _TopColor ("Top", Color) = (0.05, 0.04, 0.12, 1)
        _BottomColor ("Bottom", Color) = (0.015, 0.012, 0.035, 1)
        _NebulaA ("Nebula A", Color) = (0.35, 0.1, 0.45, 1)
        _NebulaB ("Nebula B", Color) = (0.05, 0.25, 0.45, 1)
        _GridSpacing ("Grid Spacing (world)", Float) = 0.6
    }

    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "PreviewType" = "Plane" }
        ZWrite On
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Shader2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _BottomColor;
                half4 _NebulaA;
                half4 _NebulaB;
                float _GridSpacing;
            CBUFFER_END

            float4 _WorldPointer; // xy = pointer in world space, z = pointer over window

            struct V2F
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 world : TEXCOORD1;
            };

            V2F vert(Attributes2D v)
            {
                V2F o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.world = TransformObjectToWorld(v.positionOS.xyz).xy;
                return o;
            }

            half4 frag(V2F i) : SV_Target
            {
                float t = _Time.y;
                float2 uv = i.uv;
                float2 w = i.world;
                float3 col = lerp(_BottomColor.rgb, _TopColor.rgb, uv.y);

                float n1 = GFbm(w * 0.05 + float2(t * 0.01, 0.0), 5);
                float n2 = GFbm(w * 0.08 - float2(0.0, t * 0.012) + 7.0, 4);
                col += _NebulaA.rgb * smoothstep(0.45, 0.9, n1) * 0.35;
                col += _NebulaB.rgb * smoothstep(0.5, 0.95, n2) * 0.3;

                // Dot grid.
                float2 g = w / _GridSpacing;
                float2 gf = frac(g) - 0.5;
                float dotD = length(gf);
                float near = exp(-length(w - _WorldPointer.xy) * 0.35) * _WorldPointer.z;
                col += float3(0.4, 0.5, 0.9) * (1.0 - smoothstep(0.04, 0.07, dotD)) * (0.06 + near * 0.5);

                // Bokeh drifting upward.
                [unroll] for (int k = 0; k < 2; k++)
                {
                    float2 bg = (w + float2(0.0, -t * (0.15 + k * 0.1))) * (0.18 + k * 0.1) + k * 13.0;
                    float2 bc = floor(bg);
                    float2 bh = Hash22(bc);
                    float d = length(frac(bg) - 0.5 - (bh - 0.5) * 0.6);
                    float b = (1.0 - smoothstep(0.08, 0.12, d)) * step(0.85, bh.x);
                    col += lerp(_NebulaA.rgb, _NebulaB.rgb, bh.y) * b * 0.35;
                }

                float2 v = uv - 0.5;
                col *= 1.0 - dot(v, v) * 1.1;
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
