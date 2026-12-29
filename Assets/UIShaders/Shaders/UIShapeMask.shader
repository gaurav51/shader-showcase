// Player avatars, squad portraits and profile frames: crops any image to a circle, rounded
// square, hexagon or diamond, with a gradient border, an inner shadow, a pulsing glow (voice
// chat "speaking", selection) and an online-status dot. Zoom and Offset frame the face.
Shader "UI/Game/Shape Mask"
{
    Properties
    {
        [PerRendererData] _MainTex ("Image", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Shape)]
        [Enum(Circle, 0, Rounded Square, 1, Hexagon, 2, Diamond, 3)] _Shape ("Shape", Float) = 0
        _Size ("Size", Range(0.2, 1)) = 0.86
        _Corner ("Corner Radius", Range(0, 0.5)) = 0.24
        _Rotation ("Rotation", Range(-180, 180)) = 0
        _Zoom ("Image Zoom", Range(0.5, 3)) = 1
        _OffsetX ("Image Offset X", Range(-0.5, 0.5)) = 0
        _OffsetY ("Image Offset Y", Range(-0.5, 0.5)) = 0

        [Header(Border)]
        _Border ("Border (px)", Range(0, 24)) = 5
        _BorderColor ("Border Top", Color) = (1, 0.88, 0.5, 1)
        _BorderColorB ("Border Bottom", Color) = (0.7, 0.42, 0.12, 1)
        _InnerShadow ("Inner Shadow (px)", Range(0, 32)) = 10
        _InnerShadowAlpha ("Inner Shadow", Range(0, 1)) = 0.45

        [Header(Glow)]
        [HDR] _GlowColor ("Glow", Color) = (0.4, 1.4, 0.8, 1)
        _Glow ("Glow", Range(0, 2)) = 0
        _GlowSize ("Glow Size (px)", Range(1, 40)) = 10
        _GlowPulse ("Glow Pulse", Range(0, 1)) = 0.5

        [Header(Status Dot)]
        _Dot ("Dot", Range(0, 1)) = 0
        _DotColor ("Dot", Color) = (0.25, 0.95, 0.4, 1)
        _DotSize ("Dot Size", Range(0.05, 0.4)) = 0.15
        _DotAngle ("Dot Angle", Range(-180, 180)) = 135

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
            float _Size;
            float _Corner;
            float _Rotation;
            float _Zoom;
            float _OffsetX;
            float _OffsetY;
            float _Border;
            half4 _BorderColor;
            half4 _BorderColorB;
            float _InnerShadow;
            float _InnerShadowAlpha;
            half4 _GlowColor;
            float _Glow;
            float _GlowSize;
            float _GlowPulse;
            float _Dot;
            half4 _DotColor;
            float _DotSize;
            float _DotAngle;

            // Flat-top hexagon, r = distance from the centre to an edge.
            float SdHexagon(float2 p, float r)
            {
                const float3 k = float3(-0.866025404, 0.5, 0.577350269);
                p = abs(p);
                p -= 2.0 * min(dot(k.xy, p), 0.0) * k.xy;
                p -= float2(clamp(p.x, -k.z * r, k.z * r), r);
                return length(p) * sign(p.y);
            }

            float SdRoundSquare(float2 p, float b, float rad)
            {
                float2 q = abs(p) - b + rad;
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - rad;
            }

            float ShapeDist(float2 q, float s)
            {
                if (_Shape < 0.5) return length(q) - s;
                if (_Shape < 1.5) return SdRoundSquare(q, s, _Corner * s);
                if (_Shape < 2.5) return SdHexagon(q.yx, s * 0.8660254);
                return (abs(q.x) + abs(q.y) - s) * 0.70710678;
            }

            half4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float2 halfSize;
                float2 p = UICenterPx(uv, halfSize);
                float R = min(halfSize.x, halfSize.y);
                float S = _Size * R;
                float d = ShapeDist(UIRotate(p, _Rotation), S);

                float2 iuv = (uv - 0.5) / max(_Zoom, 0.01) + 0.5 + float2(_OffsetX, _OffsetY);
                half4 img = UISprite(iuv);
                half4 tint = UITint(i);

                half inside = UICover(d);
                // Inner shadow hugs the inside of the edge, heavier toward the top.
                half shade = (half)(saturate(1.0 + d / max(_InnerShadow, 0.5)) * _InnerShadowAlpha * lerp(0.6, 1.0, uv.y));
                half3 imgRgb = img.rgb * tint.rgb * (1.0h - shade);
                half4 col = half4(imgRgb * img.a, img.a) * inside;

                // Border with a vertical gradient and a hairline highlight on its inner edge.
                half border = _Border > 0.01 ? UICover(abs(d + _Border * 0.5) - _Border * 0.5) : 0.0h;
                half3 bc = lerp(_BorderColorB.rgb, _BorderColor.rgb, (half)uv.y);
                bc += (half)(exp(-pow((d + _Border) / 0.9, 2.0)) * 0.35);
                col = UIOver(half4(bc * border, border), col);

                // The glow fades out before the rect's edge so it is never cut off.
                float pulse = lerp(1.0, 0.55 + 0.45 * sin(_Time.y * 5.0), _GlowPulse);
                float edgeRoom = min(halfSize.x - abs(p.x), halfSize.y - abs(p.y));
                float glowFall = exp(-max(d, 0.0) / max(_GlowSize, 1.0)) * smoothstep(0.0, max(_GlowSize, 1.0) * 0.8, edgeRoom);
                half glow = (half)(glowFall * _Glow * pulse) * (1.0h - inside);
                col.rgb += _GlowColor.rgb * glow;

                // Status dot straddling the rim, cut out of the frame by a dark ring.
                // The rim is found by stepping the shape's distance field out from the centre.
                float da = radians(_DotAngle);
                float2 dirD = float2(sin(da), cos(da));
                float rb = S * 0.7;
                [unroll]
                for (int it = 0; it < 4; it++)
                    rb -= ShapeDist(UIRotate(dirD * rb, _Rotation), S);
                float dotR = _DotSize * S;
                float2 dp = dirD * (rb - dotR * 0.45);
                float dd = length(p - dp) - dotR;
                half dotRing = UICover(dd - max(R * 0.035, 2.0)) * (half)_Dot;
                half dotA = UICover(dd) * (half)_Dot;
                float2 sp = p - dp + dotR * float2(0.35, -0.35);
                half dotSpec = (half)exp(-dot(sp, sp) / max(dotR * dotR * 0.12, 1.0));
                col = UIOver(half4(0.04h, 0.04h, 0.07h, 1.0h) * dotRing, col);
                col = UIOver(half4((_DotColor.rgb + dotSpec * 0.5h) * dotA, dotA), col);

                col *= tint.a;
                return UIFinishPremul(i, col);
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
