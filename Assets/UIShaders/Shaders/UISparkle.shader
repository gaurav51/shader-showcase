// Rare loot, premium currency, jackpot icons. Cross-shaped stars twinkle inside
// the sprite, so they sit on the icon instead of spraying into the empty rect.
Shader "UI/Game/Sparkle"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Stars)]
        [HDR] _SparkleColor ("Color", Color) = (1.3, 1.15, 0.75, 1)
        _Intensity ("Intensity", Range(0, 3)) = 1.15
        _Density ("Density", Range(2, 40)) = 9
        _Size ("Size", Range(0.3, 2.5)) = 1
        _Twinkle ("Twinkle", Range(0, 8)) = 2.4
        _Large ("Big Glints", Range(0, 2)) = 0.8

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

            half4 _SparkleColor;
            float _Intensity;
            float _Density;
            float _Size;
            float _Twinkle;
            float _Large;

            float Stars(float2 uv, float density, float threshold)
            {
                float2 g = uv * density;
                float2 cell = floor(g);
                float2 f = frac(g) - 0.5;
                float h = UIHash21(cell);
                float2 j = float2(UIHash21(cell + 1.7), UIHash21(cell + 8.2)) - 0.5;
                f -= j * 0.65;
                float tw = pow(saturate(sin(_Time.y * _Twinkle * lerp(0.65, 1.5, h) + h * 6.283) * 0.5 + 0.5), 2.2);
                float sx = exp(-abs(f.x) * 26.0 / _Size) * exp(-abs(f.y) * 3.2);
                float sy = exp(-abs(f.y) * 26.0 / _Size) * exp(-abs(f.x) * 3.2);
                float core = exp(-dot(f, f) * 40.0 / _Size);
                return (sx + sy + core) * tw * step(threshold, h);
            }

            half4 frag(v2f i) : SV_Target
            {
                half4 tint = UITint(i);
                half4 tex = UISprite(i.uv);
                float star = Stars(i.uv, _Density, 0.72);
                star += Stars(i.uv + 0.17, _Density * 0.45, 0.78) * _Large;

                half4 col;
                col.rgb = tex.rgb * tint.rgb + _SparkleColor.rgb * star * _Intensity;
                col.a = tex.a * tint.a;
                return UIFinish(i, col);
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
