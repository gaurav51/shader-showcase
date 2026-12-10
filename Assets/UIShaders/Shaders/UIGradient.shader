// Two-colour buttons, banners and backdrops. A white sprite becomes the gradient;
// an icon gets tinted by it. Gloss and the shop-button sweep are built in.
// Stars and vignette are for full-screen backgrounds — leave them at 0 on buttons.
Shader "UI/Game/Gradient"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Gradient)]
        [Enum(Vertical, 0, Horizontal, 1, Diagonal, 2, Radial, 3)] _Mode ("Direction", Float) = 0
        _Angle ("Diagonal Angle", Range(-180, 180)) = 32
        _TopColor ("Color A", Color) = (0.95, 0.78, 0.38, 1)
        _BottomColor ("Color B", Color) = (0.45, 0.18, 0.04, 1)
        _Shift ("Shift", Range(-1, 1)) = 0

        [Header(Button)]
        _Gloss ("Gloss", Range(0, 1.5)) = 0.45
        [HDR] _ShineColor ("Shine", Color) = (1.4, 1.25, 0.9, 1)
        _Shine ("Shine", Range(0, 2)) = 0.65
        _ShineWidth ("Shine Width", Range(0.01, 0.4)) = 0.09
        _ShineAngle ("Shine Angle", Range(-180, 180)) = 30
        _ShineSpeed ("Shine Speed", Range(0, 3)) = 0.38
        _Border ("Border (px)", Float) = 0
        _BorderColor ("Border", Color) = (1, 0.9, 0.55, 1)

        [Header(Shape)]
        _RoundRadius ("Corner Radius (px)", Float) = 0
        _Inset ("Inset (px)", Float) = 1

        [Header(Backdrop)]
        _Vignette ("Vignette", Range(0, 1)) = 0
        _Stars ("Stars", Range(0, 1)) = 0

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

            float _Mode;
            float _Angle;
            half4 _TopColor;
            half4 _BottomColor;
            float _Shift;
            float _Gloss;
            half4 _ShineColor;
            float _Shine;
            float _ShineWidth;
            float _ShineAngle;
            float _ShineSpeed;
            float _Border;
            half4 _BorderColor;
            float _RoundRadius;
            float _Inset;
            float _Vignette;
            float _Stars;

            half4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float t;
                if (_Mode < 0.5) t = uv.y;
                else if (_Mode < 1.5) t = uv.x;
                else if (_Mode < 2.5)
                {
                    float ang = radians(_Angle);
                    float2 dir = float2(cos(ang), sin(ang));
                    float proj = dot(uv, dir);
                    float p0 = dot(float2(0, 0), dir);
                    float p1 = dot(float2(1, 0), dir);
                    float p2 = dot(float2(0, 1), dir);
                    float p3 = dot(float2(1, 1), dir);
                    float pmin = min(min(p0, p1), min(p2, p3));
                    float pmax = max(max(p0, p1), max(p2, p3));
                    t = (proj - pmin) / max(pmax - pmin, 1e-4);
                }
                else t = saturate(length((uv - 0.5) * float2(1.15, 1.0)) * 1.65);

                t = saturate(t + _Shift);
                half3 ramp = lerp(_BottomColor.rgb, _TopColor.rgb, smoothstep(0.0, 1.0, t));

                half4 tint = UITint(i);
                half4 tex = UISprite(uv);
                half4 col;
                col.rgb = tex.rgb * tint.rgb * ramp;
                col.a = tex.a * tint.a * lerp(_BottomColor.a, _TopColor.a, t);

                col.rgb += UIGloss(uv, _Gloss);
                float band = UISweep(uv, _ShineAngle, _ShineWidth, _ShineSpeed, 0.62, 0);
                col.rgb += _ShineColor.rgb * band * _Shine;
                col.rgb += pow(saturate(band), 2.5) * _Shine;

                if (_RoundRadius > 0.5 && _Border > 0.5)
                {
                    float d = UIRoundRect(uv, _RoundRadius, _Inset);
                    float border = saturate(smoothstep(0.8, -0.6, d) - smoothstep(-_Border + 0.8, -_Border - 0.8, d));
                    col.rgb = lerp(col.rgb, _BorderColor.rgb, border);
                }

                float vig = saturate(length((uv - 0.5) * float2(1.15, 1.05)) * 1.45);
                col.rgb *= lerp(1.0, 1.0 - vig, _Vignette);

                if (_Stars > 0.001)
                {
                    float2 g = uv * float2(28, 16);
                    float h = UIHash21(floor(g));
                    float2 f = frac(g) - 0.5;
                    float tw = 0.35 + 0.65 * saturate(sin(_Time.y * (1.5 + h * 3.0) + h * 20.0) * 0.5 + 0.5);
                    float star = step(0.985, h) * exp(-dot(f, f) * 90.0) * tw;
                    col.rgb += star * _Stars * 1.6;
                }

                col.a *= UIRoundAlpha(uv, _RoundRadius, _Inset);
                return UIFinish(i, col);
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
