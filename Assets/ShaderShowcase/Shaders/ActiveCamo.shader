// Active camouflage / invisibility cloak. Where cloaked, the surface re-reads the
// opaque texture behind it, bent by the view-space normal plus a crawling hex-cell
// ripple, with a faint fresnel shimmer on the silhouette. A reveal front sweeps up
// and down the body: below it the suit is solid (dark armour with glowing seams),
// above it is cloaked, and the front itself is a bright scan band with glitchy noise.
// Technique family: stealth suits, cloaking devices and invisible enemies in shooters.
Shader "ShaderShowcase/ActiveCamo"
{
    Properties
    {
        _SuitColor ("Suit Color", Color) = (0.12, 0.13, 0.15, 1)
        [HDR] _SeamColor ("Seam Glow", Color) = (0.2, 1.6, 1.2, 1)
        [HDR] _EdgeColor ("Reveal Edge", Color) = (0.6, 2.5, 2.0, 1)
        _Distortion ("Distortion", Range(0, 0.1)) = 0.014
        _HexScale ("Hex Ripple Scale", Float) = 7
        _CycleSpeed ("Cloak Cycle Speed", Float) = 0.45
        _BaseY ("Bottom (world Y)", Float) = 0
        _Height ("Height Range", Float) = 2
        _Progress ("Reveal Override (-1 = animate)", Float) = -1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "CamoForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One Zero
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
                half4 _SuitColor;
                half4 _SeamColor;
                half4 _EdgeColor;
                float _Distortion;
                float _HexScale;
                float _CycleSpeed;
                float _BaseY;
                float _Height;
                float _Progress;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionOS = v.positionOS.xyz;
                o.screenPos = ComputeScreenPos(pos.positionCS);
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            // Distance to the nearest hex-cell edge (0 at the edge).
            float HexEdge(float2 p)
            {
                const float2 s = float2(1.0, 1.7320508);
                float2 a = fmod(abs(p), s) - s * 0.5;
                float2 b = fmod(abs(p - s * 0.5), s) - s * 0.5;
                float2 g = dot(a, a) < dot(b, b) ? a : b;
                g = abs(g);
                return 0.5 - max(dot(g, s * 0.5), g.x);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float NdotV = saturate(dot(N, V));
                float t = _Time.y;

                // Reveal front sweeping up and down; > 0 means cloaked.
                float progress = _Progress >= 0.0 ? _Progress : 0.5 + 0.62 * sin(t * _CycleSpeed);
                float h = (i.positionWS.y - _BaseY) / _Height;
                float glitch = (ValueNoise2D(float2(i.positionWS.y * 40.0, floor(t * 12.0))) - 0.5) * 0.06;
                float field = h - (1.0 - progress) + glitch;
                float cloak = smoothstep(-0.01, 0.01, field);
                float edge = exp(-abs(field) * 60.0);

                // Cloaked: refract what's behind with a crawling hex ripple.
                float2 screenUV = i.screenPos.xy / i.screenPos.w;
                float hex = HexEdge(i.positionWS.xy * _HexScale + i.positionWS.zy * _HexScale * 0.5);
                float ripple = sin(hex * 12.0 - t * 3.0) * 0.5 + 0.5;
                float3 nVS = TransformWorldToViewDir(N);
                float2 offset = (nVS.xy * (0.3 + (1.0 - NdotV)) + (ripple - 0.5) * 0.15) * _Distortion;
                half3 behind;
                behind.r = SampleSceneColor(screenUV + offset * 1.04).r;
                behind.g = SampleSceneColor(screenUV + offset).g;
                behind.b = SampleSceneColor(screenUV + offset * 0.96).b;
                float rim = pow(1.0 - NdotV, 4.0);
                float hexLine = 1.0 - smoothstep(0.0, 0.03, hex);
                half3 cloaked = behind * (1.0 + rim * 0.35) + _EdgeColor.rgb * (rim * 0.12 + hexLine * 0.04) * ripple;

                // Visible: dark armour, glowing seams along hex edges, simple lighting.
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float3 H = normalize(light.direction + V);
                float NdotL = saturate(dot(N, light.direction));
                half3 suit = _SuitColor.rgb * (NdotL * light.color * light.shadowAttenuation + SampleSH(N) + 0.05);
                suit += pow(saturate(dot(N, H)), 60.0) * light.color * light.shadowAttenuation * 0.6;
                float seam = 1.0 - smoothstep(0.0, 0.025, hex);
                suit += _SeamColor.rgb * seam * (0.6 + 0.4 * sin(t * 3.0 + i.positionWS.y * 8.0));

                half3 color = lerp(suit, cloaked, cloak);
                color += _EdgeColor.rgb * edge * (0.7 + 0.6 * seam);
                color = MixFog(color, i.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
