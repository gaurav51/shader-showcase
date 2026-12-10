// Gradient-map recolor, the trick action platformers use to swap a character's whole palette
// for a status effect. Luminance is pushed through one of four ramps, and a wipe swaps to the
// next ramp. Click jumps the palette. Hover lifts the values so the highlights flare.
Shader "Shader2D/Sprite Gradient Map"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        _MainTex ("Sprite", 2D) = "white" {}
        _Cycle ("Seconds Per Palette", Float) = 3.4
        _Outline ("Outline Width", Range(0, 0.04)) = 0.012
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
                float _Cycle;
                float _Outline;
            CBUFFER_END

            float3 Cursed(float t)
            {
                float3 c = float3(0.03, 0.0, 0.05);
                c = lerp(c, float3(0.22, 0.02, 0.32), smoothstep(0.12, 0.38, t));
                c = lerp(c, float3(0.7, 0.1, 0.85), smoothstep(0.38, 0.68, t));
                c = lerp(c, float3(1.8, 0.85, 2.2), smoothstep(0.68, 1.0, t));
                return c;
            }

            float3 Burning(float t)
            {
                float3 c = float3(0.04, 0.0, 0.0);
                c = lerp(c, float3(0.55, 0.04, 0.02), smoothstep(0.1, 0.32, t));
                c = lerp(c, float3(1.6, 0.28, 0.02), smoothstep(0.32, 0.58, t));
                c = lerp(c, float3(2.6, 1.5, 0.35), smoothstep(0.58, 0.82, t));
                c = lerp(c, float3(3.0, 2.7, 1.8), smoothstep(0.82, 1.0, t));
                return c;
            }

            float3 Toxic(float t)
            {
                float3 c = float3(0.0, 0.04, 0.02);
                c = lerp(c, float3(0.02, 0.28, 0.08), smoothstep(0.12, 0.36, t));
                c = lerp(c, float3(0.25, 0.85, 0.12), smoothstep(0.36, 0.62, t));
                c = lerp(c, float3(1.5, 2.2, 0.35), smoothstep(0.62, 1.0, t));
                return c;
            }

            float3 Royal(float t)
            {
                float3 c = float3(0.02, 0.03, 0.08);
                c = lerp(c, float3(0.1, 0.16, 0.4), smoothstep(0.12, 0.38, t));
                c = lerp(c, float3(0.85, 0.55, 0.15), smoothstep(0.38, 0.68, t));
                c = lerp(c, float3(2.4, 2.0, 1.1), smoothstep(0.68, 1.0, t));
                return c;
            }

            float3 Ramp(float t, float id)
            {
                float i = fmod(floor(id), 4.0);
                float3 c = Cursed(t);
                c = lerp(c, Burning(t), step(0.5, i));
                c = lerp(c, Toxic(t), step(1.5, i));
                c = lerp(c, Royal(t), step(2.5, i));
                return c;
            }

            float Cover(float2 uv)
            {
                float2 c = saturate(uv);
                float inside = step(0.0, uv.x) * step(uv.x, 1.0) * step(0.0, uv.y) * step(uv.y, 1.0);
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, c).a * inside;
            }

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 uv = i.uv;
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv) * i.color;
                float luma = saturate(Luma(tex.rgb) + _Pointer.z * 0.12);
                float period = max(_Cycle, 0.5);
                float turned = floor(_Time.y / period) + _Click.w;
                float wipe = frac(_Time.y / period);
                // A click restarts the wipe so the new status colour is obvious.
                if (_Click.w > 0.5 && _Click.z < period)
                    wipe = saturate(_Click.z / (period * 0.55));
                float band = smoothstep(wipe - 0.02, wipe + 0.08, uv.x);

                float3 from = Ramp(luma, turned);
                float3 to = Ramp(luma, turned + 1.0);
                float3 rgb = lerp(from, to, band);

                float a = tex.a;
                float outline = 0.0;
                float rad = _Outline * (1.0 + _Pointer.z);
                [unroll] for (int k = 0; k < 8; k++)
                {
                    float ang = (k + 0.5) * TAU / 8.0;
                    outline = max(outline, Cover(uv + float2(cos(ang), sin(ang)) * rad));
                }
                outline = saturate(outline - a);

                float3 col = rgb * a;
                col += float3(0.02, 0.01, 0.04) * outline;
                return half4(col, saturate(a + outline));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
