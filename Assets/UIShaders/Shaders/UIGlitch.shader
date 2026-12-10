// Damage flash, hacking, corrupted menus. Chromatic split, a few sliced rows,
// scanlines and a rare block dropout. Defaults stay readable; raise Amount for a hit.
Shader "UI/Game/Glitch"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Glitch)]
        _Amount ("Amount", Range(0, 1)) = 0.35
        _Rate ("Rate", Range(0.5, 30)) = 9
        _Slices ("Slices", Range(4, 80)) = 28
        _Chroma ("Color Split", Range(0, 0.08)) = 0.012
        _Scan ("Scanlines", Range(0, 1)) = 0.35
        _Flicker ("Flicker", Range(0, 1)) = 0.25
        [HDR] _ScanColor ("Scan Bar", Color) = (0.4, 1.1, 1.2, 1)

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

            float _Amount;
            float _Rate;
            float _Slices;
            float _Chroma;
            float _Scan;
            float _Flicker;
            half4 _ScanColor;

            half4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _Time.y;
                float tick = floor(t * _Rate);
                float burst = smoothstep(0.55, 0.92, UIHash21(float2(tick, 2.7)));
                float slice = floor(uv.y * _Slices);
                float row = UIHash21(float2(slice, tick));
                float kick = (row - 0.5) * _Amount * 0.18 * burst * step(0.62, row);
                float split = _Chroma * (0.35 + burst);

                float2 uvR = uv + float2(kick + split, 0);
                float2 uvG = uv + float2(kick, 0);
                float2 uvB = uv + float2(kick - split, 0);

                half r = UISprite(uvR).r;
                half g = UISprite(uvG).g;
                half b = UISprite(uvB).b;
                half a = UISprite(uvG).a;

                // Tear: rows that jump also lose a bit of coverage at the edge they vacated.
                a *= lerp(1.0h, 0.35h, burst * step(0.9, row));

                float scan = lerp(1.0, 0.78 + 0.22 * sin(uv.y * 220.0 + t * 8.0), _Scan);
                float flick = lerp(1.0, 0.82 + 0.18 * UIHash21(float2(floor(t * 24.0), 4.0)), _Flicker);

                half4 tint = UITint(i);
                half3 rgb = half3(r, g, b) * tint.rgb * scan * flick;

                float barY = frac(t * 0.23);
                float bar = exp(-abs(uv.y - barY) * 46.0);
                rgb += _ScanColor.rgb * bar * (0.25 + burst * 0.5);

                half4 col;
                col.rgb = rgb;
                col.a = a * tint.a;
                return UIFinish(i, col);
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
