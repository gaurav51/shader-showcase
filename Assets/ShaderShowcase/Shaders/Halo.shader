// Angelic halo on a torus: HDR gold-white glow that is hottest along the ring's
// core (facing the viewer) and softer at the edges, with bands of light flowing
// around the ring and tiny twinkling sparkles. Unlit, so bloom provides the aura.
// Technique family: holy characters, blessed items and divine buffs.
Shader "ShaderShowcase/Halo"
{
    Properties
    {
        [HDR] _CoreColor ("Core Color", Color) = (4.0, 3.6, 2.6, 1)
        [HDR] _EdgeColor ("Edge Color", Color) = (2.4, 1.5, 0.5, 1)
        _FlowSpeed ("Flow Speed", Float) = 0.5
        _Bands ("Flow Bands", Float) = 6
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "HaloForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _EdgeColor;
                float _FlowSpeed;
                float _Bands;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionOS = v.positionOS.xyz;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float facing = saturate(dot(N, V));

                // Angle around the ring (torus built in the XY plane).
                float ang = atan2(i.positionOS.y, i.positionOS.x) / 6.2831853;
                float flow = 0.5 + 0.5 * sin((ang * _Bands - _Time.y * _FlowSpeed) * 6.2831853);
                flow = pow(flow, 3.0);

                half3 color = lerp(_EdgeColor.rgb, _CoreColor.rgb, pow(facing, 1.5));
                color *= 0.75 + 0.6 * flow;

                // Twinkles.
                float cell = floor(ang * 80.0);
                float tw = step(0.8, Hash11(cell)) * pow(0.5 + 0.5 * sin(_Time.y * 5.0 + Hash11(cell + 3.0) * 40.0), 12.0);
                color += _CoreColor.rgb * tw * 0.8;

                color = MixFog(color, i.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
