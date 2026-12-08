// Plasma orb for a sphere mesh.
// Domain-warped 3D noise drifts through the ball; ridged noise on top draws thin crackling
// filaments. The centre (facing the camera) shows a white-hot core, the silhouette a
// fresnel corona, and everything pulses with a slow heartbeat. Additive, so a second,
// slightly larger sphere with only the rim term makes a soft outer atmosphere.
// Technique family: power cores, magic orbs, energy projectiles and boss weak points.
Shader "VfxShowcase/PlasmaOrb"
{
    Properties
    {
        [HDR] _CoreColor ("Core Colour", Color) = (3, 2.4, 4, 1)
        [HDR] _PlasmaColor ("Plasma Colour", Color) = (0.6, 0.25, 2.2, 1)
        [HDR] _FilamentColor ("Filament Colour", Color) = (1.2, 1.6, 4, 1)
        [HDR] _RimColor ("Rim Colour", Color) = (0.4, 0.7, 3, 1)
        _NoiseScale ("Noise Scale", Float) = 2.4
        _FlowSpeed ("Flow Speed", Float) = 0.5
        _FilamentSharpness ("Filament Sharpness", Float) = 18
        _RimPower ("Rim Power", Float) = 2.5
        _CorePower ("Core Power", Float) = 3
        _PulseSpeed ("Pulse Speed", Float) = 1.3
        _ShellOnly ("Shell Only (outer atmosphere)", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "OrbForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VfxCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _PlasmaColor;
                half4 _FilamentColor;
                half4 _RimColor;
                float _NoiseScale;
                float _FlowSpeed;
                float _FilamentSharpness;
                float _RimPower;
                float _CorePower;
                float _PulseSpeed;
                float _ShellOnly;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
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

            half4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float ndv = saturate(dot(N, V));
                float t = _Time.y * _FlowSpeed;

                float rim = pow(1.0 - ndv, _RimPower);
                float pulse = 0.85 + 0.15 * sin(_Time.y * _PulseSpeed * 6.2831) + 0.1 * pow(saturate(sin(_Time.y * _PulseSpeed * 3.14159)), 16.0);

                // Fake depth: sample the noise deeper inside the ball toward the centre of the disc.
                float3 dir = normalize(i.positionOS);
                float3 inner = dir * lerp(0.35, 1.0, 1.0 - ndv);
                float3 q = inner * _NoiseScale;
                float3 warp = float3(Fbm3D(q + float3(0, t, 0)), Fbm3D(q + float3(5.2, -t, 1.3)), Fbm3D(q + float3(-t, 2.8, 7.1))) - 0.5;
                float plasma = Fbm3D(q * 1.3 + warp * 2.2 + t * 0.7);
                float fil = Ridged3D(q * 1.8 + warp * 3.0 - t, _FilamentSharpness);
                fil += Ridged3D(q * 3.1 - warp * 2.0 + t * 1.3, _FilamentSharpness * 1.5) * 0.6;

                float core = pow(ndv, _CorePower);
                float3 col = _PlasmaColor.rgb * smoothstep(0.3, 0.8, plasma) * (0.4 + core)
                           + _FilamentColor.rgb * fil * (0.6 + rim)
                           + _CoreColor.rgb * core * core * (0.6 + plasma)
                           + _RimColor.rgb * rim * 1.4;
                float3 shell = _RimColor.rgb * pow(rim, 1.5) * (0.6 + plasma * 0.8);
                col = lerp(col, shell, _ShellOnly) * pulse;

                col = MixFogColor(col, float3(0, 0, 0), i.fogFactor);
                return half4(col, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
