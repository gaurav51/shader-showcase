// Frosted glass panel: soft blur of the sprite, ice crystal flakes and a cold rim.
// Use a white sprite for a frosted window, or an illustrated panel for iced art.
Shader "UI/Game/Frost"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (0.75, 0.88, 1.0, 0.85)

        [Header(Frost)]
        [HDR] _IceColor ("Ice", Color) = (0.7, 0.9, 1.2, 1)
        [HDR] _RimColor ("Rim", Color) = (1.4, 1.7, 2.0, 1)
        _Blur ("Frost Blur (px)", Range(0, 8)) = 3
        _Opacity ("Opacity", Range(0, 1)) = 0.72
        _Crystals ("Crystals", Range(0, 1)) = 0.55
        _CrystalScale ("Crystal Scale", Range(2, 40)) = 12
        _FrostAmount ("Frost Cover", Range(0, 1)) = 0.65
        _Rim ("Rim Width (px)", Range(0, 40)) = 18
        _RoundRadius ("Corner Radius (px)", Range(0, 80)) = 18
        _Shimmer ("Shimmer", Range(0, 1)) = 0.4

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

            half4 _IceColor;
            half4 _RimColor;
            float _Blur;
            float _Opacity;
            float _Crystals;
            float _CrystalScale;
            float _FrostAmount;
            float _Rim;
            float _RoundRadius;
            float _Shimmer;

            half4 frag(v2f i) : SV_Target
            {
                half4 tint = UITint(i);
                float2 px = UIPx(i.uv);
                half4 blur = 0;
                float wsum = 0;
                [unroll]
                for (int y = -2; y <= 2; y++)
                {
                    [unroll]
                    for (int x = -2; x <= 2; x++)
                    {
                        float w = exp(-0.35 * (x * x + y * y));
                        blur += UISprite(i.uv + float2(x, y) * px * _Blur) * w;
                        wsum += w;
                    }
                }
                blur /= max(wsum, 1e-3);

                float3 cell = UIVoronoi(i.uv * _CrystalScale + _Time.y * 0.05);
                float flakes = pow(saturate(1.0 - cell.y * 4.0), 3.0) * (0.4 + 0.6 * cell.z);
                float frostNoise = UIFbm(i.uv * 6.0 + float2(0, _Time.y * 0.08));
                float cover = smoothstep(1.0 - _FrostAmount, 1.0, frostNoise + flakes * 0.35);

                half shape = UIRoundAlpha(i.uv, _RoundRadius, 1.5);
                float d = UIRoundRect(i.uv, _RoundRadius, 1.5);
                float rim = exp(-max(d + _Rim * 0.35, 0.0) / max(_Rim, 1.0)) * (1.0 - saturate(-d / 4.0));

                float shimmer = _Shimmer * UISweep(i.uv, 28, 0.12, 0.22, 0.4, 0.1);

                half3 rgb = lerp(blur.rgb, _IceColor.rgb, (half)(_FrostAmount * 0.55 + cover * 0.35));
                rgb = lerp(rgb, _IceColor.rgb * 1.3h, (half)(flakes * _Crystals));
                rgb += _RimColor.rgb * (half)(rim * 0.55 + shimmer * cover);
                rgb *= tint.rgb;

                half a = blur.a * tint.a * shape * (half)_Opacity;
                a = max(a, (half)(flakes * _Crystals * 0.5) * tint.a * shape);
                return UIFinish(i, half4(rgb, a));
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
