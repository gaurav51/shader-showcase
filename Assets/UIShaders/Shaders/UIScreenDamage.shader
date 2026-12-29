// Full-screen damage overlay from shooters and action games: a vignette that closes in as
// health drops, a heartbeat, a flash on every hit and an optional lobe on the side the hit
// came from. Blood veins, frost crystals or toxic bubbles at the edge. Stretch a white Image
// over the canvas (Raycast Target off), set _Intensity to 1 - health and spike _Hit on damage.
Shader "UI/Game/Screen Damage"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Vignette)]
        [Enum(Blood, 0, Frost, 1, Toxic, 2)] _Style ("Style", Float) = 0
        _Intensity ("Intensity", Range(0, 1)) = 0.5
        _Hit ("Hit Flash", Range(0, 1)) = 0
        _EdgeColor ("Edge", Color) = (0.6, 0.0, 0.03, 1)
        _DeepColor ("Deep", Color) = (0.14, 0.0, 0.01, 1)
        _Size ("Clear Radius", Range(0, 1.2)) = 0.6
        _Softness ("Softness", Range(0.05, 1)) = 0.45
        _Detail ("Edge Detail", Range(0, 1)) = 0.7
        _Scale ("Detail Scale", Range(1, 20)) = 4

        [Header(Heartbeat)]
        _Beat ("Heartbeat", Range(0, 1)) = 0.6
        _BeatRate ("Beats Per Second", Range(0.3, 3)) = 1.1

        [Header(Direction)]
        _DirAngle ("Hit From (deg)", Range(-180, 180)) = 0
        _DirAmount ("Directional", Range(0, 1)) = 0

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

            float _Style;
            float _Intensity;
            float _Hit;
            half4 _EdgeColor;
            half4 _DeepColor;
            float _Size;
            float _Softness;
            float _Detail;
            float _Scale;
            float _Beat;
            float _BeatRate;
            float _DirAngle;
            float _DirAmount;

            // Lub-dub: two quick thumps per beat.
            float Heartbeat(float x)
            {
                float f = frac(x);
                return exp(-pow((f - 0.06) * 20.0, 2.0)) + 0.6 * exp(-pow((f - 0.24) * 20.0, 2.0));
            }

            half4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float2 px = UIPx(uv);
                float aspect = px.y / px.x;
                float2 c = (uv - 0.5) * 2.0;
                float r = length(c * float2(1.0, 0.92));
                float t = _Time.y;

                float hit = saturate(_Hit);
                float level = saturate(_Intensity + hit * 0.6);
                float beat = Heartbeat(t * _BeatRate) * _Beat * level;

                // Edge detail is laid out in screen proportions so it is never stretched.
                float2 dp = float2(c.x * aspect, c.y) * _Scale;
                float detail;
                if (_Style < 0.5)
                {
                    float v1 = 1.0 - abs(UIFbm(dp + 2.3) * 2.0 - 1.0);
                    float v2 = 1.0 - abs(UIFbm(dp * 2.1 + 7.9) * 2.0 - 1.0);
                    detail = pow(v1, 3.0) * 0.6 + pow(v2, 4.0) * 0.4;
                }
                else if (_Style < 1.5)
                {
                    float3 vo = UIVoronoi(dp * 1.4);
                    detail = (1.0 - smoothstep(0.0, 0.12, vo.y)) * 0.7 + UIFbm(dp * 3.0) * 0.5;
                }
                else
                {
                    float3 vo = UIVoronoi(dp * 1.2 + float2(0.0, -t * 0.25));
                    detail = smoothstep(0.55, 0.15, vo.x) * 0.7 + UIFbm(dp * 2.0 - t * 0.3) * 0.4;
                }

                float radius = lerp(1.35, _Size, level) - beat * 0.08;
                float field = r - detail * _Detail * 0.3 + (UIFbm(dp * 0.6) - 0.5) * 0.15;
                float v = smoothstep(radius, radius + _Softness, field) * saturate(level * 4.0);

                // Directional damage: a lobe on the side the hit came from (0 = top, clockwise).
                float2 hd = float2(sin(radians(_DirAngle)), cos(radians(_DirAngle)));
                float side = dot(normalize(c + 1e-4), hd) * 0.5 + 0.5;
                v = max(v, smoothstep(0.55, 1.15, r * pow(side, 3.0) + detail * _Detail * 0.15) * _DirAmount);

                half3 rgb = lerp(_EdgeColor.rgb, _DeepColor.rgb, (half)smoothstep(0.35, 1.0, v));
                // Blood veins darken, frost crystals brighten, toxic blobs darken a little.
                half vein = _Style < 0.5 ? -0.45h : (_Style < 1.5 ? 0.35h : -0.25h);
                rgb *= 1.0h + vein * (half)(detail * _Detail);
                rgb += _EdgeColor.rgb * (half)(hit * 0.6);

                half a = (half)max(saturate(v * (0.85 + 0.15 * beat)), hit * 0.16);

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
