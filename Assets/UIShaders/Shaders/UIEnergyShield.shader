// Hex energy shield overlay: honeycomb cells, impact ripples and a power flicker.
// Stretch over a portrait, ability icon or full HUD when the shield is up.
Shader "UI/Game/Energy Shield"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Shield)]
        [HDR] _ShieldColor ("Cell", Color) = (0.35, 1.5, 1.8, 1)
        [HDR] _HitColor ("Hit", Color) = (1.8, 1.4, 0.6, 1)
        _Intensity ("Intensity", Range(0, 2)) = 1
        _CellSize ("Cell Size (px)", Range(8, 80)) = 28
        _Line ("Line Width", Range(0.02, 0.35)) = 0.1
        _Fill ("Cell Fill", Range(0, 1)) = 0.12
        _Pulse ("Pulse", Range(0, 1)) = 0.45
        _Hit ("Hit", Range(0, 1)) = 0
        _HitOrigin ("Hit Origin (UV)", Vector) = (0.5, 0.5, 0, 0)
        _HexMask ("Follow Sprite Alpha", Range(0, 1)) = 1
        _RoundRadius ("Corner Radius (px)", Range(0, 80)) = 0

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

            half4 _ShieldColor;
            half4 _HitColor;
            float _Intensity;
            float _CellSize;
            float _Line;
            float _Fill;
            float _Pulse;
            float _Hit;
            float4 _HitOrigin;
            float _HexMask;
            float _RoundRadius;

            // Hex distance field in pixel space.
            float HexDist(float2 p)
            {
                p = abs(p);
                return max(p.x * 0.8660254 + p.y * 0.5, p.y);
            }

            half4 frag(v2f i) : SV_Target
            {
                half4 tint = UITint(i);
                half4 tex = UISprite(i.uv);
                float2 px = UIPx(i.uv);
                float2 p = (i.uv - 0.5) / px;

                float s = max(_CellSize, 4.0);
                float2 grid = float2(s * 1.7320508, s * 1.5);
                float2 c1 = floor(p / grid);
                float2 o1 = (c1 + 0.5) * grid;
                float2 c2 = floor((p - float2(grid.x * 0.5, grid.y * 0.5)) / grid);
                float2 o2 = (c2 + 0.5) * grid + float2(grid.x * 0.5, grid.y * 0.5);
                float2 center = length(p - o1) < length(p - o2) ? o1 : o2;
                float hd = HexDist((p - center) / s);
                float hexLine = smoothstep(_Line + 0.02, _Line - 0.02, abs(hd - 0.5));
                float cellFill = (1.0 - smoothstep(0.48, 0.5, hd)) * _Fill;

                float pulse = 0.7 + 0.3 * sin(_Time.y * 3.5 + UIHash21(center) * 6.28);
                pulse = lerp(1.0, pulse, _Pulse);

                float2 hitPx = (_HitOrigin.xy - 0.5) / px;
                float hitD = length(p - hitPx);
                float wave = abs(hitD - _Hit * 180.0);
                float hitRing = exp(-wave * wave / 40.0) * _Hit;
                float hitFlash = exp(-hitD / 50.0) * _Hit * 0.6;

                half3 rgb = _ShieldColor.rgb * (half)((hexLine + cellFill) * pulse * _Intensity);
                rgb = lerp(rgb, _HitColor.rgb, (half)saturate(hitRing + hitFlash));
                rgb += tex.rgb * tint.rgb * tex.a * 0.15h;

                half shape = UIRoundAlpha(i.uv, _RoundRadius, 0);
                half mask = lerp(1.0h, tex.a, (half)_HexMask) * tint.a * shape;
                half a = (half)saturate(hexLine * 0.9 + cellFill + hitRing) * mask;
                return UIFinishPremul(i, half4(rgb * a, a));
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
