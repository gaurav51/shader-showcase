// Metaball lava lamp. Wax blobs drift on Lissajous paths and add up an inverse-square field;
// pools at the top and bottom join in. The iso-surface is shaded from the field's gradient
// (a fake normal), giving a soft rim and a specular glint, then coloured by height. The glass
// capsule has a refracted backdrop, a rim and a highlight streak. Hover to drop in a blob.
Shader "Shader2D/Lava Lamp 2D"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        [HDR] _HotColor ("Hot Wax (bottom)", Color) = (2.6, 0.7, 0.2, 1)
        [HDR] _CoolColor ("Cool Wax (top)", Color) = (1.6, 0.15, 0.8, 1)
        _LiquidColor ("Liquid", Color) = (0.12, 0.03, 0.12, 1)
        _BlobSize ("Blob Size", Range(0.02, 0.2)) = 0.085
        _Speed ("Speed", Float) = 0.35
        _Threshold ("Threshold", Range(0.3, 3)) = 1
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
                half4 _HotColor;
                half4 _CoolColor;
                half4 _LiquidColor;
                float _BlobSize;
                float _Speed;
                float _Threshold;
            CBUFFER_END

            static const float2 kCenter = float2(0.5, 0.5);
            static const float2 kHalf = float2(0.2, 0.42);

            float Field(float2 p)
            {
                float t = _Time.y * _Speed;
                float f = 0.0;
                [unroll] for (int k = 0; k < 8; k++)
                {
                    float h = Hash11(k * 3.71 + 1.0);
                    float h2 = Hash11(k * 9.13 + 2.0);
                    float y = 0.5 + 0.36 * sin(t * (0.5 + h * 0.6) + h2 * TAU);
                    float x = 0.5 + 0.12 * sin(t * (0.7 + h2 * 0.8) + h * 17.0);
                    float r = _BlobSize * (0.7 + h * 0.6);
                    float2 d = p - float2(x, y);
                    f += r * r / (dot(d, d) + 1e-4);
                }
                // Pointer blob.
                float2 dp = p - _Pointer.xy;
                f += _Pointer.z * (_BlobSize * 1.1) * (_BlobSize * 1.1) / (dot(dp, dp) + 1e-4);
                // Pools at the bottom and top of the lamp.
                f += 0.07 / max(p.y - 0.04, 0.004);
                f += 0.035 / max(0.95 - p.y, 0.004);
                return f;
            }

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _Time.y;

                // Background behind the lamp.
                float3 col = lerp(float3(0.05, 0.02, 0.07), float3(0.02, 0.01, 0.03), uv.y);

                // Glass capsule.
                float glass = SdRoundBox(uv - kCenter, kHalf, 0.18);
                float inside = FillAA(glass);

                float f = Field(uv);
                float e = 0.002;
                float2 grad = float2(Field(uv + float2(e, 0)) - Field(uv - float2(e, 0)), Field(uv + float2(0, e)) - Field(uv - float2(0, e))) / (2.0 * e);
                float3 n = normalize(float3(-grad * 0.012, 1.0));

                float iso = f - _Threshold;
                float wax = saturate(iso / max(fwidth(f), 1e-4) + 0.5);
                float3 L = normalize(float3(-0.4, 0.6, 0.8));
                float diff = saturate(dot(n, L));
                float spec = pow(saturate(dot(reflect(-L, n), float3(0, 0, 1))), 30.0);
                float rimW = 1.0 - n.z;
                float3 waxCol = lerp(_HotColor.rgb, _CoolColor.rgb, smoothstep(0.1, 0.9, uv.y));
                waxCol = waxCol * (0.45 + 0.55 * diff) + rimW * waxCol * 0.6 + spec * 1.2;

                // Liquid with glow from the wax around it (soft field falloff).
                float3 liquid = _LiquidColor.rgb + waxCol * saturate(f / _Threshold) * 0.18;
                float3 lamp = lerp(liquid, waxCol, wax);
                // Rising micro bubbles.
                float2 bg = (uv - float2(0.0, t * 0.08)) * float2(30.0, 30.0);
                float2 bc = floor(bg);
                float2 bh = Hash22(bc);
                float bub = step(0.93, bh.x) * StrokeAA(length(frac(bg) - 0.5) - 0.12, 0.03);
                lamp += bub * 0.25 * (1.0 - wax);

                // Glass rim and highlight streak.
                float rim = StrokeAA(glass, 0.006);
                float edgeShade = smoothstep(-0.08, 0.0, glass);
                lamp *= 1.0 - edgeShade * 0.5;
                float streak = FillAA(SdRoundBox(uv - float2(0.36, 0.56), float2(0.018, 0.26), 0.018)) * 0.35;
                lamp += streak;
                col = lerp(col, lamp, inside);
                col += float3(0.8, 0.5, 0.9) * rim * 0.5;
                // Caps.
                float cap = FillAA(SdRoundBox(uv - float2(0.5, 0.045), float2(0.17, 0.035), 0.01));
                cap = max(cap, FillAA(SdRoundBox(uv - float2(0.5, 0.955), float2(0.12, 0.03), 0.01)));
                float3 metal = lerp(float3(0.25, 0.22, 0.3), float3(0.85, 0.8, 0.9), 0.5 + 0.5 * sin(uv.x * 40.0));
                col = lerp(col, metal * 0.7, cap);
                // Warm glow on the backdrop.
                col += _HotColor.rgb * 0.05 * (1.0 - inside) * exp(-abs(uv.x - 0.5) * 6.0);
                return half4(col * i.color.rgb, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
