// LED scoreboard / terminal look: the sprite is sampled into a grid of glowing dots.
// Great for scores, hacker UIs, stadium boards and retro HUDs. Use a high-contrast sprite.
Shader "UI/Game/Dot Matrix"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Matrix)]
        [HDR] _OnColor ("Lit", Color) = (0.3, 1.5, 0.55, 1)
        [HDR] _OffColor ("Dim", Color) = (0.02, 0.06, 0.03, 1)
        _Cell ("Cell Size (px)", Range(3, 32)) = 8
        _Dot ("Dot Size", Range(0.2, 0.95)) = 0.72
        _Threshold ("Threshold", Range(0, 1)) = 0.35
        _Soft ("Softness", Range(0.01, 0.4)) = 0.08
        _Glow ("Glow", Range(0, 2)) = 0.6
        _Scan ("Scanline", Range(0, 1)) = 0.25
        _Flicker ("Flicker", Range(0, 1)) = 0.15
        _RoundRadius ("Corner Radius (px)", Range(0, 80)) = 8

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

            half4 _OnColor;
            half4 _OffColor;
            float _Cell;
            float _Dot;
            float _Threshold;
            float _Soft;
            float _Glow;
            float _Scan;
            float _Flicker;
            float _RoundRadius;

            half4 frag(v2f i) : SV_Target
            {
                half4 tint = UITint(i);
                float2 px = UIPx(i.uv);
                float2 cellPx = max(_Cell, 2.0) * px;
                float2 cellId = floor(i.uv / cellPx);
                float2 cellUV = (cellId + 0.5) * cellPx;
                float2 local = (frac(i.uv / cellPx) - 0.5) * 2.0;

                half4 sample = UISprite(cellUV);
                float luma = UILuma(sample.rgb) * sample.a;
                float lit = smoothstep(_Threshold - _Soft, _Threshold + _Soft, luma);

                float r = length(local);
                float dotMask = smoothstep(_Dot, _Dot - 0.15, r);
                float glow = exp(-max(r - _Dot * 0.5, 0.0) * 6.0) * _Glow * lit;

                float flicker = 1.0 - _Flicker * step(0.92, UIHash21(cellId + floor(_Time.y * 14.0)));
                float scan = 1.0 - _Scan * 0.35 * (0.5 + 0.5 * sin(i.uv.y / px.y * 0.5 + _Time.y * 4.0));

                half3 rgb = lerp(_OffColor.rgb, _OnColor.rgb * sample.rgb, (half)lit) * (half)(dotMask * flicker * scan);
                rgb += _OnColor.rgb * (half)glow * flicker;
                rgb *= tint.rgb;

                half shape = UIRoundAlpha(i.uv, _RoundRadius, 1.0);
                half a = max((half)dotMask * sample.a, (half)glow * 0.5) * tint.a * shape;
                a = max(a, _OffColor.a * (half)dotMask * tint.a * shape * 0.35h);
                return UIFinishPremul(i, half4(rgb * a, a));
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
