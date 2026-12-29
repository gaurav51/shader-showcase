// Touch and press feedback: expanding rings from a UV origin, with a soft fill pulse.
// Drive Origin from a click UV, or leave at (0.5, 0.5) for a centered button pulse.
// Trigger by bumping _Burst (0→1→0) or leave Speed running for an idle heartbeat.
Shader "UI/Game/Ripple"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Ripple)]
        [HDR] _RippleColor ("Ripple", Color) = (1.4, 1.5, 1.7, 1)
        _Origin ("Origin (UV)", Vector) = (0.5, 0.5, 0, 0)
        _Burst ("Burst", Range(0, 1)) = 1
        _Speed ("Speed", Range(0.1, 4)) = 1.2
        _Rings ("Rings", Range(1, 4)) = 2
        _Thickness ("Thickness (px)", Range(0.5, 20)) = 4
        _MaxRadius ("Max Radius (px)", Range(8, 400)) = 120
        _Fill ("Fill Pulse", Range(0, 1)) = 0.2
        _Softness ("Softness", Range(0.5, 8)) = 2

        [Header(Shape)]
        _RoundRadius ("Corner Radius (px)", Range(0, 80)) = 0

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

            half4 _RippleColor;
            float4 _Origin;
            float _Burst;
            float _Speed;
            float _Rings;
            float _Thickness;
            float _MaxRadius;
            float _Fill;
            float _Softness;
            float _RoundRadius;

            half4 frag(v2f i) : SV_Target
            {
                half4 tint = UITint(i);
                half4 tex = UISprite(i.uv);
                half shape = UIRoundAlpha(i.uv, _RoundRadius, 0);
                half baseA = tex.a * tint.a * shape;

                float2 px = UIPx(i.uv);
                float2 originPx = (_Origin.xy - 0.5) / px;
                float2 p = (i.uv - 0.5) / px - originPx;
                float d = length(p);

                float t = _Time.y * _Speed;
                float n = max(round(_Rings), 1.0);
                float ring = 0;
                float fill = 0;
                [unroll]
                for (int j = 0; j < 4; j++)
                {
                    float on = step(j + 0.5, n);
                    float ph = frac(t + j / n);
                    float rad = ph * _MaxRadius;
                    float fade = (1.0 - ph) * (1.0 - ph) * on * _Burst;
                    float edge = abs(d - rad) - _Thickness * 0.5;
                    ring += saturate(1.0 - edge / max(_Softness, 0.5)) * fade;
                    fill = max(fill, UICover(d - rad) * fade * _Fill);
                }

                half4 col = half4(tex.rgb * tint.rgb, baseA);
                half rippleA = (half)saturate(max(ring, fill));
                col.rgb += _RippleColor.rgb * rippleA * (1.0h - baseA * 0.35h);
                col.a = max(col.a, rippleA * _RippleColor.a * baseA);
                return UIFinish(i, col);
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
