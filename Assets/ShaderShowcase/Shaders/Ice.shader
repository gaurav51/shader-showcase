// Refractive ice: screen-space refraction with chromatic dispersion (R, G and B are
// bent by different amounts), parallax interior cracks at several fake depths,
// frosted edges, fresnel rim and sharp specular.
// Technique family: frozen biomes, ice spells, crystal caves.
// Needs URP Opaque Texture (enabled in this project).
Shader "ShaderShowcase/Ice"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.75, 0.95, 1.1, 1)
        _DeepTint ("Deep Tint", Color) = (0.1, 0.35, 0.65, 1)
        _Refraction ("Refraction Strength", Range(0, 0.2)) = 0.06
        _Dispersion ("Chromatic Dispersion", Range(0, 0.05)) = 0.012
        _CrackScale ("Crack Scale", Float) = 1.6
        _CrackDepth ("Crack Parallax Depth", Range(0, 1)) = 0.25
        [HDR] _CrackColor ("Crack Color", Color) = (1.4, 2.0, 2.6, 1)
        _FrostScale ("Frost Scale", Float) = 9
        _FrostAmount ("Frost Amount", Range(0, 1)) = 0.45
        [HDR] _RimColor ("Rim Color", Color) = (0.8, 1.4, 2.2, 1)
        _FresnelPower ("Fresnel Power", Range(0.5, 8)) = 3
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Ice"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half4 _DeepTint;
                float _Refraction;
                float _Dispersion;
                float _CrackScale;
                float _CrackDepth;
                half4 _CrackColor;
                float _FrostScale;
                float _FrostAmount;
                half4 _RimColor;
                float _FresnelPower;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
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

            float Cracks(float3 p)
            {
                float2 vor = Voronoi3D(p * _CrackScale, 0.0);
                return 1.0 - smoothstep(0.0, 0.05, vor.y - vor.x);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float NdotV = saturate(dot(N, V));
                float frost = Fbm3D(i.positionOS * _FrostScale);

                // Refraction with per-channel dispersion.
                float2 screenUV = i.positionCS.xy / _ScaledScreenParams.xy;
                float3 nVS = TransformWorldToViewDir(N);
                float2 dir = nVS.xy * (_Refraction * (0.6 + frost));
                half3 refr;
                refr.r = SampleSceneColor(screenUV - dir * (1.0 - _Dispersion * 30.0)).r;
                refr.g = SampleSceneColor(screenUV - dir).g;
                refr.b = SampleSceneColor(screenUV - dir * (1.0 + _Dispersion * 30.0)).b;

                half3 tint = lerp(_DeepTint.rgb, _Tint.rgb, saturate(NdotV * 1.3));
                half3 color = refr * tint;

                // Interior cracks seen at three parallax depths.
                float3 viewOS = normalize(TransformWorldToObjectDir(-V));
                float crack = 0.0;
                [unroll] for (int k = 0; k < 3; k++)
                {
                    float3 p = i.positionOS + viewOS * _CrackDepth * (k + 1) / 3.0;
                    crack += Cracks(p + k * 1.7) * (1.0 - k * 0.28);
                }
                color += _CrackColor.rgb * crack * 0.22;

                // Frosted, milky edges.
                float fresnel = pow(1.0 - NdotV, _FresnelPower);
                float frostMask = saturate(fresnel * 1.5 + frost - 0.6) * _FrostAmount;
                color = lerp(color, half3(0.85, 0.93, 1.0) * (SampleSH(N) + 0.4), frostMask);
                color += _RimColor.rgb * fresnel * 0.6;

                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float3 H = normalize(light.direction + V);
                color += light.color * pow(saturate(dot(N, H)), 256.0) * 4.0 * light.shadowAttenuation;

                color = MixFog(color, i.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
