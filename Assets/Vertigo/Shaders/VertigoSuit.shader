Shader "Vertigo/Suit"
{
    // The runner's outfit, painted on the bare body from where each point sits in the T pose (metres, in the second
    // UV set, written by VertigoBuilder). Lit the same way as Vertigo/Runner.
    Properties
    {
        _Suit ("Suit", Color) = (0.085, 0.10, 0.19, 1)
        _Jacket ("Jacket", Color) = (0.16, 0.20, 0.36, 1)
        _Accent ("Accent", Color) = (0.92, 0.20, 0.09, 1)
        _Pale ("Pale", Color) = (0.86, 0.84, 0.82, 1)
        [HDR] _Visor ("Visor", Color) = (0.25, 2.1, 2.0, 1)
        _Rim ("Rim", Float) = 0.6
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull [_Cull]
        HLSLINCLUDE
        #include "VertigoCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Suit, _Jacket, _Accent, _Pale, _Visor;
            float _Rim, _Cull;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            struct Varyings { float4 posCS : SV_POSITION; float3 posWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 rest : TEXCOORD2; };

            Varyings Vert(float4 posOS : POSITION, float3 normalOS : NORMAL, float3 rest : TEXCOORD1)
            {
                Varyings o;
                o.rest = rest;
                o.posWS = TransformObjectToWorld(posOS.xyz);
                o.posCS = TransformWorldToHClip(o.posWS);
                o.normalWS = TransformObjectToWorldNormal(normalOS);
                return o;
            }

            // 1 inside a..b, with an edge one pixel wide
            float Band(float x, float a, float b) { float w = fwidth(x) + 1e-5; return saturate((x - a) / w + 0.5) * saturate((b - x) / w + 0.5); }

            float3 Outfit(float3 p, out float3 glow, out float gloss)
            {
                float ax = abs(p.x), arm = Band(ax, 0.17, 9) * Band(p.y, 1.25, 9);
                float leg = Band(p.y, -1, 0.985) * (1 - arm);
                glow = 0;
                gloss = 0.12;
                float3 c = _Jacket.rgb;

                // trousers: knee pads in front, a stripe down the outside
                float3 trousers = _Suit.rgb;
                trousers = lerp(trousers, _Jacket.rgb * 1.5, Band(p.y, 0.42, 0.57) * Band(p.z, 0.02, 9) * Band(ax, 0.045, 0.135));
                trousers = lerp(trousers, _Accent.rgb, Band(p.z, -0.016, 0.010) * Band(ax, 0.115, 9) * Band(p.y, 0.16, 0.93));
                c = lerp(c, trousers, leg);

                // shoes: accent upper, pale sole and toe cap
                float shoe = Band(p.y, -1, 0.135) * (1 - arm);
                float3 boot = lerp(_Accent.rgb, _Pale.rgb, saturate(Band(p.y, -1, 0.022) + Band(p.z, 0.165, 9)));
                boot = lerp(boot, _Suit.rgb, Band(p.y, 0.108, 0.135));
                c = lerp(c, boot, shoe);

                // jacket: belt, zip, chest band, darker flanks
                c = lerp(c, _Suit.rgb, Band(ax, 0.105, 0.2) * Band(p.y, 1.02, 1.30) * (1 - arm));
                c = lerp(c, _Accent.rgb, Band(p.y, 0.985, 1.022) * (1 - arm));
                c = lerp(c, _Pale.rgb, Band(p.y, 1.305, 1.335) * (1 - arm));
                c = lerp(c, _Pale.rgb, Band(p.x, -0.005, 0.005) * Band(p.z, 0, 9) * Band(p.y, 1.022, 1.305));

                // sleeves: shoulder flash, elbow, cuff, glove
                c = lerp(c, _Accent.rgb, arm * Band(ax, 0.285, 0.305));
                c = lerp(c, _Suit.rgb, arm * Band(ax, 0.40, 0.66));
                c = lerp(c, _Accent.rgb, arm * Band(ax, 0.66, 0.684));
                c = lerp(c, _Suit.rgb * 0.8, arm * Band(ax, 0.684, 0.80));
                c = lerp(c, _Accent.rgb, arm * Band(ax, 0.80, 9));

                // helmet and visor
                float head = Band(p.y, 1.525, 9) * (1 - arm);
                c = lerp(c, _Suit.rgb * 0.8, Band(p.y, 1.455, 1.525) * (1 - arm));
                c = lerp(c, _Pale.rgb, head);
                c = lerp(c, _Accent.rgb, head * Band(p.x, -0.012, 0.012) * Band(p.y, 1.70, 9));
                float brow = 1.690 - 6.0 * p.x * p.x, chin = 1.612 + 5.0 * p.x * p.x;
                float frame = head * Band(p.z, 0.012, 9) * Band(p.y, chin - 0.012, brow + 0.012), visor = head * Band(p.z, 0.026, 9) * Band(p.y, chin, brow);
                c = lerp(c, _Suit.rgb * 0.5, frame);
                glow = _Visor.rgb * visor * (0.55 + 0.45 * smoothstep(chin, brow, p.y));
                gloss = lerp(gloss, 0.5, max(visor, head * 0.6));
                return c;
            }

            float4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0), v = normalize(_WorldSpaceCameraPos - i.posWS);
                float3 glow; float gloss;
                float3 c = Light3(Outfit(i.rest, glow, gloss), n, i.posWS, i.posCS, 0.35);
                float3 h = normalize(v + _MainLightPosition.xyz);
                c += _MainLightColor.rgb * pow(saturate(dot(n, h)), 40.0) * gloss;
                float rim = pow(1.0 - saturate(dot(n, v)), 3.0) * _Rim;
                c += rim * SkyColor(normalize(reflect(-v, n) * float3(1, 0.5, 1) + float3(0, 0.3, 0))) * 0.6;
                return float4(Haze(c + glow, i.posWS), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment DepthFrag
            #include "VertigoPasses.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex PlainVert
            #pragma fragment DepthFrag
            #include "VertigoPasses.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex PlainVert
            #pragma fragment NormalFrag
            #include "VertigoPasses.hlsl"
            ENDHLSL
        }
    }
}
