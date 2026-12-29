// Heat haze, portals and dream UI: noise-warped UVs with chromatic fringe and a soft vortex.
// Keep Amount small in play; raise it for a portal open or a stun effect.
Shader "UI/Game/Warp"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Warp)]
        _Amount ("Amount", Range(0, 1)) = 0.35
        _Scale ("Noise Scale", Range(1, 30)) = 8
        _Speed ("Speed", Range(0, 4)) = 1.1
        _Strength ("Distortion (px)", Range(0, 24)) = 8
        [Enum(Heat, 0, Vortex, 1, Ripple, 2)] _Mode ("Mode", Float) = 0
        _Chroma ("Color Fringe", Range(0, 0.05)) = 0.012
        [HDR] _EdgeColor ("Edge Glow", Color) = (0.5, 1.4, 1.8, 1)
        _Edge ("Edge Glow", Range(0, 1)) = 0.35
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

            float _Amount;
            float _Scale;
            float _Speed;
            float _Strength;
            float _Mode;
            float _Chroma;
            half4 _EdgeColor;
            float _Edge;
            float _RoundRadius;

            float2 WarpUV(float2 uv)
            {
                float2 px = UIPx(uv);
                float amt = _Amount * _Strength;
                float2 offset = 0;

                if (_Mode < 0.5)
                {
                    float2 n = float2(
                        UIFbm(uv * _Scale + float2(_Time.y * _Speed, 0)),
                        UIFbm(uv * _Scale + float2(12.3, _Time.y * _Speed * 0.85)));
                    offset = (n * 2.0 - 1.0) * amt * px;
                }
                else if (_Mode < 1.5)
                {
                    float2 c = uv - 0.5;
                    float r = length(c);
                    float a = atan2(c.y, c.x) + _Amount * (0.8 - r) * sin(_Time.y * _Speed + r * 8.0);
                    float2 polar = float2(cos(a), sin(a)) * r;
                    offset = (polar - c) * amt * 0.15;
                    offset += (UIFbm(uv * _Scale + _Time.y * 0.3) - 0.5) * amt * px * 0.4;
                }
                else
                {
                    float2 halfSize;
                    float2 p = UICenterPx(uv, halfSize);
                    float d = length(p);
                    float wave = sin(d * 0.12 - _Time.y * _Speed * 6.0) * exp(-d / max(min(halfSize.x, halfSize.y), 1.0));
                    offset = normalize(p + 1e-4) * wave * amt;
                }

                return uv + offset;
            }

            half4 frag(v2f i) : SV_Target
            {
                half4 tint = UITint(i);
                float2 uv = WarpUV(i.uv);
                float2 px = UIPx(i.uv);
                float fringe = _Chroma * _Amount;

                half4 cR = UISprite(uv + float2(fringe, 0));
                half4 cG = UISprite(uv);
                half4 cB = UISprite(uv - float2(fringe, 0));
                half4 tex = half4(cR.r, cG.g, cB.b, (cR.a + cG.a + cB.a) * 0.333h);

                half shape = UIRoundAlpha(i.uv, _RoundRadius, 0);
                float edge = 1.0 - UIRoundAlpha(i.uv, _RoundRadius, 4.0);
                half3 rgb = tex.rgb * tint.rgb + _EdgeColor.rgb * (half)(edge * _Edge * _Amount);
                half a = tex.a * tint.a * shape;
                return UIFinish(i, half4(rgb, a));
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
