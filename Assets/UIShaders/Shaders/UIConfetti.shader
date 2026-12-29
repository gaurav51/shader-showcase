// Victory / level-up confetti: tumbling coloured flakes drifting down through the rect.
// Use a white sprite stretched behind the reward. Seed changes the scatter.
Shader "UI/Game/Confetti"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Confetti)]
        [HDR] _ColorA ("Color A", Color) = (1.6, 0.35, 0.4, 1)
        [HDR] _ColorB ("Color B", Color) = (1.5, 1.2, 0.3, 1)
        [HDR] _ColorC ("Color C", Color) = (0.4, 1.3, 0.7, 1)
        [HDR] _ColorD ("Color D", Color) = (0.45, 0.7, 1.6, 1)
        _Amount ("Amount", Range(0, 1)) = 1
        _Count ("Pieces", Range(8, 64)) = 28
        _Size ("Size (px)", Range(2, 24)) = 7
        _Speed ("Fall Speed", Range(0.1, 3)) = 0.85
        _Spin ("Spin", Range(0, 8)) = 3
        _Spread ("Spread", Range(0.2, 2)) = 1
        _Seed ("Seed", Range(0, 100)) = 7
        _Backdrop ("Backdrop", Range(0, 1)) = 0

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

            half4 _ColorA;
            half4 _ColorB;
            half4 _ColorC;
            half4 _ColorD;
            float _Amount;
            float _Count;
            float _Size;
            float _Speed;
            float _Spin;
            float _Spread;
            float _Seed;
            float _Backdrop;

            half3 PieceColor(float id)
            {
                float s = frac(id * 7.13 + _Seed * 0.01);
                if (s < 0.25) return _ColorA.rgb;
                if (s < 0.5) return _ColorB.rgb;
                if (s < 0.75) return _ColorC.rgb;
                return _ColorD.rgb;
            }

            half4 frag(v2f i) : SV_Target
            {
                half4 tint = UITint(i);
                half4 tex = UISprite(i.uv);
                float2 halfSize;
                float2 p = UICenterPx(i.uv, halfSize);

                half3 rgb = tex.rgb * tint.rgb * (half)_Backdrop;
                half a = tex.a * tint.a * (half)_Backdrop;

                float n = min(round(_Count), 32.0);
                float t = _Time.y * _Speed;
                [loop]
                for (int k = 0; k < 32; k++)
                {
                    float on = step(k + 0.5, n);
                    float2 h = UIHash22(float2(k + _Seed, k * 3.1 + _Seed));
                    float life = frac(t * (0.55 + h.x * 0.7) + h.y);
                    float x = (h.x - 0.5) * halfSize.x * 2.0 * _Spread;
                    x += sin(life * 6.283 + h.y * 10.0) * _Size * 2.5;
                    float y = lerp(halfSize.y + _Size * 2.0, -halfSize.y - _Size * 2.0, life);
                    float2 center = float2(x, y);
                    float ang = life * _Spin * 6.283 + h.x * 10.0;
                    float2 q = UIRotate(p - center, degrees(ang));
                    float2 rect = abs(q) - float2(_Size * (0.55 + h.y * 0.7), _Size * (0.25 + h.x * 0.35));
                    float d = length(max(rect, 0.0)) + min(max(rect.x, rect.y), 0.0);
                    float cover = UICover(d) * on * _Amount;
                    float fade = smoothstep(0.0, 0.08, life) * smoothstep(1.0, 0.85, life);
                    cover *= fade;
                    half3 col = PieceColor(h.x + h.y);
                    // flip brightness as it tumbles
                    col *= (half)(0.55 + 0.45 * abs(cos(ang)));
                    rgb = lerp(rgb, col, (half)cover);
                    a = max(a, (half)cover * tint.a);
                }

                return UIFinishPremul(i, half4(rgb * a, a));
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
