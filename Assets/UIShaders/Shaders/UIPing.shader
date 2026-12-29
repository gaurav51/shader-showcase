// Map markers, objective pings and "new" notification badges: rings that keep expanding and
// fading out of a solid core. Circle, diamond or square. Use a white sprite; put an icon
// (an exclamation mark, a number) in a child Image if the badge needs one.
Shader "UI/Game/Ping"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Rings)]
        [Enum(Circle, 0, Diamond, 1, Square, 2)] _Shape ("Shape", Float) = 0
        [HDR] _PingColor ("Ring", Color) = (1.4, 1.0, 0.3, 1)
        _Rings ("Rings", Range(1, 4)) = 2
        _Speed ("Pings Per Second", Range(0.05, 3)) = 0.7
        _Thickness ("Ring Thickness (px)", Range(0.5, 16)) = 3
        _Fill ("Inner Fill", Range(0, 1)) = 0.25
        _Start ("Start Size", Range(0, 0.9)) = 0.2

        [Header(Core)]
        _Core ("Core Size", Range(0, 0.6)) = 0.18
        [HDR] _CoreColor ("Core", Color) = (1.6, 1.25, 0.5, 1)
        _CoreBeat ("Core Beat", Range(0, 1)) = 0.35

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

            float _Shape;
            half4 _PingColor;
            float _Rings;
            float _Speed;
            float _Thickness;
            float _Fill;
            float _Start;
            float _Core;
            half4 _CoreColor;
            float _CoreBeat;

            half4 frag(v2f i) : SV_Target
            {
                float2 halfSize;
                float2 p = UICenterPx(i.uv, halfSize);
                float R = min(halfSize.x, halfSize.y);

                // Shape "radius" in pixels; k turns it back into a true distance for anti-aliasing.
                float rr;
                float k = 1.0;
                if (_Shape < 0.5) rr = length(p);
                else if (_Shape < 1.5) { rr = abs(p.x) + abs(p.y); k = 0.70710678; }
                else rr = max(abs(p.x), abs(p.y));

                float t = _Time.y * _Speed;
                float n = max(round(_Rings), 1.0);
                float maxR = R - _Thickness - 2.0;
                float ring = 0;
                float body = 0;
                float glow = 0;
                [unroll]
                for (int j = 0; j < 4; j++)
                {
                    float on = step(j + 0.5, n);
                    float ph = frac(t + j / n);
                    float e = 1.0 - pow(1.0 - ph, 2.4);
                    float rad = lerp(_Start * maxR, maxR, e);
                    float fade = (1.0 - ph) * (1.0 - ph) * on;
                    float d = (abs(rr - rad) - _Thickness * 0.5) * k;
                    ring += UICover(d) * fade;
                    glow += exp(-max(d, 0.0) / 5.0) * fade * 0.35;
                    body = max(body, UICover((rr - rad) * k) * fade * _Fill);
                }
                ring = saturate(ring);

                float beat = 1.0 + _CoreBeat * 0.12 * sin(t * 6.2831853);
                float dCore = (rr - _Core * R * beat) * k;
                half core = UICover(dCore);
                half coreGlow = (half)(exp(-max(dCore, 0.0) / max(R * 0.08, 1.0)) * 0.6);

                half ringA = (half)max(ring, body * 0.6);
                half4 col = half4(_PingColor.rgb * ringA, ringA);
                col = UIOver(half4(_CoreColor.rgb * core, core), col);
                col.rgb += _PingColor.rgb * (half)glow * (1.0h - core);
                col.rgb += _CoreColor.rgb * coreGlow * (1.0h - core);

                half4 tint = UITint(i);
                half4 tex = UISprite(i.uv);
                col *= tex.a * tint.a;
                col.rgb *= tex.rgb * tint.rgb;
                return UIFinishPremul(i, col);
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
