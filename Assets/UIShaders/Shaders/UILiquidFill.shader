// Potion flasks, energy icons refilling, loading logos: the sprite's silhouette fills with a
// sloshing liquid. Two wave layers, a bright surface line, rising bubbles, and the sprite's own
// shading showing through. Set Bottom and Top to the part of the art that holds liquid.
// Drive _Fill from gameplay and _Slosh from movement, or loop it with UI > Game Shader Animate.
Shader "UI/Game/Liquid Fill"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Liquid)]
        _Fill ("Fill", Range(0, 1)) = 0.6
        _FillMin ("Bottom (uv)", Range(0, 1)) = 0.1
        _FillMax ("Top (uv)", Range(0, 1)) = 0.9
        _LiquidColor ("Liquid", Color) = (0.95, 0.15, 0.3, 1)
        _LiquidDeep ("Deep", Color) = (0.32, 0.02, 0.1, 1)
        [HDR] _SurfaceColor ("Surface", Color) = (1.6, 0.8, 0.9, 1)
        _Detail ("Sprite Detail", Range(0, 1)) = 0.6
        _EmptyTint ("Empty", Color) = (0.32, 0.35, 0.42, 1)

        [Header(Motion)]
        _WaveHeight ("Wave Height (px)", Range(0, 24)) = 4
        _WaveLength ("Wave Length (px)", Range(8, 400)) = 80
        _WaveSpeed ("Wave Speed", Range(0, 6)) = 2
        _Slosh ("Slosh", Range(-1, 1)) = 0
        _Bubbles ("Bubbles", Range(0, 2)) = 0.8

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

            float _Fill;
            float _FillMin;
            float _FillMax;
            half4 _LiquidColor;
            half4 _LiquidDeep;
            half4 _SurfaceColor;
            float _Detail;
            half4 _EmptyTint;
            float _WaveHeight;
            float _WaveLength;
            float _WaveSpeed;
            float _Slosh;
            float _Bubbles;

            half4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float2 px = UIPx(uv);
                float2 pp = uv / px;
                float sizeY = 1.0 / px.y;
                float cx = pp.x - 0.5 / px.x;
                float t = _Time.y * _WaveSpeed;

                float fill = saturate(_Fill);
                float levelPx = lerp(_FillMin, _FillMax, fill) * sizeY;
                float k = 6.2831853 / max(_WaveLength, 1.0);
                // Waves calm down near empty and full so the level reads cleanly there.
                float h = _WaveHeight * smoothstep(0.0, 0.06, fill) * smoothstep(1.0, 0.94, fill);
                float front = sin(pp.x * k + t) * h + sin(pp.x * k * 2.3 - t * 1.4) * h * 0.35 + cx * _Slosh * 0.4;
                float back = sin(pp.x * k * 0.8 - t * 0.85 + 1.9) * h + cx * _Slosh * 0.3 + h * 0.6;

                float dFront = pp.y - (levelPx + front);
                float dBack = pp.y - (levelPx + back);
                half present = (half)smoothstep(0.0, 0.015, fill);
                half underFront = UICover(dFront) * present;
                half underBack = UICover(dBack) * (1.0h - underFront) * present;

                half4 tint = UITint(i);
                half4 tex = UISprite(uv);
                half l = UILuma(tex.rgb);
                half detail = lerp(1.0h, l / 0.7h, (half)_Detail);

                float bottomPx = _FillMin * sizeY;
                float depth = saturate((levelPx - pp.y) / max(levelPx - bottomPx, 1.0));
                half3 liquid = lerp(_LiquidColor.rgb, _LiquidDeep.rgb, (half)smoothstep(0.0, 1.0, depth)) * detail;
                half3 backRgb = lerp(_LiquidDeep.rgb, _LiquidColor.rgb, 0.35h) * detail * 0.8h;

                // Bubbles rise through the liquid and vanish just under the surface.
                float2 bg = float2(pp.x / 13.0, pp.y / 13.0 - _Time.y * 1.3);
                float2 cell = floor(bg);
                float hb = UIHash21(cell);
                float2 f = frac(bg) - 0.5;
                f.x += sin(_Time.y * 2.0 + hb * 30.0) * 0.18;
                float br = lerp(0.12, 0.24, frac(hb * 13.0));
                float bd = length(f);
                float bubble = (smoothstep(br, br - 0.06, bd) - smoothstep(br - 0.06, br - 0.14, bd) * 0.7) * step(0.82, hb);
                bubble *= underFront * smoothstep(-2.0, -10.0, dFront) * _Bubbles;

                float surf = exp(-dFront * dFront / 2.5) * present;
                half3 rgb = tex.rgb * _EmptyTint.rgb;
                rgb = lerp(rgb, backRgb, underBack);
                rgb = lerp(rgb, liquid, underFront);
                rgb += _SurfaceColor.rgb * (half)surf * 0.9h;
                rgb += lerp(_LiquidColor.rgb, half3(1, 1, 1), 0.6h) * (half)bubble;
                // Keep the sprite's brightest pixels (glass highlights) on top of the liquid.
                half spec = saturate((l - 0.82h) * 6.0h);
                rgb = lerp(rgb, tex.rgb, spec * 0.85h);

                half4 col;
                col.rgb = rgb * tint.rgb;
                col.a = tex.a * tint.a;
                return UIFinish(i, col);
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
