// Item and button states from one material: disabled (grey), locked (grey with hatching),
// colour variants (hue shift), undiscovered characters and mystery rewards (silhouette with a
// rim), and the white hit/press flash. Works on any sprite.
Shader "UI/Game/Color Adjust"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Color)]
        _Hue ("Hue Shift", Range(-180, 180)) = 0
        _Saturation ("Saturation", Range(0, 2)) = 1
        _Brightness ("Brightness", Range(0, 2)) = 1
        _Contrast ("Contrast", Range(0, 2)) = 1

        [Header(Locked)]
        _Locked ("Locked", Range(0, 1)) = 0
        _LockedColor ("Locked Tint", Color) = (0.5, 0.53, 0.62, 1)
        _Hatch ("Hatching", Range(0, 1)) = 0.6
        _HatchScale ("Hatch Spacing (px)", Range(2, 40)) = 9
        _HatchColor ("Hatch", Color) = (0, 0, 0, 0.45)

        [Header(Silhouette)]
        _Silhouette ("Silhouette", Range(0, 1)) = 0
        _SilhouetteColor ("Silhouette", Color) = (0.06, 0.07, 0.12, 1)
        [HDR] _SilhouetteRim ("Silhouette Rim", Color) = (0.45, 0.6, 1.2, 1)
        _RimSize ("Rim Size (px)", Range(0.5, 8)) = 2.5

        [Header(Flash)]
        _Flash ("Flash", Range(0, 1)) = 0
        [HDR] _FlashColor ("Flash", Color) = (1.5, 1.5, 1.5, 1)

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

            float _Hue;
            float _Saturation;
            float _Brightness;
            float _Contrast;
            float _Locked;
            half4 _LockedColor;
            float _Hatch;
            float _HatchScale;
            half4 _HatchColor;
            float _Silhouette;
            half4 _SilhouetteColor;
            half4 _SilhouetteRim;
            float _RimSize;
            float _Flash;
            half4 _FlashColor;

            half4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float2 px = UIPx(uv);
                half4 tint = UITint(i);
                half4 tex = UISprite(uv);

                half3 c = UIHueShift(tex.rgb, _Hue);
                c = lerp(UILuma(c).xxx, c, (half)_Saturation);
                // Contrast pivots on a linear mid grey.
                c = max((c - 0.22h) * (half)_Contrast + 0.22h, 0.0h) * (half)_Brightness;

                // Locked: grey, cooled and dimmed, under diagonal hatching in screen pixels.
                float2 pp = uv / px;
                float period = max(_HatchScale, 2.0);
                float diag = (pp.x + pp.y) * 0.70710678;
                float dLine = abs(frac(diag / period) - 0.5) * period - period * 0.25;
                half hatch = UICover(dLine) * _HatchColor.a * (half)_Hatch;
                half3 locked = UILuma(c) * _LockedColor.rgb;
                locked = lerp(locked, _HatchColor.rgb, hatch);
                c = lerp(c, locked, (half)_Locked);

                // Silhouette with a rim light, for undiscovered characters and mystery rewards.
                float2 rpx = px * _RimSize;
                half near = 0;
                [unroll]
                for (int k = 0; k < 8; k++)
                {
                    float ang = k * 0.78539816 + 0.3926991;
                    near += UISprite(uv + float2(cos(ang), sin(ang)) * rpx).a;
                }
                near *= 0.125h;
                half rim = saturate((tex.a - near) * 2.5h);
                half3 sil = _SilhouetteColor.rgb + _SilhouetteRim.rgb * rim;
                c = lerp(c, sil, (half)_Silhouette);

                c = lerp(c, _FlashColor.rgb, (half)_Flash);

                half4 col;
                col.rgb = c * tint.rgb;
                col.a = tex.a * tint.a;
                return UIFinish(i, col);
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
