// Health, mana, XP and the radial cooldown on a skill icon.
// _Fill is 0..1. Horizontal and Vertical are juicy pill bars (white sprite + radius).
// Radial keeps the icon and darkens the part still cooling down, with a clock hand.
// Drive _Fill from gameplay, or drop UIShaderAnimate on the Image.
Shader "UI/Game/Progress"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Fill)]
        [Enum(Horizontal, 0, Vertical, 1, Radial, 2)] _FillMode ("Mode", Float) = 0
        _Fill ("Fill", Range(0, 1)) = 0.72
        [Toggle] _Flip ("Flip", Float) = 0
        _FillColor ("Fill", Color) = (0.95, 0.22, 0.32, 1)
        _FillColorB ("Fill Highlight", Color) = (1.0, 0.62, 0.55, 1)
        _TrackColor ("Track", Color) = (0.18, 0.05, 0.07, 1)

        [Header(Edge)]
        [HDR] _EdgeColor ("Leading Edge", Color) = (1.3, 0.85, 0.75, 1)
        _Edge ("Edge (px)", Range(0.5, 24)) = 3.5
        _Energy ("Energy", Range(0, 1)) = 0.28
        _Scroll ("Scroll", Range(0, 4)) = 1.1

        [Header(Shape)]
        _RoundRadius ("Corner Radius (px)", Float) = 14
        _Inset ("Inset (px)", Float) = 1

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

            float _FillMode;
            float _Fill;
            float _Flip;
            half4 _FillColor;
            half4 _FillColorB;
            half4 _TrackColor;
            half4 _EdgeColor;
            float _Edge;
            float _Energy;
            float _Scroll;
            float _RoundRadius;
            float _Inset;

            half4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float fill = saturate(_Fill);
                float fw = length(fwidth(uv)) * 1.25;
                float along;
                float across;
                float edgeDist;

                if (_FillMode < 0.5)
                {
                    along = _Flip > 0.5 ? 1.0 - uv.x : uv.x;
                    across = uv.y;
                    edgeDist = abs(along - fill) / max(UIPx(uv).x, 1e-5);
                }
                else if (_FillMode < 1.5)
                {
                    along = _Flip > 0.5 ? 1.0 - uv.y : uv.y;
                    across = uv.x;
                    edgeDist = abs(along - fill) / max(UIPx(uv).y, 1e-5);
                }
                else
                {
                    along = UIAngle01(uv);
                    across = 0.65;
                    float du = abs(along - fill);
                    edgeDist = min(du, 1.0 - du) / max(length(UIPx(uv)) * 3.2, 1e-5);
                }

                float filled = 1.0 - smoothstep(fill - fw, fill + fw, along);
                float edge = exp(-pow(edgeDist / max(_Edge, 0.5), 2.0));

                half4 tint = UITint(i);
                half4 tex = UISprite(uv);
                half3 rgb;
                half alpha;

                if (_FillMode >= 1.5)
                {
                    // Cooldown: keep the icon, darken the sector still cooling, draw the hand.
                    half3 icon = tex.rgb * tint.rgb;
                    rgb = lerp(icon * _TrackColor.rgb, icon, filled);
                    rgb += _EdgeColor.rgb * edge;
                    alpha = tex.a * tint.a;
                }
                else
                {
                    half3 juice = lerp(_FillColor.rgb, _FillColorB.rgb, smoothstep(0.15, 1.0, across));
                    juice *= lerp(0.78h, 1.12h, across);
                    juice += smoothstep(0.55, 1.0, across) * 0.22;
                    float wave = 0.5 + 0.5 * sin(uv.y * 22.0 + _Time.y * 3.0) * sin(uv.x * 14.0 - _Time.y * _Scroll * 2.4);
                    juice += (wave - 0.35) * _Energy * 0.45;

                    rgb = lerp(_TrackColor.rgb, juice, filled) * tex.rgb * tint.rgb;
                    rgb += _EdgeColor.rgb * edge * filled * 0.85;
                    alpha = tex.a * tint.a * lerp(_TrackColor.a, 1.0h, filled);
                }

                alpha *= UIRoundAlpha(uv, _RoundRadius, _Inset);

                half4 col;
                col.rgb = rgb;
                col.a = alpha;
                return UIFinish(i, col);
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
