// Liquid in a container: a world-space fill plane clips the mesh, the plane tilts
// with _WobbleX/_WobbleZ (driven by ShowcaseLiquidWobble from the flask's motion),
// back faces become the liquid's top surface, with a foam band, rising bubbles
// and an emissive glow.
// Technique family: potions, health/mana flasks, fuel gauges, lab props.
Shader "ShaderShowcase/WobblyLiquid"
{
    Properties
    {
        [HDR] _LiquidColor ("Liquid Color", Color) = (0.2, 1.6, 0.6, 1)
        [HDR] _SurfaceColor ("Surface Color", Color) = (0.7, 2.4, 1.0, 1)
        _FoamColor ("Foam Color", Color) = (0.85, 1, 0.9, 1)
        _Fill ("Fill (world offset from centre)", Range(-0.5, 0.5)) = 0.05
        _FoamWidth ("Foam Width", Range(0, 0.1)) = 0.025
        _WobbleX ("Wobble X", Range(-1, 1)) = 0
        _WobbleZ ("Wobble Z", Range(-1, 1)) = 0
        _BubbleDensity ("Bubble Density", Float) = 14
        _RimPower ("Rim Power", Range(0.5, 8)) = 2.5
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" "DisableBatching" = "True" }

        Pass
        {
            Name "Liquid"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _LiquidColor;
                half4 _SurfaceColor;
                half4 _FoamColor;
                float _Fill;
                float _FoamWidth;
                float _WobbleX;
                float _WobbleZ;
                float _BubbleDensity;
                float _RimPower;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float surfaceDist : TEXCOORD2;
                float fogFactor : TEXCOORD3;
                float3 rel : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                // World-space offset from the object's centre, so the surface stays level
                // as the container rotates; wobble tilts the plane.
                float3 centre = TransformObjectToWorld(float3(0, 0, 0));
                float3 rel = pos.positionWS - centre;
                float wave = sin(_Time.y * 6.0 + rel.x * 8.0) * 0.004;
                o.rel = rel;
                o.surfaceDist = rel.y + rel.x * _WobbleX + rel.z * _WobbleZ + wave - _Fill;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 frag(Varyings i, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                clip(-i.surfaceDist);

                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light light = GetMainLight();

                if (!isFrontFace)
                {
                    // Back faces seen through the cut = the liquid's top surface.
                    half3 top = _SurfaceColor.rgb * (0.7 + 0.3 * saturate(dot(float3(0, 1, 0), light.direction)));
                    return half4(MixFog(top, i.fogFactor), 1);
                }

                float rim = pow(1.0 - saturate(dot(N, V)), _RimPower);
                half3 color = _LiquidColor.rgb * (0.45 + 0.55 * saturate(dot(N, light.direction))) + _SurfaceColor.rgb * rim * 0.6;

                // Rising bubbles: columns of cells scrolling upward.
                float2 bp = float2(atan2(i.rel.z, i.rel.x) * 0.5, i.rel.y * 2.0) * _BubbleDensity;
                bp.y -= _Time.y * 6.0;
                float2 id = floor(bp);
                float2 f = frac(bp) - 0.5;
                float bubble = step(0.8, Hash21(id)) * (1.0 - smoothstep(0.18, 0.28, length(f)));
                color += _FoamColor.rgb * bubble * 0.5;

                // Foam ring just under the surface.
                float foam = 1.0 - smoothstep(0.0, _FoamWidth, -i.surfaceDist);
                color = lerp(color, _FoamColor.rgb * 1.5, foam);

                return half4(MixFog(color, i.fogFactor), 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
