// Creeping frost. A threshold sweeps through fbm plus distance from an origin (the last click,
// otherwise the bottom), so ice claims the sprite from that point and then recedes. Frozen
// pixels pick up Voronoi facets, a cold tint, hairline crystal borders and twinkling sparkles,
// and the lookup is nudged so the glass looks slightly refractive. Hover thaws a hole.
Shader "Shader2D/Sprite Frost"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        _MainTex ("Sprite", 2D) = "white" {}
        _Progress ("Progress (when Auto = 0)", Range(0, 1)) = 0.45
        [Toggle] _Auto ("Auto Loop", Float) = 1
        _LoopSeconds ("Loop Seconds", Float) = 7
        _NoiseScale ("Noise Scale", Float) = 5.5
        _EdgeWidth ("Frost Edge", Range(0.005, 0.15)) = 0.045
        [HDR] _EdgeColor ("Edge", Color) = (1.3, 1.8, 2.4, 1)
        [HDR] _SparkColor ("Sparkles", Color) = (1.8, 2.2, 2.8, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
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
                float _Progress;
                float _Auto;
                float _LoopSeconds;
                float _NoiseScale;
                float _EdgeWidth;
                half4 _EdgeColor;
                half4 _SparkColor;
            CBUFFER_END

            float2 Origin() { return _Click.w > 0.5 ? _Click.xy : float2(0.5, -0.02); }

            float Mask(float2 uv)
            {
                float n = GFbm(uv * _NoiseScale, 4);
                float d = length(uv - Origin());
                // Hover pushes the mask up near the pointer, which thaws a soft hole.
                float thaw = exp(-length(uv - _Pointer.xy) * 6.5) * _Pointer.z;
                return saturate(n * 0.5 + d * 0.62 + thaw * 0.5);
            }

            float Progress()
            {
                if (_Auto < 0.5) return _Progress;
                float t = _Click.w > 0.5 ? _Click.z / _LoopSeconds : _Time.y / _LoopSeconds;
                float ph = frac(t);
                float grow = smoothstep(0.05, 0.48, ph);
                float thaw = smoothstep(0.62, 0.92, ph);
                return grow * (1.0 - thaw);
            }

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 uv = i.uv;
                float p = Progress();
                float thr = p * (1.25 + _EdgeWidth) - _EdgeWidth * 0.25;
                float m = Mask(uv);
                float frost = 1.0 - smoothstep(0.0, 0.03, m - thr);
                float edge = (1.0 - smoothstep(0.0, _EdgeWidth, abs(m - thr))) * step(0.02, p) * step(p, 0.98);

                float3 vor = Voronoi(uv * 8.0, _Time.y * 0.12);
                float facet = lerp(0.72, 1.2, vor.z);
                float borders = smoothstep(0.05, 0.012, vor.y);

                float2 refr = (float2(vor.z, Hash21(floor(uv * 8.0))) - 0.5) * 0.014 * frost;
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + refr) * i.color;
                float alpha = tex.a;

                float3 ice = lerp(float3(0.45, 0.68, 0.92), float3(0.82, 0.94, 1.0), facet);
                float3 rgb = lerp(tex.rgb, tex.rgb * ice + float3(0.12, 0.22, 0.32) * facet, frost * 0.9);
                rgb += float3(0.55, 0.8, 1.0) * borders * frost * 0.45;
                rgb = lerp(rgb, _EdgeColor.rgb, saturate(edge));

                float2 cell = floor(uv * 46.0);
                float twinkle = 0.5 + 0.5 * sin(_Time.y * 5.0 + Hash21(cell) * 20.0);
                float spark = step(0.982, Hash21(cell + floor(_Time.y * 3.0))) * twinkle * frost;

                float3 col = rgb * alpha + _SparkColor.rgb * spark * alpha;
                col += _EdgeColor.rgb * edge * alpha * 0.65;
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
