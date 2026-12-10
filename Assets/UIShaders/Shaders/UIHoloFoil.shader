// Trading-card and gacha foil. A slow rainbow, fine bands, glitter cells and a
// glare streak sit on top of the card art. Stronger on bright pixels, so the
// illustration stays readable and the frame and gems pick up the foil.
Shader "UI/Game/Holo Foil"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Foil)]
        _Foil ("Strength", Range(0, 1.5)) = 0.75
        _Scale ("Scale", Range(0.2, 8)) = 1.6
        _Speed ("Speed", Range(0, 2)) = 0.18
        _Highlights ("Prefer Highlights", Range(0, 1)) = 0.55
        _Bands ("Bands", Range(0, 1)) = 0.65

        [Header(Glare)]
        [HDR] _GlareColor ("Glare", Color) = (1.2, 1.15, 1.3, 1)
        _Glare ("Glare", Range(0, 2)) = 0.7
        _Glitter ("Glitter", Range(0, 2)) = 0.85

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

            float _Foil;
            float _Scale;
            float _Speed;
            float _Highlights;
            float _Bands;
            half4 _GlareColor;
            float _Glare;
            float _Glitter;

            half3 Rainbow(float t)
            {
                return 0.5 + 0.5 * cos(6.28318 * (t + half3(0.0, 0.33, 0.67)));
            }

            half4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                half4 tint = UITint(i);
                half4 tex = UISprite(uv);
                half3 rgb = tex.rgb * tint.rgb;

                float t = _Time.y * _Speed;
                float hue = dot(uv, float2(_Scale, _Scale * 0.72)) + t;
                // Break the rainbow the way thin-film foil does, with a second slower tilt.
                hue += UINoise(uv * 6.0 + t) * 0.35;
                half3 foil = Rainbow(hue);

                float bands = lerp(1.0, 0.72 + 0.28 * sin(dot(uv, float2(22.0, 9.0)) + _Time.y * 1.7), _Bands);
                foil *= bands;

                half lum = dot(tex.rgb, half3(0.299h, 0.587h, 0.114h));
                half mask = lerp(0.55h, smoothstep(0.08h, 0.85h, lum), (half)_Highlights);
                mask = saturate(mask + 0.15h);

                rgb = lerp(rgb, rgb * foil * 1.35 + foil * 0.28, saturate(_Foil) * mask);

                float glare = UISweep(uv, 112, 0.07, 0.22, 0.7, 0.15);
                rgb += _GlareColor.rgb * glare * _Glare * mask;

                float2 cell = floor(uv * 46.0);
                float2 f = frac(uv * 46.0) - 0.5;
                float h = UIHash21(cell);
                float tw = pow(saturate(sin(_Time.y * 2.4 + h * 40.0) * 0.5 + 0.5), 3.0);
                float star = pow(saturate(1.0 - (abs(f.x) + abs(f.y)) * 7.0), 10.0);
                star *= step(0.82, h) * tw;
                rgb += star * _Glitter * 1.4;

                half4 col;
                col.rgb = rgb;
                col.a = tex.a * tint.a;
                return UIFinish(i, col);
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
