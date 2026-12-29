// Shooter and fighting-game health: slanted segments, a bright chip-damage trail that drains
// after a hit, a heal preview, and a pulse when health runs low. _Fill is the real value and
// _Trail lags behind it; the UI > Game Bar Trail component drives both from one number.
// Use a white sprite.
Shader "UI/Game/Segmented Bar"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Value)]
        _Fill ("Fill", Range(0, 1)) = 0.62
        _Trail ("Trail", Range(0, 1)) = 0.8
        [ToggleUI] _Flip ("Flip", Float) = 0

        [Header(Segments)]
        _Segments ("Segments", Range(1, 40)) = 10
        _Gap ("Gap (px)", Range(0, 16)) = 3
        _Skew ("Slant (px)", Range(-60, 60)) = 12
        _Outline ("Outline (px)", Range(0, 6)) = 1.5
        _OutlineColor ("Outline", Color) = (0, 0, 0, 0.7)

        [Header(Colors)]
        _FillColor ("Fill", Color) = (0.35, 1, 0.55, 1)
        _FillShade ("Fill Shade", Color) = (0.04, 0.5, 0.25, 1)
        _TrackColor ("Track", Color) = (0.04, 0.05, 0.08, 0.85)
        [HDR] _TrailColor ("Damage Trail", Color) = (1.5, 1.25, 0.95, 1)
        [HDR] _HealColor ("Heal Preview", Color) = (0.55, 1.5, 0.85, 1)

        [Header(Low Health)]
        _LowThreshold ("Threshold", Range(0, 1)) = 0.3
        _LowColor ("Low Fill", Color) = (1, 0.2, 0.16, 1)
        _LowPulse ("Pulse", Range(0, 1)) = 0.6

        [Header(Finish)]
        _Bevel ("Bevel", Range(0, 1)) = 0.6
        _Sheen ("Sheen", Range(0, 1)) = 0.3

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
            float _Trail;
            float _Flip;
            float _Segments;
            float _Gap;
            float _Skew;
            float _Outline;
            half4 _OutlineColor;
            half4 _FillColor;
            half4 _FillShade;
            half4 _TrackColor;
            half4 _TrailColor;
            half4 _HealColor;
            float _LowThreshold;
            half4 _LowColor;
            float _LowPulse;
            float _Bevel;
            float _Sheen;

            half4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float2 px = UIPx(uv);
                float2 size = 1.0 / px;
                float2 p = uv * size;
                float x = _Flip > 0.5 ? size.x - p.x : p.x;
                float v = uv.y;
                float t = _Time.y;

                // Lean every edge by _Skew pixels across the bar height.
                float inset = abs(_Skew) * 0.5;
                float xs = x - (v - 0.5) * _Skew;
                float usable = max(size.x - 2.0 * inset, 1.0);
                float u = (xs - inset) / usable;

                float n = max(round(_Segments), 1.0);
                float gap = n > 1.0 ? _Gap : 0.0;
                float period = (usable + gap) / n;
                float run = xs - inset;
                float local = run - floor(run / period) * period;
                float dSide = max(-local, local - (period - gap));
                float dEnds = max(inset - xs, xs - (size.x - inset));
                float slant = size.y * rsqrt(size.y * size.y + _Skew * _Skew);
                float dVert = max(0.5 - p.y, p.y - (size.y - 0.5));
                float d = max(max(dSide, dEnds) * slant, dVert);
                half cover = UICover(d);
                half inner = _Outline > 0.01 ? UICover(d + _Outline) : 1.0h;

                float fill = saturate(_Fill);
                float trail = saturate(_Trail);
                float lo = min(fill, trail);
                float hi = max(fill, trail);
                float aaU = 1.0 / usable;
                float solid = 1.0 - smoothstep(lo - aaU, lo + aaU, u);
                float ghost = saturate((1.0 - smoothstep(hi - aaU, hi + aaU, u)) - solid);

                float low = 1.0 - smoothstep(_LowThreshold, _LowThreshold + 0.01, fill);
                float beat = 0.5 + 0.5 * sin(t * 7.5);
                half3 top = lerp(_FillColor.rgb, _LowColor.rgb, (half)low);
                half3 shade = lerp(_FillShade.rgb, _LowColor.rgb * 0.35h, (half)low);
                half3 fillRgb = lerp(shade, top, (half)smoothstep(0.0, 0.8, v));
                fillRgb += (half)(_Bevel * 0.35 * smoothstep(0.6, 0.92, v));
                fillRgb *= (half)lerp(1.0 - _Bevel * 0.4, 1.0, smoothstep(0.0, 0.25, v));
                fillRgb *= (half)(1.0 + low * _LowPulse * beat * 0.7);
                fillRgb += (half)(UISweep(uv, 70.0, 0.06, 0.25, 0.5, 0.0) * _Sheen);

                half3 ghostRgb;
                if (trail > fill)
                {
                    ghostRgb = _TrailColor.rgb * (half)lerp(0.85, 1.0, smoothstep(0.0, 0.9, v));
                }
                else
                {
                    // Heal preview: stripes marching toward the full end.
                    float stripe = smoothstep(0.35, 0.65, abs(frac((xs + p.y) / 9.0 - t * 1.6) - 0.5) * 2.0);
                    ghostRgb = _HealColor.rgb * (half)lerp(0.55, 1.0, stripe);
                }

                half3 rgb = _TrackColor.rgb * (half)lerp(0.7, 1.15, v);
                half a = _TrackColor.a;
                rgb = lerp(rgb, ghostRgb, (half)ghost);
                a = lerp(a, 1.0h, (half)ghost);
                rgb = lerp(rgb, fillRgb, (half)solid);
                a = lerp(a, 1.0h, (half)solid);
                rgb = lerp(_OutlineColor.rgb, rgb, inner);
                a = lerp(_OutlineColor.a, a, inner) * cover;

                half4 tint = UITint(i);
                half4 tex = UISprite(uv);
                half4 col;
                col.rgb = rgb * tex.rgb * tint.rgb;
                col.a = a * tex.a * tint.a;
                return UIFinish(i, col);
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
