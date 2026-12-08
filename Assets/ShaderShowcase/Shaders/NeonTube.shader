// Neon sign tubes. Each tube is a glass pipe whose gas glows: a white-hot core where
// you look straight through the tube, saturated colour toward the edges, plus a mains
// hum. Every letter hashes its own position for a unique flicker, and "broken" letters
// stutter in bursts and drop to dead grey glass. Bloom turns the HDR output into glow.
// Technique family: cyberpunk streets, diners, arcades and night-club signage.
Shader "ShaderShowcase/NeonTube"
{
    Properties
    {
        [HDR] _Color ("Gas Color", Color) = (3.5, 0.4, 1.8, 1)
        _Broken ("Broken (stutters)", Range(0, 1)) = 0
        _Intensity ("Intensity", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "NeonForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Broken;
                float _Intensity;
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

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float NdotV = saturate(dot(N, V));
                float seed = Hash31(floor(unity_ObjectToWorld._m03_m13_m23 * 10.0));

                // Mains hum + per-letter shimmer.
                float on = 0.93 + 0.07 * sin(t * 120.0 + seed * 6.28) + 0.05 * (ValueNoise2D(float2(t * 3.0, seed * 50.0)) - 0.5);
                // Broken letters stutter in bursts, sometimes going dark.
                float burst = step(0.62, ValueNoise2D(float2(t * 0.9, seed * 37.0)));
                float strobe = step(0.45, Hash11(floor(t * 18.0) + seed * 100.0));
                float lit = lerp(1.0, lerp(1.0, strobe, burst), _Broken) * on;

                half3 core = lerp(_Color.rgb, max(_Color.rgb, (half3)dot(_Color.rgb, 0.333)), pow(NdotV, 4.0) * 0.45);
                half3 gas = core * (0.5 + 0.5 * pow(NdotV, 1.5)) * _Intensity * lit;

                // Dead glass: dim, with a sky reflection on the rim.
                Light light = GetMainLight();
                half3 glass = (half3)0.04 + GlossyEnvironmentReflection(reflect(-V, N), 0.15, 1.0) * pow(1.0 - NdotV, 3.0) * 0.6
                            + pow(saturate(dot(N, normalize(light.direction + V))), 80.0) * light.color * 0.4;
                half3 color = max(gas, glass);
                return half4(MixFog(color, i.fogFactor), 1);
            }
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
