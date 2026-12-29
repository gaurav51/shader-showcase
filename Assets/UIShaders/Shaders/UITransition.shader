// Screen and menu transitions. _Progress 0 shows nothing, 1 covers the rect; animate it in,
// swap the screen, then animate it back out. Diamond and circle tiles, blinds, a clock wipe,
// a noise burn or a straight slash, each with a glowing edge. The cover is the sprite times
// the tint, so a white sprite gives a flat colour and any image works as a loading card.
Shader "UI/Game/Transition"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Transition)]
        _Progress ("Progress", Range(0, 1)) = 0.5
        [Enum(Diamonds, 0, Circles, 1, Blinds, 2, Clock, 3, Burn, 4, Slash, 5)] _Style ("Style", Float) = 0
        _Cells ("Tile Size (px)", Range(8, 256)) = 64
        _Angle ("Direction", Range(-180, 180)) = -30
        _Spread ("Sweep Spread", Range(0, 2)) = 0.8
        _Softness ("Softness (px)", Range(0, 32)) = 1.5
        [ToggleUI] _Invert ("Reveal Instead", Float) = 0

        [Header(Edge)]
        [HDR] _EdgeColor ("Edge", Color) = (1.6, 0.9, 0.3, 1)
        _EdgeWidth ("Edge Width (px)", Range(0, 32)) = 5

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

            float _Progress;
            float _Style;
            float _Cells;
            float _Angle;
            float _Spread;
            float _Softness;
            float _Invert;
            half4 _EdgeColor;
            float _EdgeWidth;

            half4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float2 halfSize;
                float2 p = UICenterPx(uv, halfSize);
                float prog = saturate(_Progress);

                float ang = radians(_Angle);
                float2 dir = float2(cos(ang), sin(ang));
                // Largest projection of a corner on the sweep direction.
                float span = max(abs(dir.x) * halfSize.x + abs(dir.y) * halfSize.y, 1.0);
                float cell = max(_Cells, 2.0);

                // sd: signed distance to the cover's edge in pixels, positive where covered.
                // glowD: distance to the moving edge, when that differs from sd.
                float sd;
                float glowD = 1e5;
                float tileGate = 1.0;
                if (_Style < 1.5)
                {
                    // Tiles grow one after another along the sweep.
                    float2 g = p / cell;
                    float2 c = floor(g) + 0.5;
                    float2 f = g - c;
                    float s = saturate(dot(c * cell, dir) / (2.0 * span) + 0.5);
                    float local = saturate(prog * (1.0 + _Spread) - s * _Spread);
                    if (_Style < 0.5) sd = (local - (abs(f.x) + abs(f.y))) * cell * 0.70710678;
                    else sd = (local * 0.7072 - length(f)) * cell;
                    tileGate = saturate(local * 12.0) * saturate((1.0 - local) * 12.0);
                }
                else if (_Style < 2.5)
                {
                    float b = dot(p, dir) / cell;
                    float c = floor(b) + 0.5;
                    float s = saturate(c * cell / (2.0 * span) + 0.5);
                    float local = saturate(prog * (1.0 + _Spread) - s * _Spread);
                    sd = (local * 0.5 - abs(b - c)) * cell;
                    tileGate = saturate(local * 12.0) * saturate((1.0 - local) * 12.0);
                }
                else if (_Style < 3.5)
                {
                    float a = frac(atan2(p.x, p.y) * 0.15915494 - _Angle / 360.0 + 1.0);
                    float arc = 6.2831853 * max(length(p), 1.0);
                    sd = (a < prog ? min(a, prog - a) : max(prog - a, a - 1.0)) * arc;
                    if (prog >= 0.9999) sd = 1e4;
                    glowD = (prog - a) * arc;
                }
                else if (_Style < 4.5)
                {
                    float s = dot(p, dir) / (2.0 * span) + 0.5;
                    float n = UIFbm(p / span * 3.0 + 3.7);
                    n = lerp(n, s, saturate(_Spread * 0.5));
                    float th = lerp(-0.08, 1.08, prog);
                    sd = (th - n) * 180.0;
                }
                else
                {
                    float s = dot(p, dir) / (2.0 * span) + 0.5;
                    float edge = lerp(-0.02, 1.02, prog);
                    sd = (edge - s) * 2.0 * span;
                }

                half cover = (half)saturate(0.5 + sd / max(_Softness, 1.0));
                if (_Invert > 0.5) cover = 1.0h - cover;
                float w = max(_EdgeWidth, 0.01);
                float edgeGate = saturate(prog * 30.0) * saturate((1.0 - prog) * 30.0) * tileGate * step(0.01, _EdgeWidth);
                if (glowD > 9e4) glowD = sd;
                half edge = (half)(exp(-glowD * glowD / (w * w)) * edgeGate);

                half4 tint = UITint(i);
                half4 tex = UISprite(uv);
                half a = tex.a * tint.a * cover;
                half4 col;
                col.rgb = tex.rgb * tint.rgb * a + _EdgeColor.rgb * edge * tex.a * tint.a;
                col.a = a;
                return UIFinishPremul(i, col);
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
