// Molten planet: Voronoi crust plates that are lit normally, with glowing lava
// flowing through the cracks (domain-warped noise), plus vertex displacement
// that raises the plates above the magma.
// Technique family: volcanic levels, fire dungeons, boss arenas.
Shader "ShaderShowcase/Lava"
{
    Properties
    {
        _CrustColor ("Crust Color", Color) = (0.12, 0.08, 0.07, 1)
        [HDR] _LavaColor ("Lava Hot Color", Color) = (6, 2.4, 0.3, 1)
        [HDR] _LavaColor2 ("Lava Cool Color", Color) = (1.6, 0.15, 0.02, 1)
        _CellScale ("Plate Scale", Float) = 3.2
        _CrackWidth ("Crack Width", Range(0.01, 0.5)) = 0.14
        _FlowSpeed ("Flow Speed", Float) = 0.35
        _Displacement ("Plate Height", Range(0, 0.2)) = 0.05
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "ShowcaseNoise.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _CrustColor;
            half4 _LavaColor;
            half4 _LavaColor2;
            float _CellScale;
            float _CrackWidth;
            float _FlowSpeed;
            float _Displacement;
        CBUFFER_END

        // 0 = in a crack (lava), 1 = on a plate (crust).
        float PlateMask(float3 p)
        {
            float2 v = Voronoi3D(p * _CellScale, _Time.y * 0.15);
            return smoothstep(0.0, _CrackWidth, v.y - v.x);
        }
        ENDHLSL

        Pass
        {
            Name "LavaForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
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
                float3 p = v.positionOS.xyz;
                p += v.normalOS * PlateMask(p) * _Displacement;
                VertexPositionInputs pos = GetVertexPositionInputs(p);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.positionOS = v.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 p = i.positionOS;
                float plate = PlateMask(p);

                // Domain-warped flowing magma.
                float t = _Time.y * _FlowSpeed;
                float3 warp = float3(Fbm3D(p * 2.0 + t), Fbm3D(p * 2.0 - t + 5.2), Fbm3D(p * 2.0 + 9.1));
                float magma = Fbm3D(p * 4.0 + warp * 2.5 - t * 0.5);
                half3 lava = lerp(_LavaColor2.rgb, _LavaColor.rgb, smoothstep(0.35, 0.75, magma));

                // Crust: lit, with heat bleeding near the cracks.
                float3 N = normalize(i.normalWS);
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float NdotL = saturate(dot(N, light.direction)) * light.shadowAttenuation;
                float crustDetail = Fbm3D(p * 14.0);
                half3 crust = _CrustColor.rgb * (0.6 + crustDetail * 0.8);
                crust = crust * (NdotL * light.color + SampleSH(N) * 0.6);
                float heat = 1.0 - smoothstep(0.0, 0.6, plate);
                crust += _LavaColor2.rgb * heat * 0.25;

                // Slow breathing glow.
                float breathe = 0.85 + 0.15 * sin(_Time.y * 1.7 + magma * 6.0);
                half3 color = lerp(lava * breathe, crust, plate);
                color = MixFog(color, i.fogFactor);
                return half4(color, 1);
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
