// Underwater surface with animated caustics: the light pattern focused by a wavy
// water surface. Two layers of animated Voronoi cell edges make the bright web,
// sampled three times with small offsets for a chromatic (RGB-split) fringe.
// The pattern is projected along the sun direction from the water plane, so it
// lands where real light would, and fades with depth and in shadow.
// Technique family: pools, shallow seas and sunken ruins in adventure games.
Shader "ShaderShowcase/CausticsSurface"
{
    Properties
    {
        _ColorA ("Tile / Base Color A", Color) = (0.75, 0.9, 0.95, 1)
        _ColorB ("Tile / Base Color B", Color) = (0.45, 0.75, 0.88, 1)
        _GroutColor ("Grout Color", Color) = (0.85, 0.9, 0.92, 1)
        [Toggle] _Tiles ("Tiled (off = plain stone)", Float) = 1
        _TileScale ("Tiles per metre", Float) = 5
        _WaterLevel ("Water Level (world Y)", Float) = 1.6
        _PoolArea ("Pool Centre XZ + Radius (world)", Vector) = (0, 0, 1000, 0)
        _DepthTint ("Underwater Tint", Color) = (0.35, 0.75, 0.85, 1)
        [HDR] _CausticColor ("Caustic Color", Color) = (1.6, 1.8, 1.7, 1)
        _CausticScale ("Caustic Scale", Float) = 1.7
        _CausticSpeed ("Caustic Speed", Float) = 0.9
        _CausticSharpness ("Caustic Sharpness", Range(1, 12)) = 3
        _Dispersion ("Chromatic Dispersion", Range(0, 0.1)) = 0.025
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "CausticsForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ColorA;
                half4 _ColorB;
                half4 _GroutColor;
                float _Tiles;
                float _TileScale;
                float _WaterLevel;
                float4 _PoolArea;
                half4 _DepthTint;
                half4 _CausticColor;
                float _CausticScale;
                float _CausticSpeed;
                float _CausticSharpness;
                float _Dispersion;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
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

            // One caustic layer: bright where two animated Voronoi cells meet.
            float CausticLayer(float2 uv, float t)
            {
                float2 f = Voronoi3D(float3(uv, 0.0), t).xy;
                return pow(saturate(1.0 - (f.y - f.x) * 7.0), _CausticSharpness);
            }

            float Caustics(float2 uv, float t)
            {
                // Gentle warp so the web wobbles like a moving surface.
                uv += (float2(ValueNoise2D(uv * 0.7 + t * 0.3), ValueNoise2D(uv * 0.7 - t * 0.3 + 5.2)) - 0.5) * 0.6;
                float a = CausticLayer(uv, t * 1.0);
                float b = CausticLayer(uv * 1.37 + 3.1, -t * 0.8 + 2.0);
                return a * 0.9 + b * 0.6 + a * b * 2.0;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float shadow = light.shadowAttenuation;
                float NdotL = saturate(dot(N, light.direction));

                // ---- Albedo: pool tiles (planar mapped by dominant axis) or plain stone.
                half3 albedo;
                if (_Tiles > 0.5)
                {
                    float3 an = abs(N);
                    float2 tuv = an.y > 0.6 ? i.positionWS.xz : (an.x > an.z ? i.positionWS.zy : i.positionWS.xy);
                    tuv *= _TileScale;
                    float2 cell = floor(tuv);
                    float2 f = abs(frac(tuv) - 0.5);
                    float edge = max(f.x, f.y);
                    float grout = smoothstep(0.43, 0.47, edge);
                    half3 tile = lerp(_ColorA.rgb, _ColorB.rgb, step(0.62, Hash21(cell)));
                    tile *= 0.92 + 0.08 * Hash21(cell + 4.0);
                    albedo = lerp(tile, _GroutColor.rgb, grout);
                }
                else
                {
                    albedo = lerp(_ColorA.rgb, _ColorB.rgb, Fbm3D(i.positionWS * 6.0));
                }

                half3 color = albedo * (NdotL * shadow * light.color + SampleSH(N));

                // ---- Underwater: tint by depth and add projected caustics.
                float depthBelow = _WaterLevel - i.positionWS.y;
                float under = saturate(depthBelow * 25.0);
                // Only inside the pool (keeps the outside of the basin wall dry).
                under *= step(length(i.positionWS.xz - _PoolArea.xy), _PoolArea.z);
                float3 L = light.direction;
                // Walk from this point up to the water plane along the light ray.
                float2 cuv = (i.positionWS.xz + L.xz / max(L.y, 0.25) * max(depthBelow, 0.0)) * _CausticScale;
                float t = _Time.y * _CausticSpeed;
                float2 d = normalize(L.xz + 1e-4) * _Dispersion * _CausticScale;
                float3 caustic = float3(Caustics(cuv - d, t), Caustics(cuv, t), Caustics(cuv + d, t));

                // Caustics are strongest on surfaces facing the light, fade with depth, and vanish in shadow.
                float facing = saturate(dot(N, L) * 0.8 + 0.2);
                float fade = exp(-max(depthBelow, 0.0) * 0.6);
                half3 underColor = color * lerp(half3(1, 1, 1), _DepthTint.rgb, saturate(depthBelow * 1.5 + 0.35));
                underColor += caustic * _CausticColor.rgb * light.color * facing * fade * lerp(0.15, 1.0, shadow);
                color = lerp(color, underColor, under);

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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
