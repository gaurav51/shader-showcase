// Flames licking up off an icon: "ultimate ready", rage mode, win streaks and hot deals.
// Noise eats into a soft halo taken from the sprite's alpha, and the halo is sampled below
// each pixel so the tongues climb. Fade it with Intensity. Leave empty space above the icon
// in the texture, or the flames are clipped by the rect.
Shader "UI/Game/Aura"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Aura)]
        [HDR] _AuraColor ("Core", Color) = (2.2, 1.1, 0.3, 1)
        [HDR] _AuraColorB ("Tips", Color) = (1.3, 0.2, 0.05, 1)
        _Intensity ("Intensity", Range(0, 2)) = 1
        _Size ("Size (px)", Range(2, 48)) = 18
        _Rise ("Rise", Range(0, 1)) = 0.7
        _Speed ("Speed", Range(0, 4)) = 1.4
        _Scale ("Noise Scale", Range(1, 20)) = 6
        _Turbulence ("Turbulence", Range(0, 1)) = 0.6
        _Rim ("Inner Rim", Range(0, 2)) = 0.6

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

            half4 _AuraColor;
            half4 _AuraColorB;
            float _Intensity;
            float _Size;
            float _Rise;
            float _Speed;
            float _Scale;
            float _Turbulence;
            float _Rim;

            half AlphaAt(float2 uv)
            {
                return UISprite(uv).a;
            }

            half4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float2 px = UIPx(uv);
                half4 tint = UITint(i);
                half4 tex = UISprite(uv);
                half a = tex.a;
                float t = _Time.y * _Speed;
                float2 sz = px * _Size;

                // Upward-flowing noise in screen pixels, so the flames keep their size on any Image.
                float2 np = uv / px * (_Scale / 240.0);
                float n1 = UIFbm(np * float2(1.0, 0.5) - float2(0.0, t));
                float n2 = UIFbm(np * 1.7 + float2(4.1, -t * 1.5));
                float2 warp = float2(n1, n2) * 2.0 - 1.0;

                // A flame above the icon is fed by the silhouette below it.
                float2 base = uv - float2(0.0, sz.y * 0.55 * _Rise) + warp * sz * 0.4 * _Turbulence;
                half field = AlphaAt(base) * 0.2h;
                [unroll]
                for (int k = 0; k < 8; k++)
                {
                    float ang = k * 0.78539816 + 0.3926991;
                    float2 dir = float2(cos(ang), sin(ang));
                    field += AlphaAt(base + dir * sz * 0.45) * 0.06h;
                    field += AlphaAt(base + dir * sz) * 0.04h;
                }

                // Tongues: the noise eats into the halo, harder the further out it reaches.
                half flame = saturate((field * 1.7h - (1.0h - (half)n1) * 0.8h) * 2.6h);
                half hot = saturate(field * 1.6h - 0.35h);
                half3 fire = lerp(_AuraColorB.rgb, _AuraColor.rgb, saturate(flame * 0.8h + hot * 0.5h));

                // Inner rim, so the icon looks lit by its own aura.
                half nearA = 0;
                [unroll]
                for (int m = 0; m < 8; m++)
                {
                    float ang = m * 0.78539816;
                    nearA += AlphaAt(uv + float2(cos(ang), sin(ang)) * px * 2.5);
                }
                nearA *= 0.125h;
                half rim = saturate((a - nearA) * 3.0h);

                half outside = 1.0h - a;
                half power = (half)_Intensity;
                half3 premul = tex.rgb * tint.rgb * a;
                premul += fire * flame * outside * power;
                premul += _AuraColor.rgb * rim * (half)_Rim * power;
                half alpha = a + flame * outside * 0.2h * saturate(power);

                half4 col = half4(premul, alpha) * tint.a;
                return UIFinishPremul(i, col);
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
