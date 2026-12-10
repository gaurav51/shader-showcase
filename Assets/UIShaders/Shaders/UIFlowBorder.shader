// Ability-ready frame. A rim around the sprite silhouette, with a bright comet
// orbiting it — the "skill is up" read from action games and card battlers.
// The halo needs a little empty padding in the texture so it is not clipped.
Shader "UI/Game/Flow Border"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Rim)]
        [HDR] _RimColor ("Rim", Color) = (1.0, 0.82, 0.35, 1)
        _RimSize ("Rim Size (px)", Range(1, 32)) = 7
        _RimIntensity ("Rim Strength", Range(0, 3)) = 0.85

        [Header(Comet)]
        [HDR] _CometColor ("Comet", Color) = (1.4, 1.15, 0.7, 1)
        _Speed ("Orbits Per Second", Range(-2, 2)) = 0.28
        _Comet ("Comet", Range(0, 3)) = 1.35
        _Twin ("Counter Comet", Range(0, 1)) = 0.35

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

            half4 _RimColor;
            float _RimSize;
            float _RimIntensity;
            half4 _CometColor;
            float _Speed;
            float _Comet;
            float _Twin;

            half4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                half4 tint = UITint(i);
                half4 tex = UISprite(uv);
                float2 px = UIPx(uv) * _RimSize;

                const float2 k[8] = {
                    float2(1, 0), float2(0.707, 0.707), float2(0, 1), float2(-0.707, 0.707),
                    float2(-1, 0), float2(-0.707, -0.707), float2(0, -1), float2(0.707, -0.707)
                };
                half acc = 0;
                half far = 0;
                [unroll]
                for (int n = 0; n < 8; n++)
                {
                    acc += UISprite(uv + k[n] * px).a;
                    far += UISprite(uv + k[n] * px * 2.1).a;
                }
                acc *= 0.125h;
                far *= 0.125h;

                half a = tex.a;
                // Tight rim where coverage changes, plus a softer halo further out.
                half edge = saturate(abs(a - acc) * 2.2h);
                edge = max(edge, saturate(far - a) * 0.85h);

                float ang = UIAngle01(uv);
                float d0 = abs(frac(ang - _Time.y * _Speed + 0.5) - 0.5);
                float d1 = abs(frac(ang + _Time.y * _Speed + 0.5) - 0.5);
                float comet = exp(-d0 * d0 * 90.0) + exp(-d0 * 10.0) * 0.45;
                comet += (exp(-d1 * d1 * 70.0) + exp(-d1 * 8.0) * 0.3) * _Twin;

                half coverage = max(a, edge * 0.9h);
                half3 premul = tex.rgb * tint.rgb * a;
                premul += _RimColor.rgb * edge * _RimIntensity;
                premul += _CometColor.rgb * edge * comet * _Comet;
                premul *= tint.a;
                half alpha = coverage * tint.a;

                half4 col;
                col.a = alpha;
                col.rgb = premul / max(alpha, 1e-4h);
                return UIFinish(i, col);
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
