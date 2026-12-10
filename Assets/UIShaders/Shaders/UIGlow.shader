// Selection halo and rarity glow. Samples the sprite's alpha a few pixels out,
// paints a coloured halo in the empty padding, and lights the inner rim.
// Give the texture empty space around the icon or the halo is clipped by the quad.
Shader "UI/Game/Glow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Halo)]
        [HDR] _GlowColor ("Glow", Color) = (1.0, 0.72, 0.25, 1)
        _Size ("Size (px)", Range(1, 48)) = 14
        _Intensity ("Intensity", Range(0, 4)) = 1.35
        _Pulse ("Pulse", Range(0, 1)) = 0.65
        _PulseSpeed ("Pulse Speed", Range(0, 8)) = 2.2

        [Header(Rim)]
        [HDR] _RimColor ("Inner Rim", Color) = (1, 0.95, 0.75, 1)
        _Rim ("Rim", Range(0, 2)) = 0.55

        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
        [HideInInspector] [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex UIVert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "Assets/UIShaders/Shaders/UIGame.cginc"

            half4 _GlowColor;
            float _Size;
            float _Intensity;
            float _Pulse;
            float _PulseSpeed;
            half4 _RimColor;
            float _Rim;

            half SampleA(float2 uv)
            {
                return UISprite(uv).a;
            }

            half4 frag(v2f i) : SV_Target
            {
                half4 tint = UITint(i);
                half4 tex = UISprite(i.uv);
                float2 px = UIPx(i.uv) * _Size;

                // Two rings: a tight one for the rim, a wide one for the halo.
                const float2 k[8] = {
                    float2(1.00, 0.10), float2(0.40, 0.92), float2(-0.35, 0.90), float2(-0.95, 0.25),
                    float2(-0.85, -0.45), float2(-0.15, -0.98), float2(0.55, -0.80), float2(0.95, -0.30)
                };

                half nearA = 0;
                half farA = 0;
                [unroll]
                for (int n = 0; n < 8; n++)
                {
                    nearA += SampleA(i.uv + k[n] * px * 0.45);
                    farA += SampleA(i.uv + k[n] * px);
                }
                nearA *= 0.125h;
                farA *= 0.125h;

                half a = tex.a;
                half halo = saturate(farA * (1.0h - a));
                half rim = saturate(a - nearA);

                float pulse = lerp(1.0, 0.62 + 0.38 * sin(_Time.y * _PulseSpeed), _Pulse);

                half coverage = max(a, halo * saturate(_GlowColor.a));
                half3 premul = tex.rgb * tint.rgb * a;
                premul += _GlowColor.rgb * halo * _Intensity * pulse;
                premul += _RimColor.rgb * rim * _Rim * pulse;
                premul *= tint.a;
                half alpha = coverage * tint.a;

                half4 col;
                col.a = alpha;
                col.rgb = premul / max(alpha, 1e-4h);
                return UIFinish(i, col);
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
