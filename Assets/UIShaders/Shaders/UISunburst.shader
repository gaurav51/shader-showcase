// Rotating light rays behind a reward: loot popups, level-ups, "legendary" reveals and victory
// screens. Put it on a white Image behind the item; everything is procedural. It adds light by
// default, which reads best on dark UI. Lower Additive to paint it on light screens.
Shader "UI/Game/Sunburst"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Rays)]
        [HDR] _RayColor ("Rays", Color) = (1.5, 1.05, 0.4, 1)
        _Rays ("Ray Count", Range(3, 48)) = 14
        _Width ("Ray Width", Range(0.05, 0.95)) = 0.4
        _Softness ("Softness", Range(0.01, 1)) = 0.3
        _Speed ("Turns Per Second", Range(-0.5, 0.5)) = 0.03
        _Twist ("Twist", Range(-3, 3)) = 0
        [HDR] _RayColorB ("Counter Rays", Color) = (1.2, 0.55, 0.18, 1)
        _Counter ("Counter Layer", Range(0, 1)) = 0.5

        [Header(Light)]
        [HDR] _GlowColor ("Core Glow", Color) = (1.7, 1.3, 0.75, 1)
        _Glow ("Core Size", Range(0, 1)) = 0.32
        _Falloff ("Falloff", Range(0.2, 4)) = 1.3
        _Pulse ("Pulse", Range(0, 1)) = 0.25
        _Sparkles ("Sparkles", Range(0, 2)) = 0.8
        _Additive ("Additive", Range(0, 1)) = 1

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

            half4 _RayColor;
            float _Rays;
            float _Width;
            float _Softness;
            float _Speed;
            float _Twist;
            half4 _RayColorB;
            float _Counter;
            half4 _GlowColor;
            float _Glow;
            float _Falloff;
            float _Pulse;
            float _Sparkles;
            float _Additive;

            // a is measured in ray periods; ray centres sit on the half-integers.
            float RayMask(float a, float width, float soft)
            {
                float d = abs(frac(a) - 0.5) * 2.0;
                return smoothstep(width + soft, width - soft, d);
            }

            half4 frag(v2f i) : SV_Target
            {
                float2 halfSize;
                float2 p = UICenterPx(i.uv, halfSize);
                float scale = min(halfSize.x, halfSize.y);
                float r = length(p) / scale;
                float turn = atan2(p.y, p.x) * 0.15915494;
                float t = _Time.y;

                // Angular size of one pixel: rays stay crisp at the rim and never alias at the centre.
                float pixTurn = 1.0 / (6.2831853 * max(length(p), 1.0));

                float n = max(round(_Rays), 1.0);
                float a1 = (turn + t * _Speed) * n + r * _Twist;
                float ray1 = RayMask(a1, _Width, max(_Softness * 0.5, n * pixTurn * 2.0));
                // Every ray gets its own length so the burst does not read as a perfect star.
                float id1 = fmod(floor(a1) + n * 64.0, n);
                float len1 = lerp(0.72, 1.0, UIHash21(float2(id1, 7.3)));

                float n2 = round(n * 1.5);
                float a2 = (turn - t * _Speed * 0.6) * n2 - r * _Twist * 0.5 + 0.25;
                float ray2 = RayMask(a2, _Width * 0.5, max(_Softness * 0.5, n2 * pixTurn * 2.0));

                float inner = smoothstep(0.0, 0.1, r);
                float fade1 = pow(saturate(1.0 - r / len1), _Falloff) * inner;
                float fade2 = pow(saturate(1.0 - r * 1.1), _Falloff) * inner;

                float g = max(_Glow * 0.5, 1e-3);
                float core = exp(-r * r / (g * g)) * 0.75 + exp(-r / (g * 0.7)) * 0.35;

                // Sparkles ride along with the rays.
                float2 q = UIRotate(p / scale, t * _Speed * 360.0) * 6.0;
                float2 cell = floor(q);
                float2 f = frac(q) - 0.5;
                float h = UIHash21(cell + 31.7);
                f -= (UIHash22(cell) - 0.5) * 0.6;
                float tw = pow(saturate(sin(t * lerp(1.5, 3.5, h) + h * 40.0) * 0.5 + 0.5), 3.0);
                float star = (exp(-abs(f.x) * 40.0) * exp(-abs(f.y) * 6.0) + exp(-abs(f.y) * 40.0) * exp(-abs(f.x) * 6.0)) * 0.6
                           + exp(-dot(f, f) * 300.0);
                star *= step(0.82, h) * tw * saturate(1.0 - r) * inner;

                float pulse = 1.0 + _Pulse * 0.3 * sin(t * 2.6);
                half3 light = _RayColor.rgb * (ray1 * fade1)
                            + _RayColorB.rgb * (ray2 * fade2 * _Counter * 0.75)
                            + _GlowColor.rgb * core
                            + _RayColor.rgb * star * _Sparkles * 1.5;
                light *= pulse;

                half4 tint = UITint(i);
                half4 tex = UISprite(i.uv);
                half cover = tex.a * tint.a;
                half4 col;
                col.rgb = light * tex.rgb * tint.rgb * cover;
                col.a = saturate(UILuma(light)) * (1.0h - _Additive) * cover;
                return UIFinishPremul(i, col);
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
