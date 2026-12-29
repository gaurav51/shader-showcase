// The "sticker" icon look from mobile and casual games: a thick crisp outline, an offset drop
// shadow and a small inner bevel, all from the sprite's alpha. Give the texture empty padding
// at least as wide as the outline plus the shadow offset, or the effect is clipped by the rect.
Shader "UI/Game/Outline"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Outline)]
        _OutlineColor ("Outline", Color) = (1, 1, 1, 1)
        _OutlineWidth ("Width (px)", Range(0, 16)) = 5

        [Header(Shadow)]
        _ShadowColor ("Shadow", Color) = (0, 0, 0, 0.6)
        _ShadowX ("Offset X (px)", Range(-32, 32)) = 3
        _ShadowY ("Offset Y (px)", Range(-32, 32)) = -6
        _ShadowBlur ("Blur (px)", Range(0, 24)) = 2

        [Header(Bevel)]
        _Bevel ("Inner Bevel", Range(0, 1)) = 0.35
        _BevelSize ("Bevel Size (px)", Range(0.5, 8)) = 2.5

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

            half4 _OutlineColor;
            float _OutlineWidth;
            half4 _ShadowColor;
            float _ShadowX;
            float _ShadowY;
            float _ShadowBlur;
            float _Bevel;
            float _BevelSize;

            half AlphaAt(float2 uv)
            {
                return UISprite(uv).a;
            }

            half4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float2 px = UIPx(uv);
                half4 tint = UITint(i);
                half4 tex = UISprite(uv);
                half a = tex.a;
                float2 w = px * _OutlineWidth;

                // Dilate the silhouette: the max over two rings keeps thick outlines solid.
                half dil = a;
                [unroll]
                for (int k = 0; k < 16; k++)
                {
                    float ang = k * 0.39269908;
                    float2 dir = float2(cos(ang), sin(ang));
                    dil = max(dil, AlphaAt(uv + dir * w));
                    if ((k % 2) == 0) dil = max(dil, AlphaAt(uv + dir * w * 0.5));
                }

                // Shadow: the dilated shape at an offset, softened toward a wide average by Blur.
                float2 suv = uv - float2(_ShadowX, _ShadowY) * px;
                half hard = AlphaAt(suv);
                half soft = 0;
                [unroll]
                for (int s = 0; s < 12; s++)
                {
                    float ang = s * 0.52359878 + 0.2617994;
                    float2 dir = float2(cos(ang), sin(ang));
                    hard = max(hard, AlphaAt(suv + dir * w));
                    soft += AlphaAt(suv + dir * px * (_OutlineWidth + _ShadowBlur));
                }
                soft = saturate(soft / 12.0h * 1.8h);
                half shadow = lerp(hard, soft, (half)saturate(_ShadowBlur / 8.0)) * _ShadowColor.a;

                // Bevel from the alpha gradient, lit from the top left.
                float2 b = px * _BevelSize;
                half gx = AlphaAt(uv + float2(b.x, 0)) - AlphaAt(uv - float2(b.x, 0));
                half gy = AlphaAt(uv + float2(0, b.y)) - AlphaAt(uv - float2(0, b.y));
                half lit = (gx - gy) * 0.7071h;
                half3 rgb = tex.rgb * tint.rgb;
                rgb += max(lit, 0.0h) * (half)_Bevel * 0.7h;
                rgb *= 1.0h + min(lit, 0.0h) * (half)_Bevel * 0.6h;

                half outA = dil * _OutlineColor.a * (half)saturate(_OutlineWidth);
                half4 col = half4(_ShadowColor.rgb * shadow, shadow);
                col = UIOver(half4(_OutlineColor.rgb * outA, outA), col);
                col = UIOver(half4(rgb * a, a), col);
                col *= tint.a;
                return UIFinishPremul(i, col);
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
