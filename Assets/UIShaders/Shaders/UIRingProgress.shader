// Ultimate charge, hold-to-confirm, revive and reload timers, and loading spinners.
// A procedural ring on a white Image: drive _Fill from 0 to 1, or set Mode to Spinner for an
// endless loader. Put the icon in a child Image so it sits inside the ring.
Shader "UI/Game/Ring Progress"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Ring)]
        [Enum(Fill, 0, Spinner, 1)] _Mode ("Mode", Float) = 0
        _Fill ("Fill", Range(0, 1)) = 0.68
        _Radius ("Radius", Range(0.1, 1)) = 0.82
        _Thickness ("Thickness", Range(0.02, 0.8)) = 0.16
        _StartAngle ("Start Angle", Range(-180, 180)) = 0
        [ToggleUI] _CounterClockwise ("Counter Clockwise", Float) = 0
        [ToggleUI] _RoundCaps ("Round Caps", Float) = 1
        _Segments ("Segments (0 = solid)", Range(0, 64)) = 0
        _Gap ("Segment Gap (px)", Range(0, 16)) = 3

        [Header(Color)]
        [HDR] _ColorA ("Start", Color) = (0.3, 0.8, 1.4, 1)
        [HDR] _ColorB ("End", Color) = (1.1, 0.45, 1.6, 1)
        _TrackColor ("Track", Color) = (0.05, 0.06, 0.1, 0.75)
        [HDR] _GlowColor ("Glow", Color) = (0.35, 0.75, 1.6, 1)
        _Glow ("Glow", Range(0, 2)) = 0.55
        _GlowSize ("Glow Size (px)", Range(1, 40)) = 9
        _Head ("Head Spark", Range(0, 3)) = 1
        _ReadyPulse ("Ready Pulse", Range(0, 1)) = 0.6

        [Header(Spinner)]
        _SpinSpeed ("Spin Speed", Range(0, 4)) = 1.1
        _SpinLength ("Max Length", Range(0.1, 0.95)) = 0.7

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

            float _Mode;
            float _Fill;
            float _Radius;
            float _Thickness;
            float _StartAngle;
            float _CounterClockwise;
            float _RoundCaps;
            float _Segments;
            float _Gap;
            half4 _ColorA;
            half4 _ColorB;
            half4 _TrackColor;
            half4 _GlowColor;
            float _Glow;
            float _GlowSize;
            float _Head;
            float _ReadyPulse;
            float _SpinSpeed;
            float _SpinLength;

            // Unit direction of a point `u` turns along the ring, measured the way the ring fills.
            float2 RingDir(float u, float start, float dirSign)
            {
                float ang = (start + u * dirSign) * 6.2831853;
                return float2(sin(ang), cos(ang));
            }

            half4 frag(v2f i) : SV_Target
            {
                float2 halfSize;
                float2 p = UICenterPx(i.uv, halfSize);
                float R = min(halfSize.x, halfSize.y);
                float r = length(p);

                float halfT = max(_Thickness * R * 0.5, 0.75);
                float mid = _Radius * R - halfT;
                float dRing = abs(r - mid) - halfT;

                float start = _StartAngle / 360.0;
                float dirSign = _CounterClockwise > 0.5 ? -1.0 : 1.0;
                // Angle from the start in the fill direction, 0..1, 0 straight up.
                float a = frac((atan2(p.x, p.y) * 0.15915494 - start) * dirSign + 1.0);

                bool segmented = _Segments >= 1.0;
                if (segmented)
                {
                    float n = round(_Segments);
                    float s = frac(a * n);
                    float gapPx = min(s, 1.0 - s) / n * 6.2831853 * r;
                    dRing = max(dRing, _Gap * 0.5 - gapPx);
                }

                float arcStart = 0.0;
                float arcLen = saturate(_Fill);
                if (_Mode > 0.5)
                {
                    // Material-style loader: the head runs ahead, then the tail catches up.
                    float k = _Time.y * _SpinSpeed;
                    float cyc = floor(k);
                    float f = frac(k);
                    float span = _SpinLength - 0.06;
                    float head = (cyc + smoothstep(0.0, 0.5, f)) * span;
                    float tail = (cyc + smoothstep(0.5, 1.0, f)) * span;
                    arcStart = frac(tail + k * 0.2);
                    arcLen = head - tail + 0.06;
                }

                bool full = arcLen >= 0.9995;
                bool none = arcLen <= 0.0005;
                float u = frac(a - arcStart + 1.0);
                bool inArc = u <= arcLen;

                float2 c0 = RingDir(arcStart, start, dirSign) * mid;
                float2 c1 = RingDir(arcStart + arcLen, start, dirSign) * mid;

                float dArc;
                if (_RoundCaps > 0.5 && !segmented)
                {
                    float dCaps = min(length(p - c0), length(p - c1)) - halfT;
                    dArc = min(inArc ? dRing : 1e5, dCaps);
                }
                else
                {
                    float circ = 6.2831853 * max(r, 1.0);
                    float outside = inArc ? -min(u, arcLen - u) : min(u - arcLen, 1.0 - u);
                    dArc = max(dRing, outside * circ);
                }
                if (full) dArc = dRing;

                // Gradient runs along the filled part; the caps take the colour of their own end.
                float g = inArc ? u / max(arcLen, 1e-3) : (u - arcLen < 1.0 - u ? 1.0 : 0.0);
                half3 arcCol = lerp(_ColorA.rgb, _ColorB.rgb, (half)saturate(g));
                float ready = (_Mode < 0.5 && _Fill >= 0.999) ? (0.5 + 0.5 * sin(_Time.y * 6.0)) * _ReadyPulse : 0.0;
                arcCol *= 1.0h + (half)ready * 0.6h;

                half trackA = UICover(dRing) * _TrackColor.a;
                half arcA = none ? 0.0h : UICover(dArc);
                float glow = none ? 0.0 : exp(-max(dArc, 0.0) / max(_GlowSize, 1.0)) * _Glow * (1.0 + ready * 1.5);
                float edgeRoom = min(halfSize.x - abs(p.x), halfSize.y - abs(p.y));
                glow *= smoothstep(0.0, max(_GlowSize, 1.0), edgeRoom);

                float head = 0.0;
                if (!full && !none)
                {
                    float dh = length(p - c1);
                    head = exp(-dh * dh / (halfT * halfT * 1.6)) * _Head;
                }

                half4 col = half4(_TrackColor.rgb * trackA, trackA);
                col = UIOver(half4(arcCol * arcA, arcA), col);
                col.rgb += _GlowColor.rgb * (half)glow * (1.0h - arcA);
                col.rgb += lerp(_ColorB.rgb, half3(1, 1, 1), 0.5h) * (half)head;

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
