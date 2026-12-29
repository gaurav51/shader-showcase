// Rounded boxes placed from a buffer. Speed is heat: a fast block glows and cools as it slows down.
// The bevel is in world units, so a domino and a cube have equally crisp edges (see EntropyBuilder.RoundedBox).
// With _Mirror on, blocks are flipped below the floor but lit where they really are: a true planar reflection.
Shader "Entropy/Block"
{
    Properties
    {
        [Toggle] _Mirror ("Mirror in floor", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        _Smoothness ("Smoothness", Range(0,1)) = 0.72
        _HeatGlow ("Heat glow", Range(0,12)) = 2.6
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #pragma target 4.5
        #include "EntropyCommon.hlsl"

        struct Piece { float4 posHeat, rot, halfBevel, color; };
        StructuredBuffer<Piece> _Pieces;

        CBUFFER_START(UnityPerMaterial)
        float _Mirror, _Cull, _Smoothness, _HeatGlow;
        CBUFFER_END

        struct Attributes { float3 cornerOS : POSITION; float3 normalOS : NORMAL; uint id : SV_InstanceID; };

        float3 Rotate(float4 q, float3 v) { return v + 2.0 * cross(q.xyz, cross(q.xyz, v) + q.w * v); }

        void Place(Attributes v, out float3 posWS, out float3 n)
        {
            Piece p = _Pieces[v.id];
            float3 local = v.cornerOS * (p.halfBevel.xyz - p.halfBevel.w) + v.normalOS * p.halfBevel.w;
            posWS = p.posHeat.xyz + Rotate(p.rot, local);
            n = Rotate(p.rot, v.normalOS);
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION

            struct Varyings
            {
                float4 posCS : SV_POSITION;
                float3 posWS : TEXCOORD0;
                float3 n : TEXCOORD1;
                nointerpolation float4 colorHeat : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                Place(v, o.posWS, o.n);
                float3 seen = o.posWS;
                if (_Mirror > 0.5) seen.y = -seen.y;
                o.posCS = TransformWorldToHClip(seen);
                o.colorHeat = float4(_Pieces[v.id].color.rgb, _Pieces[v.id].posHeat.w);
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float3 eye = GetCameraPositionWS();
                if (_Mirror > 0.5) { clip(i.posWS.y); eye.y = -eye.y; }
                float3 n = normalize(i.n), v = normalize(eye - i.posWS);
                float3 albedo = i.colorHeat.rgb;
                float heat = i.colorHeat.a;

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.posWS));
                float ao = 1.0;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                if (_Mirror < 0.5) ao = SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(i.posCS));
                #endif
                ao *= lerp(0.45, 1.0, saturate(i.posWS.y * 0.7 + n.y * 0.5 + 0.5));     // darker toward the floor

                float rough = 1.0 - _Smoothness, a2 = pow(max(rough, 0.05), 4.0);
                float3 h = normalize(sun.direction + v);
                float ndl = saturate(dot(n, sun.direction)), ndh = saturate(dot(n, h)), vdh = saturate(dot(v, h));
                float d = ndh * ndh * (a2 - 1.0) + 1.0;
                float spec = a2 / (d * d) * 0.25 / max(vdh * vdh * (rough + 0.5), 0.1);
                float fresnel = 0.04 + 0.96 * pow(1.0 - saturate(dot(n, v)), 5.0);

                float3 direct = sun.color * (ndl * sun.shadowAttenuation);
                float3 ambient = lerp(float3(0.05, 0.05, 0.075), float3(0.20, 0.23, 0.32), n.y * 0.5 + 0.5) * ao;
                float3 c = albedo * (direct + ambient + GlowLight(i.posWS, n, 0.3)) + direct * spec * 0.05;
                c += Studio(reflect(-v, n)) * (fresnel * 0.75 + 0.035) * ao;

                // cool back light, so dark sides still separate from the backdrop
                c += float3(0.22, 0.30, 0.55) * pow(1.0 - saturate(dot(n, v)), 3.0) * saturate(0.6 - dot(n, sun.direction)) * ao;

                if (heat < 0.0)
                {
                    // the singularity: no surface, only a burning rim
                    float rim = pow(1.0 - saturate(dot(n, v)), 3.0);
                    c = _EntropyGlowColor.rgb * rim * 9.0 + pow(rim, 3.0) * 8.0;
                }
                else
                {
                    float3 ember = lerp(albedo * 1.6 + 0.02, float3(1.0, 0.45, 0.15), saturate(heat * heat));
                    c += ember * (heat * heat * _HeatGlow);
                }

                float fog = Fog(i.posWS);
                if (_Mirror > 0.5) fog = 1.0 - (1.0 - fog) * exp(-i.posWS.y * 0.10);  // reflections sink into the floor
                return float4(lerp(c, Backdrop(-v * float3(1, 0, 1)), fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 Vert(Attributes v) : SV_POSITION
            {
                float3 p, n;
                Place(v, p, n);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, n, _LightDirection)));
            }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct V { float4 posCS : SV_POSITION; float3 n : TEXCOORD0; };
            V Vert(Attributes v)
            {
                V o; float3 p;
                Place(v, p, o.n);
                if (_Mirror > 0.5) p.y = -p.y;      // needed: with depth priming, what is not in here is never drawn
                o.posCS = TransformWorldToHClip(p);
                return o;
            }
            float4 Frag(V i) : SV_Target { return float4(normalize(i.n), 0); }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(Attributes v) : SV_POSITION
            {
                float3 p, n;
                Place(v, p, n);
                if (_Mirror > 0.5) p.y = -p.y;
                return TransformWorldToHClip(p);
            }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
