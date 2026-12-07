// Wireframe "build-up" hologram: barycentric coordinates (baked into vertex
// colour) give anti-aliased glowing triangle edges; a scan plane sweeps up the
// object - above it only the energy wireframe exists, at the plane a hot
// construction line, below it the finished solid hull. Energy pulses race
// along the wires.
// Technique family: strategy-game building placement, sci-fi fabrication, tron worlds.
// Mesh contract: unshared triangles, vertex colour rgb = barycentric (1,0,0)/(0,1,0)/(0,0,1).
Shader "ShaderShowcase/WireframeBuild"
{
    Properties
    {
        [HDR] _WireColor ("Wire Color", Color) = (0.2, 1.6, 3.0, 1)
        [HDR] _ScanColor ("Scan Line Color", Color) = (3.0, 2.0, 0.6, 1)
        _HullColor ("Hull Color", Color) = (0.12, 0.14, 0.2, 1)
        _WireWidth ("Wire Width (pixels)", Range(0.5, 4)) = 1.4
        _BuildPeriod ("Build Cycle (s)", Float) = 6
        _MinY ("Object Min Y", Float) = -0.75
        _MaxY ("Object Max Y", Float) = 0.75
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Wireframe"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _WireColor;
                half4 _ScanColor;
                half4 _HullColor;
                float _WireWidth;
                float _BuildPeriod;
                float _MinY;
                float _MaxY;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 bary : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.positionOS = v.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.bary = v.color.rgb;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 frag(Varyings i, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                // Anti-aliased wire: distance to nearest edge in screen pixels.
                float3 d = fwidth(i.bary);
                float3 a = smoothstep(float3(0, 0, 0), d * _WireWidth, i.bary);
                float wire = 1.0 - min(a.x, min(a.y, a.z));

                // Build cycle: scan plane rises, holds, then resets.
                float cycle = frac(_Time.y / _BuildPeriod);
                float build = saturate(cycle * 1.3);
                float scanY = lerp(_MinY - 0.05, _MaxY + 0.05, build);
                float above = i.positionOS.y - scanY;
                bool built = above < 0.0;

                // Above the plane only the wires exist.
                clip(built ? 1.0 : wire - 0.05);

                float scanBand = exp(-pow(above * 30.0, 2.0));
                float pulse = pow(frac(i.positionOS.y * 1.5 + length(i.positionOS.xz) - _Time.y * 0.8), 8.0);

                half3 color;
                if (built)
                {
                    float3 N = normalize(i.normalWS) * (isFrontFace ? 1.0 : -1.0);
                    float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                    Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                    float3 H = normalize(light.direction + V);
                    float NdotL = saturate(dot(N, light.direction)) * light.shadowAttenuation;
                    color = _HullColor.rgb * (NdotL * light.color + SampleSH(N));
                    color += light.color * pow(saturate(dot(N, H)), 80.0) * 0.8 * light.shadowAttenuation;
                    color += _WireColor.rgb * wire * (0.12 + pulse * 0.6);
                    color += _WireColor.rgb * pow(1.0 - saturate(dot(N, V)), 4.0) * 0.4;
                }
                else
                {
                    float fade = saturate(1.0 - above * 1.2);
                    color = _WireColor.rgb * wire * (0.5 + pulse * 1.5) * (0.35 + fade * 0.65);
                }
                color += _ScanColor.rgb * scanBand * (0.4 + wire * 2.0);

                color = MixFog(color, i.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
