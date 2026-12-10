// Reward reveals, window closes, "item acquired" burns. _Dissolve 0 is solid,
// 1 is gone. The edge glows and sheds a few embers. Drive it from code or UIShaderAnimate.
Shader "UI/Game/Dissolve"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Dissolve)]
        _Dissolve ("Dissolve", Range(0, 1)) = 0
        _Scale ("Noise Scale", Range(1, 40)) = 7
        _Softness ("Softness", Range(0.001, 0.4)) = 0.06
        _Directional ("Burn Upward", Range(0, 1)) = 0.45
        _Drift ("Drift", Range(0, 1)) = 0.15

        [Header(Edge)]
        [HDR] _EdgeColor ("Edge", Color) = (1.4, 0.42, 0.08, 1)
        _EdgeWidth ("Edge Width", Range(0.002, 0.2)) = 0.045
        _Embers ("Embers", Range(0, 2)) = 0.8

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

            float _Dissolve;
            float _Scale;
            float _Softness;
            float _Directional;
            float _Drift;
            half4 _EdgeColor;
            float _EdgeWidth;
            float _Embers;

            half4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float n = UIFbm(uv * _Scale + _Time.y * _Drift * float2(0.15, 0.45));
                float field = lerp(n, saturate(n * 0.72 + uv.y * 0.5), _Directional);

                // 0 keeps every pixel, 1 removes them. Softness is the fade band.
                float threshold = lerp(-_Softness, 1.0, _Dissolve);
                float vis = smoothstep(threshold, threshold + _Softness, field);
                float edge = (1.0 - smoothstep(0.0, _EdgeWidth, abs(field - threshold))) * vis;

                half4 tint = UITint(i);
                half4 tex = UISprite(uv);
                half3 rgb = tex.rgb * tint.rgb;
                rgb = lerp(rgb, _EdgeColor.rgb, saturate(edge));

                float ember = pow(UIHash21(floor(uv * 48.0 + _Time.y * 0.8)), 18.0);
                rgb += _EdgeColor.rgb * ember * edge * _Embers;

                half4 col;
                col.rgb = rgb;
                col.a = tex.a * tint.a * vis;
                return UIFinish(i, col);
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
