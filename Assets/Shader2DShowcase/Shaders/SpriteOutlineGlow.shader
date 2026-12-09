// Sprite outline + glow. Dilates the sprite's alpha with a ring of taps to find the outline band,
// a wider ring gives a soft halo, and a tight inner ring finds the inside edge for a rim light.
// The outline colour is a rainbow that flows around the sprite with a bright highlight chasing it.
// Hover thickens the outline. Works on any sprite with a few pixels of transparent padding.
Shader "Shader2D/Sprite Outline Glow"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        _MainTex ("Sprite", 2D) = "white" {}
        [HDR] _OutlineColor ("Outline Colour", Color) = (0.4, 1.6, 2.4, 1)
        _Rainbow ("Rainbow Amount", Range(0, 1)) = 1
        _RainbowSpeed ("Rainbow Speed", Float) = 0.25
        _Thickness ("Thickness (texels)", Range(0, 12)) = 4
        _Intensity ("Outline Intensity", Float) = 1.6
        _GlowStrength ("Halo Strength", Float) = 1.2
        _RimStrength ("Inner Rim", Float) = 0.8
        _PulseSpeed ("Pulse Speed", Float) = 3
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
                half4 _OutlineColor;
                float _Rainbow;
                float _RainbowSpeed;
                float _Thickness;
                float _Intensity;
                float _GlowStrength;
                float _RimStrength;
                float _PulseSpeed;
            CBUFFER_END

            float A(float2 uv) { return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).a; }

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 uv = i.uv;
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv) * i.color;
                float hover = _Pointer.z;
                float2 px = _MainTex_TexelSize.xy * _Thickness * (1.0 + hover * 0.9);

                float outer = 0.0, halo = 0.0, inner = 1.0;
                [unroll] for (int k = 0; k < 16; k++)
                {
                    float a = (k + 0.5) * TAU / 16.0;
                    float2 dir = float2(cos(a), sin(a));
                    outer = max(outer, A(uv + dir * px));
                    halo += A(uv + dir * px * 2.8);
                    if ((k & 1) == 0) inner = min(inner, A(uv + dir * px * 0.5));
                }
                halo /= 16.0;

                float outline = saturate(outer - tex.a);
                float rim = saturate(tex.a - inner);

                float2 c = uv - 0.5;
                float ang = atan2(c.y, c.x) / TAU;
                float t = _Time.y;
                float3 col = lerp(_OutlineColor.rgb, Rainbow(ang + t * _RainbowSpeed) * 1.8, _Rainbow);
                float pulse = 0.8 + 0.2 * sin(t * _PulseSpeed);
                float chase = pow(saturate(cos((ang - t * 0.4) * TAU)), 30.0) * 4.0;

                // Premultiplied composite: sprite (+ rim) over outline, then an additive halo.
                float3 rgb = tex.rgb * tex.a + rim * col * _RimStrength * tex.a;
                float alpha = tex.a;
                float3 lineCol = col * _Intensity * pulse * (1.0 + chase) * (1.0 + hover * 0.5);
                rgb += lineCol * outline * (1.0 - alpha);
                alpha += outline * (1.0 - alpha);
                rgb += col * saturate(halo * 1.6 - outer * 0.5) * _GlowStrength * pulse * (1.0 - tex.a);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
