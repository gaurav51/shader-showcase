// Neon tube rim on any sprite silhouette: outer glow, inner tube, flicker and a slow crawl.
// Leave empty padding around the icon so the bloom is not clipped by the Image rect.
Shader "UI/Game/Neon"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Neon)]
        [HDR] _NeonColor ("Tube", Color) = (0.4, 1.6, 2.2, 1)
        [HDR] _NeonColorB ("Bloom", Color) = (0.15, 0.55, 1.4, 1)
        _Intensity ("Intensity", Range(0, 3)) = 1.2
        _Width ("Tube Width (px)", Range(0.5, 12)) = 2.5
        _Bloom ("Bloom Size (px)", Range(2, 48)) = 14
        _Fill ("Fill Opacity", Range(0, 1)) = 0.15
        _Flicker ("Flicker", Range(0, 1)) = 0.35
        _Crawl ("Crawl", Range(0, 4)) = 0.8
        _Segments ("Segments", Range(0, 32)) = 0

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

            half4 _NeonColor;
            half4 _NeonColorB;
            float _Intensity;
            float _Width;
            float _Bloom;
            float _Fill;
            float _Flicker;
            float _Crawl;
            float _Segments;

            half AlphaAt(float2 uv)
            {
                return UISprite(uv).a;
            }

            // Approximate signed distance from alpha edge via 8-tap dilation.
            float EdgeDist(float2 uv)
            {
                float2 px = UIPx(uv);
                half a0 = AlphaAt(uv);
                float inside = a0 > 0.5 ? 1.0 : -1.0;
                float best = 99.0;
                [unroll]
                for (int k = 0; k < 8; k++)
                {
                    float ang = k * 0.78539816;
                    float2 dir = float2(cos(ang), sin(ang));
                    [unroll]
                    for (int s = 1; s <= 4; s++)
                    {
                        float dist = s * max(_Bloom, _Width) * 0.28;
                        half a = AlphaAt(uv + dir * px * dist);
                        float crossed = (inside > 0.0) ? (a < 0.5 ? 1.0 : 0.0) : (a > 0.5 ? 1.0 : 0.0);
                        if (crossed > 0.5) best = min(best, dist);
                    }
                }
                return inside * best;
            }

            half4 frag(v2f i) : SV_Target
            {
                half4 tint = UITint(i);
                half4 tex = UISprite(i.uv);
                float d = EdgeDist(i.uv); // negative inside

                float flicker = 1.0 - _Flicker * (0.35 + 0.65 * UINoise(float2(_Time.y * 11.0, 3.7)));
                float crawl = 1.0;
                if (_Crawl > 0.01)
                {
                    float ang = UIAngle01(i.uv);
                    crawl = 0.65 + 0.35 * sin((ang + _Time.y * _Crawl) * 6.2831853 * max(_Segments, 1.0));
                    if (_Segments < 0.5) crawl = 0.75 + 0.25 * sin(_Time.y * _Crawl * 4.0 + ang * 12.0);
                }

                float tube = exp(-pow(abs(d) / max(_Width, 0.5), 1.6)) * flicker * crawl;
                float bloom = exp(-max(abs(d), 0.0) / max(_Bloom, 1.0)) * flicker;
                half fill = tex.a * (half)_Fill;

                half3 light = _NeonColor.rgb * (half)(tube * _Intensity)
                            + _NeonColorB.rgb * (half)(bloom * _Intensity * 0.55);
                half fillA = fill * tint.a;
                half glowA = (half)saturate(tube * 0.85 + bloom * 0.35) * tint.a;
                half4 col = half4(tex.rgb * tint.rgb * fillA, fillA);
                col = UIOver(half4(light * glowA, glowA * 0.65h), col);
                return UIFinishPremul(i, col);
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
