// Diagonal gloss sweep used on claim buttons, banners, battle-pass tiles and reward popups.
// Drop the material on any Image. The sprite alpha shapes the sweep. Set Corner Radius
// above 0 on a white sprite to turn the quad into a rounded button without extra art.
Shader "UI/Game/Shine"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Sweep)]
        [HDR] _ShineColor ("Shine", Color) = (1.35, 1.25, 1.05, 1)
        _ShineIntensity ("Intensity", Range(0, 3)) = 0.9
        _ShineWidth ("Width", Range(0.01, 0.45)) = 0.085
        _ShineAngle ("Angle", Range(-180, 180)) = 28
        _ShineSpeed ("Speed", Range(0, 3)) = 0.42
        _ShineDuty ("On Time", Range(0.05, 1)) = 0.42
        _ShineEcho ("Second Streak", Range(0, 1)) = 0.45

        [Header(Gloss)]
        _Gloss ("Gloss", Range(0, 1.5)) = 0.35
        [HDR] _GlossColor ("Gloss Color", Color) = (1, 1, 1, 1)

        [Header(Shape)]
        _RoundRadius ("Corner Radius (px)", Float) = 0
        _Inset ("Inset (px)", Float) = 0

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

            half4 _ShineColor;
            float _ShineIntensity;
            float _ShineWidth;
            float _ShineAngle;
            float _ShineSpeed;
            float _ShineDuty;
            float _ShineEcho;
            float _Gloss;
            half4 _GlossColor;
            float _RoundRadius;
            float _Inset;

            half4 frag(v2f i) : SV_Target
            {
                half4 tint = UITint(i);
                half4 tex = UISprite(i.uv);
                half4 col;
                col.rgb = tex.rgb * tint.rgb;
                col.a = tex.a * tint.a;

                float band = UISweep(i.uv, _ShineAngle, _ShineWidth, _ShineSpeed, _ShineDuty, 0);
                band += UISweep(i.uv, _ShineAngle, _ShineWidth * 0.55, _ShineSpeed, _ShineDuty, 0.06) * _ShineEcho;
                float hot = pow(saturate(band), 2.4);
                col.rgb += _ShineColor.rgb * band * _ShineIntensity;
                col.rgb += hot * _ShineIntensity * 0.85;
                col.rgb += _GlossColor.rgb * UIGloss(i.uv, _Gloss);

                col.a *= UIRoundAlpha(i.uv, _RoundRadius, _Inset);
                return UIFinish(i, col);
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
