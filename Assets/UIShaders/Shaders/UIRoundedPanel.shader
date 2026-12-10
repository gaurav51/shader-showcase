// Glass window, tooltip, toast, inventory frame. Procedural rounded rect with a
// hairline border, top highlight and a soft shadow. No 9-slice required — use a
// white Image, type Simple. The shadow is drawn inside the rect, so Inset should
// be at least as large as Shadow or the shadow is cut off.
Shader "UI/Game/Rounded Panel"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Panel)]
        _TopColor ("Top", Color) = (0.16, 0.18, 0.28, 0.96)
        _BottomColor ("Bottom", Color) = (0.07, 0.08, 0.12, 0.96)
        _Radius ("Corner Radius (px)", Float) = 22
        _Inset ("Inset (px)", Float) = 28
        _Noise ("Grain", Range(0, 0.15)) = 0

        [Header(Border)]
        _Border ("Border (px)", Float) = 1.75
        _BorderColor ("Border", Color) = (0.93, 0.78, 0.42, 0.95)
        _Highlight ("Top Highlight", Range(0, 1)) = 0.55

        [Header(Shadow)]
        _Shadow ("Shadow (px)", Float) = 22
        _ShadowAlpha ("Shadow Strength", Range(0, 1)) = 0.55
        _ShadowColor ("Shadow", Color) = (0, 0, 0, 1)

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

            half4 _TopColor;
            half4 _BottomColor;
            float _Radius;
            float _Inset;
            float _Noise;
            float _Border;
            half4 _BorderColor;
            float _Highlight;
            float _Shadow;
            float _ShadowAlpha;
            half4 _ShadowColor;

            half4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float d = UIRoundRect(uv, _Radius, _Inset);

                half panelA = (half)saturate(1.0 - smoothstep(-1.2, 0.9, d));
                half shadowA = (half)(saturate(1.0 - d / max(_Shadow, 1.0)) * step(0.0, d) * _ShadowAlpha);

                half3 fill = lerp(_BottomColor.rgb, _TopColor.rgb, smoothstep(0.0, 1.0, uv.y));
                fill *= lerp(0.92h, 1.0h, smoothstep(0.0, 0.25, uv.y));

                // Inner top sheen, a few pixels inside the edge.
                float sheen = exp(-pow(max(-d, 0.0) / 7.0, 2.0)) * smoothstep(0.35, 0.85, uv.y);
                fill += sheen * _Highlight * 0.55;

                float grain = UINoise(uv * float2(180, 140)) - 0.5;
                fill += grain * _Noise;

                float border = saturate(smoothstep(0.9, -0.5, d) - smoothstep(-_Border + 0.6, -_Border - 1.0, d));
                half3 panelRgb = lerp(fill, _BorderColor.rgb, border);

                half4 tint = UITint(i);
                half4 tex = UISprite(uv);
                panelRgb *= tex.rgb * tint.rgb;
                half fillA = lerp(_BottomColor.a, _TopColor.a, saturate(uv.y));
                panelA *= tex.a * fillA;

                half outA = panelA + shadowA * (1.0h - panelA);
                half3 straight = (panelRgb * panelA + _ShadowColor.rgb * shadowA * (1.0h - panelA)) / max(outA, 1e-4h);

                half4 col;
                col.rgb = straight;
                col.a = outA * tint.a;
                return UIFinish(i, col);
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
