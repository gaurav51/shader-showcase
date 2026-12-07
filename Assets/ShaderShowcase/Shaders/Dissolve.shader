// Burn-away dissolve: 3D noise threshold with a two-tone glowing ember edge and
// a height bias so the burn sweeps upward. Shadows dissolve too.
// Technique family: action RPG enemy deaths, teleports and spell effects.
Shader "ShaderShowcase/Dissolve"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.75, 0.78, 0.85, 1)
        _InnerColor ("Inner (Back Face) Color", Color) = (0.08, 0.02, 0.02, 1)
        _Glossiness ("Glossiness", Range(1, 256)) = 64
        _Dissolve ("Dissolve Amount", Range(0, 1)) = 0.35
        [Toggle] _AutoAnimate ("Auto Animate", Float) = 1
        _AnimSpeed ("Animate Speed", Float) = 0.5
        _NoiseScale ("Noise Scale", Float) = 3.0
        _HeightBias ("Upward Sweep Bias", Range(0, 1)) = 0.35
        _EdgeWidth ("Edge Width", Range(0.001, 0.3)) = 0.08
        [HDR] _EdgeColor ("Edge Hot Color", Color) = (8, 3.2, 0.6, 1)
        [HDR] _EdgeColor2 ("Edge Cool Color", Color) = (2.5, 0.2, 0.05, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "ShowcaseNoise.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _InnerColor;
            float _Glossiness;
            float _Dissolve;
            float _AutoAnimate;
            float _AnimSpeed;
            float _NoiseScale;
            float _HeightBias;
            float _EdgeWidth;
            half4 _EdgeColor;
            half4 _EdgeColor2;
        CBUFFER_END

        float DissolveAmount()
        {
            float animated = saturate((sin(_Time.y * _AnimSpeed) * 0.5 + 0.5) * 1.15 - 0.05);
            return lerp(_Dissolve, animated, _AutoAnimate);
        }

        // Positive = surface kept; near zero = burning edge.
        float DissolveField(float3 positionOS)
        {
            float n = Fbm3D(positionOS * _NoiseScale);
            float height = saturate(positionOS.y * 0.5 + 0.5); // object space, unit-ish meshes
            n = lerp(n, n * 0.5 + height * 0.5, _HeightBias);
            return n - DissolveAmount() * 1.02;
        }
        ENDHLSL

        Pass
        {
            Name "DissolveForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.positionOS = v.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 frag(Varyings i, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                float field = DissolveField(i.positionOS);
                clip(field);

                float3 N = normalize(i.normalWS) * (isFrontFace ? 1.0 : -1.0);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float atten = light.shadowAttenuation;

                float NdotL = saturate(dot(N, light.direction));
                float3 H = normalize(light.direction + V);
                float spec = pow(saturate(dot(N, H)), _Glossiness) * atten;

                half3 albedo = isFrontFace ? _BaseColor.rgb : _InnerColor.rgb;
                half3 color = albedo * (NdotL * atten * light.color + SampleSH(N)) + spec * light.color * 0.5;

                // Ember edge: hot core fading to deep red, then charred.
                float edge = 1.0 - saturate(field / _EdgeWidth);
                float charred = 1.0 - saturate(field / (_EdgeWidth * 3.0));
                color *= 1.0 - charred * 0.85;
                half3 ember = lerp(_EdgeColor2.rgb, _EdgeColor.rgb, pow(edge, 3.0));
                color += ember * smoothstep(0.0, 1.0, edge);

                color = MixFog(color, i.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ShowcaseShadow.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionOS : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = ShowcaseShadowPositionCS(TransformObjectToWorld(v.positionOS.xyz), TransformObjectToWorldNormal(v.normalOS));
                o.positionOS = v.positionOS.xyz;
                return o;
            }
            half4 frag(Varyings i) : SV_Target { clip(DissolveField(i.positionOS)); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionOS : TEXCOORD0; };
            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.positionOS = v.positionOS.xyz; return o; }
            half4 frag(Varyings i) : SV_Target { clip(DissolveField(i.positionOS)); return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
