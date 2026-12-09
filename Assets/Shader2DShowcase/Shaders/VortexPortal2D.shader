// Swirling vortex portal. Space is rotated by an angle that grows toward the centre (1/r twist),
// then fbm is sampled in that twisted space and coloured by radius, so arms spiral inward. A
// starfield behind is lensed toward the hole, the event horizon has a bright photon ring and
// sparks spiral in along log-spirals. Hover spins it up; click sends out a shock ring.
Shader "Shader2D/Vortex Portal 2D"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        [HDR] _InnerColor ("Inner Colour", Color) = (2.4, 0.6, 3.0, 1)
        [HDR] _OuterColor ("Outer Colour", Color) = (0.2, 1.4, 2.6, 1)
        _Twist ("Twist", Float) = 2.2
        _Spin ("Spin Speed", Float) = 0.9
        _Arms ("Spiral Arms", Float) = 3
        _HoleRadius ("Hole Radius", Range(0.05, 0.4)) = 0.15
        _Radius ("Portal Radius", Range(0.3, 1)) = 0.82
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
                half4 _InnerColor;
                half4 _OuterColor;
                float _Twist;
                float _Spin;
                float _Arms;
                float _HoleRadius;
                float _Radius;
            CBUFFER_END

            float3 Stars(float2 p)
            {
                float3 c = 0;
                [unroll] for (int k = 0; k < 2; k++)
                {
                    float2 g = p * (12.0 + k * 9.0) + k * 3.1;
                    float2 cell = floor(g);
                    float2 h = Hash22(cell);
                    float d = length(frac(g) - 0.5 - (h - 0.5) * 0.7);
                    c += step(0.82, h.x) * exp(-d * d * 160.0) * lerp(float3(0.7, 0.8, 1.2), float3(1.2, 0.8, 1.0), h.y);
                }
                return c;
            }

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float t = _Time.y;
                float r = length(p);
                float spinT = t * _Spin * (1.0 + _Pointer.z * 1.8);

                // Lensed starfield background.
                float lens = 1.0 - 0.22 / (r * r * 6.0 + 0.3);
                float2 sp = mul(Rot2(0.25 / (r + 0.3) + t * 0.05), p * lens);
                float3 col = float3(0.015, 0.01, 0.035) + Stars(sp * 0.9 + 3.0);
                col += float3(0.25, 0.1, 0.4) * GFbm(p * 1.6 + 9.0, 3) * 0.35;

                // Twisted noise.
                float twist = _Twist / (r + 0.12) + spinT;
                float2 q = mul(Rot2(twist), p);
                float n = GFbm(q * 2.4 + float2(0.0, t * 0.15), 5);
                float ang = atan2(q.y, q.x);
                float arms = 0.5 + 0.5 * sin(ang * _Arms + log(r + 1e-3) * 4.0);
                float body = saturate(n * 0.9 + arms * 0.55 - 0.25);

                float radial = saturate((r - _HoleRadius) / (_Radius - _HoleRadius));
                float3 swirl = lerp(_InnerColor.rgb, _OuterColor.rgb, radial) * body * body * 1.6;
                float edgeFade = 1.0 - smoothstep(_Radius - 0.18, _Radius, r);
                float innerFade = smoothstep(_HoleRadius - 0.01, _HoleRadius + 0.08, r);
                col += swirl * edgeFade * innerFade;

                // Outer rim ring.
                float rim = exp(-pow((r - _Radius + 0.06) / 0.035, 2.0)) * (0.6 + 0.4 * sin(ang * 6.0 - t * 4.0));
                col += _OuterColor.rgb * rim * 0.6;

                // Event horizon + photon ring.
                float hole = 1.0 - smoothstep(_HoleRadius - 0.015, _HoleRadius + 0.01, r);
                col = lerp(col, float3(0, 0, 0), hole);
                col += lerp(_InnerColor.rgb, float3(3, 3, 3), 0.4) * exp(-pow((r - _HoleRadius) / 0.012, 2.0)) * (1.2 + 0.4 * sin(t * 5.0));

                // Infalling sparks on log spirals.
                [unroll] for (int k = 0; k < 24; k++)
                {
                    float h = Hash11(k * 7.13);
                    float life = frac(t * (0.18 + h * 0.12) + h);
                    float sr = lerp(_Radius * 1.05, _HoleRadius, life * life);
                    float sa = h * TAU + life * (5.0 + h * 3.0) + spinT * 0.5;
                    float2 spos = float2(cos(sa), sin(sa)) * sr;
                    float d = length(p - spos);
                    col += lerp(_OuterColor.rgb, float3(2.5, 2.5, 2.5), life) * exp(-d * d * 9000.0) * 1.4 * smoothstep(0.0, 0.1, life);
                }

                // Click shock ring.
                float2 cuv = i.uv;
                float ring = ClickRing(cuv, _Click, 0.9, 0.025, 1.0);
                col += _InnerColor.rgb * ring * 0.8;

                return half4(col * i.color.rgb, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
