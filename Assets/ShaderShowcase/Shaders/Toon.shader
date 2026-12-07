// Cel / toon shading with banded light ramp, hard anime-style specular,
// light-side rim light and an inverted-hull outline.
// Technique family: stylised action-adventure and anime-styled open-world games.
Shader "ShaderShowcase/Toon"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1, 0.55, 0.35, 1)
        _ShadowColor ("Shadow Color", Color) = (0.35, 0.2, 0.4, 1)
        _Bands ("Light Bands", Range(1, 6)) = 3
        _BandSmooth ("Band Softness", Range(0.001, 0.5)) = 0.05
        [HDR] _SpecColor ("Specular Color", Color) = (1, 1, 1, 1)
        _SpecSize ("Specular Size", Range(0, 1)) = 0.12
        [HDR] _RimColor ("Rim Color", Color) = (1.2, 1.0, 0.9, 1)
        _RimSize ("Rim Size", Range(0, 1)) = 0.3
        _OutlineColor ("Outline Color", Color) = (0.08, 0.04, 0.1, 1)
        _OutlineWidth ("Outline Width", Range(0, 3)) = 1.0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _ShadowColor;
            float _Bands;
            float _BandSmooth;
            half4 _SpecColor;
            float _SpecSize;
            half4 _RimColor;
            float _RimSize;
            half4 _OutlineColor;
            float _OutlineWidth;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ToonForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));

                float NdotL = saturate(dot(N, light.direction));
                float shadow = smoothstep(0.35, 0.65, light.shadowAttenuation);
                float diffuse = NdotL * shadow;

                // Quantise lighting into crisp bands.
                float t = diffuse * _Bands;
                float band = (floor(t) + smoothstep(1.0 - _BandSmooth, 1.0, frac(t))) / _Bands;
                band = saturate(band);

                half3 color = lerp(_ShadowColor.rgb, _BaseColor.rgb, band) * lerp(1.0, light.color, band);

                // Hard-edged specular blob.
                float3 H = normalize(light.direction + V);
                float NdotH = saturate(dot(N, H));
                float spec = smoothstep(1.0 - _SpecSize * 0.15 - 0.005, 1.0 - _SpecSize * 0.15, NdotH) * shadow;
                color += _SpecColor.rgb * spec;

                // Rim light only on the lit side for that graphic, "drawn" look.
                float rim = 1.0 - saturate(dot(N, V));
                float rimMask = smoothstep(1.0 - _RimSize, 1.0 - _RimSize + 0.02, rim) * smoothstep(0.0, 0.3, NdotL);
                color += _RimColor.rgb * rimMask;

                color = MixFog(color, i.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        // Inverted hull outline: push back faces out along the normal in clip space
        // so the line keeps a constant pixel width at any distance.
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float fogFactor : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float4 positionCS = TransformObjectToHClip(v.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
                float2 normalCS = mul((float3x3)UNITY_MATRIX_VP, normalWS).xy;
                float len = max(length(normalCS), 1e-4);
                normalCS /= len;
                normalCS.x *= _ScreenParams.y / _ScreenParams.x;
                positionCS.xy += normalCS * _OutlineWidth * 0.006 * positionCS.w;
                o.positionCS = positionCS;
                o.fogFactor = ComputeFogFactor(positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                return half4(MixFog(_OutlineColor.rgb, i.fogFactor), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ShowcaseShadow.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = ShowcaseShadowPositionCS(TransformObjectToWorld(v.positionOS.xyz), TransformObjectToWorldNormal(v.normalOS));
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
