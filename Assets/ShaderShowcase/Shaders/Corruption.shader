// Spreading corruption over clean marble. A front driven by height + noise creeps up
// and recedes over time; behind it the surface turns to dark, glossy, swollen flesh
// (vertex bulge) laced with glowing Voronoi veins that pulse like a heartbeat, and a
// burning rim marks the advancing edge. Ahead of it is veined white marble.
// Shadow and depth passes use the same bulge.
// Technique family: blight, corruption and infection spreading in dark-fantasy games.
Shader "ShaderShowcase/Corruption"
{
    Properties
    {
        _MarbleColor ("Marble Color", Color) = (0.92, 0.9, 0.88, 1)
        _MarbleVein ("Marble Vein Color", Color) = (0.45, 0.45, 0.5, 1)
        _FleshColor ("Corrupted Color", Color) = (0.08, 0.02, 0.06, 1)
        [HDR] _VeinColor ("Vein Glow", Color) = (3.0, 0.25, 0.6, 1)
        [HDR] _EdgeColor ("Front Edge Glow", Color) = (4.0, 0.7, 0.2, 1)
        _BaseY ("Bottom (world Y)", Float) = 0
        _Height ("Height Range", Float) = 3
        _CycleSpeed ("Spread Speed", Float) = 0.3
        _Bulge ("Bulge", Range(0, 0.1)) = 0.035
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "ShowcaseNoise.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _MarbleColor;
            half4 _MarbleVein;
            half4 _FleshColor;
            half4 _VeinColor;
            half4 _EdgeColor;
            float _BaseY;
            float _Height;
            float _CycleSpeed;
            float _Bulge;
        CBUFFER_END

        // > 0 inside the corruption, < 0 ahead of it. Units: roughly metres.
        float CorruptionField(float3 positionWS)
        {
            float progress = 0.15 + 0.75 * (0.5 + 0.5 * sin(_Time.y * _CycleSpeed - 1.2));
            float h = (positionWS.y - _BaseY) / max(_Height, 1e-3);
            float n = Fbm3D(positionWS * 2.2) - 0.5;
            return (progress - h) * 2.0 + n * 0.9;
        }

        float3 Bulge(float3 positionWS, float3 normalWS)
        {
            float c = saturate(CorruptionField(positionWS) * 3.0);
            float lumps = ValueNoise3D(positionWS * 7.0 + _Time.y * 0.3);
            float beat = 1.0 + 0.3 * pow(0.5 + 0.5 * sin(_Time.y * 3.0), 8.0);
            return positionWS + normalWS * c * lumps * _Bulge * beat;
        }
        ENDHLSL

        Pass
        {
            Name "CorruptionForward"
            Tags { "LightMode" = "UniversalForward" }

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
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 restWS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                o.restWS = p;
                o.positionWS = Bulge(p, n);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = n;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float shadow = light.shadowAttenuation;
                float3 H = normalize(light.direction + V);

                float field = CorruptionField(i.restWS);
                float corrupt = smoothstep(-0.02, 0.06, field);
                float edge = exp(-abs(field) * 18.0) * (1.0 - smoothstep(0.0, 0.3, field));

                // Marble: warped sine veins.
                float3 mp = i.restWS * 1.6;
                float veinPhase = dot(mp, float3(0.6, 0.8, 0.3)) * 3.0 + Fbm3D(mp * 1.5) * 7.0;
                float marbleVein = pow(1.0 - abs(sin(veinPhase)), 10.0);
                half3 marble = lerp(_MarbleColor.rgb, _MarbleVein.rgb, marbleVein * 0.7);
                float NdotL = saturate(dot(N, light.direction));
                half3 marbleLit = marble * (NdotL * shadow * light.color + SampleSH(N)) + pow(saturate(dot(N, H)), 80.0) * 0.4 * shadow * light.color;

                // Corrupted flesh: dark and glossy, veins pulse outward from the front.
                float2 vor = Voronoi3D(i.restWS * 4.0, _Time.y * 0.4).xy;
                float veins = 1.0 - smoothstep(0.0, 0.09, vor.y - vor.x);
                float beat = pow(0.5 + 0.5 * sin(_Time.y * 3.0 - field * 6.0), 4.0);
                half3 flesh = _FleshColor.rgb * (NdotL * shadow * light.color + SampleSH(N) * 0.6);
                flesh += pow(saturate(dot(N, H)), 40.0) * 0.6 * shadow * light.color;      // wet sheen
                flesh += pow(1.0 - saturate(dot(N, V)), 3.0) * _VeinColor.rgb * 0.08;      // sickly rim
                flesh += _VeinColor.rgb * veins * (0.35 + 0.9 * beat);

                half3 color = lerp(marbleLit, flesh, corrupt);
                color += _EdgeColor.rgb * edge;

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
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = ShowcaseShadowPositionCS(Bulge(TransformObjectToWorld(v.positionOS.xyz), n), n);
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
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformWorldToHClip(Bulge(TransformObjectToWorld(v.positionOS.xyz), TransformObjectToWorldNormal(v.normalOS)));
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
