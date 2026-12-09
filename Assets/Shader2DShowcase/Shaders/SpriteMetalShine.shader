// Embossed metal sprite with a shine sweep. The sprite's red channel is read as a height map:
// central differences give a normal, which is lit by a light that follows the pointer (or
// orbits), reflects a banded fake environment for a polished-metal look and gets a gradient-mapped
// gold tint. A diagonal glint sweeps across on a timer (and on click) and star sparkles twinkle.
Shader "Shader2D/Sprite Metal Shine"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        _MainTex ("Height Sprite (R = height, A = mask)", 2D) = "white" {}
        _DarkColor ("Metal Dark", Color) = (0.07, 0.022, 0.002, 1)
        _MidColor ("Metal Mid", Color) = (0.72, 0.32, 0.03, 1)
        _LightColor ("Metal Light", Color) = (1.0, 0.82, 0.42, 1)
        _Bump ("Bump Strength", Float) = 5
        _SweepEvery ("Sweep Every (s)", Float) = 2.6
        _SweepWidth ("Sweep Width", Range(0.01, 0.3)) = 0.07
        [HDR] _SweepColor ("Sweep Colour", Color) = (1.6, 1.3, 0.7, 1)
        _Sparkles ("Sparkles", Range(0, 2)) = 1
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
                float4 _MainTex_TexelSize;
                half4 _DarkColor;
                half4 _MidColor;
                half4 _LightColor;
                float _Bump;
                float _SweepEvery;
                float _SweepWidth;
                half4 _SweepColor;
                float _Sparkles;
            CBUFFER_END

            float H(float2 uv) { return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).r; }

            float3 GoldRamp(float t)
            {
                t = saturate(t);
                return t < 0.5 ? lerp(_DarkColor.rgb, _MidColor.rgb, t * 2.0) : lerp(_MidColor.rgb, _LightColor.rgb, t * 2.0 - 1.0);
            }

            float Star(float2 p, float size)
            {
                p /= size;
                float s = exp(-abs(p.x) * 18.0) * exp(-abs(p.y) * 2.2) + exp(-abs(p.y) * 18.0) * exp(-abs(p.x) * 2.2);
                return s + exp(-dot(p, p) * 30.0);
            }

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 uv = i.uv;
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv) * i.color;
                float t = _Time.y;

                float2 e = _MainTex_TexelSize.xy * 1.5;
                float dx = H(uv + float2(e.x, 0)) - H(uv - float2(e.x, 0));
                float dy = H(uv + float2(0, e.y)) - H(uv - float2(0, e.y));
                float3 n = normalize(float3(-dx * _Bump, -dy * _Bump, 1.0));

                float2 lp = lerp(float2(cos(t * 0.7), sin(t * 0.7)) * 0.6, (_Pointer.xy - 0.5) * 2.0, _Pointer.z);
                float3 L = normalize(float3(lp, 0.9));
                float3 V = float3(0, 0, 1);
                float diff = saturate(dot(n, L));
                float spec = pow(saturate(dot(reflect(-L, n), V)), 48.0);

                // Fake environment: horizontal bands seen in the reflection vector.
                float3 r = reflect(-V, n);
                float env = 0.5 + 0.5 * sin(r.y * 7.0 + r.x * 2.0 + 1.2);
                env = env * env;

                float h = tex.r;
                float3 col = GoldRamp(diff * 0.65 + env * 0.35 + (h - 0.5) * 0.25);
                col += _LightColor.rgb * spec * 1.1;

                // Diagonal sweep on a timer, plus one on every click.
                float diag = (uv.x + uv.y) * 0.5;
                float ph = frac(t / _SweepEvery) * 2.2 - 0.6;
                float sweep = exp(-pow((diag - ph) / _SweepWidth, 2.0));
                float cph = _Click.z * 1.6 - 0.4;
                sweep += exp(-pow((diag - cph) / (_SweepWidth * 1.6), 2.0)) * step(0.5, _Click.w) * step(_Click.z, 1.5) * 1.5;
                col += _SweepColor.rgb * sweep * (0.4 + 0.6 * env);

                // Sparkles on a jittered grid.
                float sp = 0.0;
                float2 g = uv * 5.0;
                float2 cell = floor(g);
                float2 hsh = Hash22(cell + 3.0);
                float phase = frac(t * (0.35 + hsh.x * 0.3) + hsh.y);
                float tw = smoothstep(0.0, 0.1, phase) * (1.0 - smoothstep(0.1, 0.3, phase));
                sp = Star(frac(g) - 0.25 - hsh * 0.5, 0.18) * tw;
                col += _SweepColor.rgb * sp * _Sparkles * step(0.6, tex.a);

                return half4(col * tex.a, tex.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
