// Brushed-metal panel with anisotropic scratches and a slow specular sweep.
// Use a white sprite for a steel plate, or tint an icon for a chrome badge.
Shader "UI/Game/Brushed Metal"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Metal)]
        _MetalColor ("Base", Color) = (0.55, 0.58, 0.62, 1)
        _MetalDark ("Shade", Color) = (0.18, 0.19, 0.22, 1)
        [HDR] _SpecColor ("Specular", Color) = (1.6, 1.65, 1.75, 1)
        _Brush ("Brush Amount", Range(0, 1)) = 0.7
        _BrushScale ("Brush Scale", Range(20, 400)) = 140
        _BrushAngle ("Brush Angle", Range(0, 180)) = 0
        _Spec ("Specular", Range(0, 2)) = 0.85
        _SpecWidth ("Spec Width", Range(0.02, 0.4)) = 0.1
        _SpecSpeed ("Spec Speed", Range(0, 2)) = 0.35
        _SpecAngle ("Spec Angle", Range(0, 180)) = 25
        _Edge ("Bevel", Range(0, 1)) = 0.45
        _RoundRadius ("Corner Radius (px)", Range(0, 80)) = 12
        _Inset ("Inset (px)", Range(0, 24)) = 2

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

            half4 _MetalColor;
            half4 _MetalDark;
            half4 _SpecColor;
            float _Brush;
            float _BrushScale;
            float _BrushAngle;
            float _Spec;
            float _SpecWidth;
            float _SpecSpeed;
            float _SpecAngle;
            float _Edge;
            float _RoundRadius;
            float _Inset;

            half4 frag(v2f i) : SV_Target
            {
                half4 tint = UITint(i);
                half4 tex = UISprite(i.uv);

                float2 dir = float2(cos(radians(_BrushAngle)), sin(radians(_BrushAngle)));
                float2 perp = float2(-dir.y, dir.x);
                float along = dot(i.uv, perp) * _BrushScale;
                float brush = UINoise(float2(along, floor(dot(i.uv, dir) * 40.0)));
                brush = lerp(0.5, brush, _Brush);

                half3 metal = lerp(_MetalDark.rgb, _MetalColor.rgb, (half)brush);
                metal = lerp(metal, metal * 1.25h, (half)UIGloss(i.uv, 0.55));

                float spec = UISweep(i.uv, _SpecAngle, _SpecWidth, _SpecSpeed, 0.5, 0.0) * _Spec;
                // anisotropic hint: thin the highlight across the brush
                float aniso = 0.7 + 0.3 * sin(along * 0.7);
                metal += _SpecColor.rgb * (half)(spec * aniso);

                float d = UIRoundRect(i.uv, _RoundRadius, _Inset);
                half shape = UICover(d);
                float bevel = saturate(1.0 + d / 3.0) * _Edge;
                metal += (half3)(bevel * 0.2);
                metal *= tex.rgb * tint.rgb;

                half a = tex.a * tint.a * shape;
                return UIFinish(i, half4(metal, a));
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
