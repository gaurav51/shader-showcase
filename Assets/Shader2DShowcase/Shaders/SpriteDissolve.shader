// Sprite dissolve with a burning edge. A threshold sweeps through a mask made from fbm noise
// plus distance to an origin (the last click, else the bottom), so the sprite burns away from
// that point. Pixels just past the threshold glow on a black-body ramp, a wider band chars the
// sprite, and embers rise from the freshly burnt area. Loops on its own; click to burn from there.
Shader "Shader2D/Sprite Dissolve"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        _MainTex ("Sprite", 2D) = "white" {}
        _Progress ("Progress (when Auto = 0)", Range(0, 1)) = 0.4
        [Toggle] _Auto ("Auto Loop", Float) = 1
        _LoopSeconds ("Loop Seconds", Float) = 5
        _NoiseScale ("Noise Scale", Float) = 7
        _EdgeWidth ("Burn Edge Width", Range(0.005, 0.2)) = 0.06
        _CharWidth ("Char Width", Range(0, 0.3)) = 0.12
        _EdgeBoost ("Edge Intensity", Float) = 2.2
        _EmberDensity ("Ember Density", Float) = 26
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
                float _CharWidth;
                float _EdgeBoost;
                float _EmberDensity;
            CBUFFER_END

            float2 Origin() { return _Click.w > 0.5 ? _Click.xy : float2(0.5, -0.05); }

            float Mask(float2 uv)
            {
                float n = GFbm(uv * _NoiseScale, 4);
                float d = length(uv - Origin());
                return saturate(n * 0.45 + d * 0.75);
            }

            float Progress()
            {
                if (_Auto < 0.5) return _Progress;
                // After a click restart from fully intact; otherwise loop on time.
                float t = _Click.w > 0.5 ? _Click.z / _LoopSeconds : _Time.y / _LoopSeconds;
                float ph = frac(t);
                // hold intact -> burn away -> hold gone -> reform
                float burn = smoothstep(0.08, 0.55, ph);
                float reform = smoothstep(0.7, 0.98, ph);
                return burn * (1.0 - reform);
            }

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 uv = i.uv;
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv) * i.color;
                float p = Progress();
                float thr = p * (1.3 + _EdgeWidth) - _EdgeWidth; // progress 0 => nothing burnt, 1 => everything
                float m = Mask(uv);
                float k = m - thr;                                // < 0 : gone

                float3 rgb = tex.rgb;
                float alpha = tex.a * step(0.0, k);

                // Char band darkens and browns the sprite ahead of the fire.
                float charAmt = 1.0 - smoothstep(_EdgeWidth, _EdgeWidth + _CharWidth, k);
                rgb = lerp(rgb, rgb * float3(0.25, 0.12, 0.06), charAmt * 0.85);

                // Burning edge.
                float edge = 1.0 - saturate(k / _EdgeWidth);
                float3 fire = FireRamp(edge) * _EdgeBoost * step(0.0, k) * edge;
                float3 col = rgb * alpha + fire * tex.a;

                // Embers rising from recently burnt pixels (that were part of the sprite).
                float t = _Time.y;
                float2 g = uv * _EmberDensity;
                g.y -= t * 3.0;
                float2 cell = floor(g);
                float2 h = Hash22(cell);
                float2 f = frac(g) - 0.5 - (h - 0.5) * 0.7;
                f.x += sin(t * 3.0 + h.y * 20.0) * 0.15;
                float spark = exp(-dot(f, f) * 60.0) * step(0.72, h.x);
                float2 below = uv - float2(0.0, 0.06 + h.y * 0.08);
                float km = Mask(below) - thr;
                float fresh = smoothstep(-0.2, -0.02, km) * (1.0 - step(0.0, km));
                float src = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, below).a;
                col += FireRamp(0.65 + h.y * 0.35) * spark * fresh * src * 1.5 * step(0.001, p);

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
