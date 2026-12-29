// Scrolling menu backgrounds: stripes, checker, halftone dots, grid, honeycomb and chevrons,
// in two colours, rotated and drifting, with an edge fade. Sized in screen pixels, so the
// pattern keeps its scale on any Image. Use a white sprite.
Shader "UI/Game/Pattern"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Pattern)]
        [Enum(Stripes, 0, Checker, 1, Dots, 2, Grid, 3, Hexagons, 4, Chevrons, 5)] _Pattern ("Pattern", Float) = 0
        _ColorA ("Color A", Color) = (0.1, 0.11, 0.2, 1)
        _ColorB ("Color B", Color) = (0.16, 0.17, 0.3, 1)
        _Scale ("Cell Size (px)", Range(4, 256)) = 48
        _Angle ("Angle", Range(-180, 180)) = 45
        _Thickness ("Thickness", Range(0.02, 0.98)) = 0.5
        _Softness ("Softness (px)", Range(0.5, 24)) = 1

        [Header(Motion)]
        _ScrollX ("Scroll X (cells per s)", Range(-4, 4)) = 0.25
        _ScrollY ("Scroll Y (cells per s)", Range(-4, 4)) = 0
        _Wave ("Wave", Range(0, 1)) = 0
        _Pulse ("Dot Pulse", Range(0, 1)) = 0
        _Twinkle ("Hex Twinkle", Range(0, 1)) = 0.5

        [Header(Fade)]
        [Enum(None, 0, Radial, 1, Vertical, 2, Horizontal, 3)] _FadeMode ("Fade", Float) = 1
        _Fade ("Fade Amount", Range(0, 1)) = 0.6
        _FadeColor ("Fade To", Color) = (0.02, 0.02, 0.05, 1)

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

            float _Pattern;
            half4 _ColorA;
            half4 _ColorB;
            float _Scale;
            float _Angle;
            float _Thickness;
            float _Softness;
            float _ScrollX;
            float _ScrollY;
            float _Wave;
            float _Pulse;
            float _Twinkle;
            float _FadeMode;
            float _Fade;
            half4 _FadeColor;

            // 0 at a hexagon's centre, 0.5 on its edge (pointy-top cells, unit spacing).
            float HexDist(float2 p)
            {
                p = abs(p);
                return max(dot(p, float2(0.5, 0.8660254)), p.x);
            }

            half4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float2 px = UIPx(uv);
                float2 pp = (uv - 0.5) / px;
                float t = _Time.y;
                float cell = max(_Scale, 1.0);

                float2 g = UIRotate(pp, _Angle) / cell;
                g += float2(_ScrollX, _ScrollY) * t;
                g.x += sin(g.y * 1.4 + t * 1.3) * 0.22 * _Wave;

                // Half-width of the anti-aliasing band, in cells.
                float aa = max(_Softness, 0.5) / cell * 0.5;
                float m;
                if (_Pattern < 0.5)
                {
                    float d = abs(frac(g.x) - 0.5) - _Thickness * 0.5;
                    m = smoothstep(aa, -aa, d);
                }
                else if (_Pattern < 1.5)
                {
                    float2 f = frac(g) - 0.5;
                    float edge = min(0.5 - abs(f.x), 0.5 - abs(f.y));
                    float parity = step(0.25, frac((floor(g.x) + floor(g.y)) * 0.5));
                    m = lerp(0.5, parity, smoothstep(0.0, aa * 2.0, edge));
                }
                else if (_Pattern < 2.5)
                {
                    float2 id = floor(g);
                    float2 f = frac(g) - 0.5;
                    float wave = 0.5 + 0.5 * sin((id.x + id.y) * 0.45 - t * 2.2);
                    float rad = _Thickness * 0.5 * lerp(1.0, wave, _Pulse);
                    m = smoothstep(aa, -aa, length(f) - rad);
                }
                else if (_Pattern < 3.5)
                {
                    float2 e = 0.5 - abs(frac(g) - 0.5);
                    m = smoothstep(aa, -aa, min(e.x, e.y) - _Thickness * 0.12);
                }
                else if (_Pattern < 4.5)
                {
                    const float2 s = float2(1.0, 1.7320508);
                    float2 ha = (frac(g / s) - 0.5) * s;
                    float2 hb = (frac((g - s * 0.5) / s) - 0.5) * s;
                    float2 gv = dot(ha, ha) < dot(hb, hb) ? ha : hb;
                    float2 id = round((g - gv) * float2(2.0, 1.1547005));
                    float edge = 0.5 - HexDist(gv);
                    m = smoothstep(aa, -aa, edge - _Thickness * 0.1);
                    // A few cells glow on and off, the "tech honeycomb" look.
                    float h = UIHash21(id);
                    float lit = step(0.9, h) * (0.5 + 0.5 * sin(t * 1.7 + h * 50.0)) * _Twinkle;
                    m = max(m, lit * 0.6 * smoothstep(0.0, 0.12, edge));
                }
                else
                {
                    float y = g.y + abs(frac(g.x) - 0.5);
                    float d = abs(frac(y) - 0.5) - _Thickness * 0.5;
                    m = smoothstep(aa * 1.4, -aa * 1.4, d);
                }

                half4 pc = lerp(_ColorA, _ColorB, (half)m);

                float fade = 0.0;
                if (_FadeMode < 0.5) fade = 0.0;
                else if (_FadeMode < 1.5) fade = smoothstep(0.15, 0.95, length((uv - 0.5) * 1.6));
                else if (_FadeMode < 2.5) fade = smoothstep(0.2, 1.0, abs(uv.y - 0.5) * 2.0);
                else fade = smoothstep(0.2, 1.0, abs(uv.x - 0.5) * 2.0);
                pc = lerp(pc, _FadeColor, (half)(fade * _Fade));

                half4 tint = UITint(i);
                half4 tex = UISprite(uv);
                half4 col;
                col.rgb = pc.rgb * tex.rgb * tint.rgb;
                col.a = pc.a * tex.a * tint.a;
                return UIFinish(i, col);
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
