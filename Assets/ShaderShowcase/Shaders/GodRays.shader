// Volumetric-looking light shafts on simple cone meshes. Brightness fades toward
// the silhouette (|N.V|) so the cone edges dissolve, fades along the shaft, and
// fades softly where the shaft meets geometry using the depth texture. Slow noise
// streaks and drifting dust motes sparkle inside. Additive and double-sided.
// Technique family: cathedral light, heavenly beams, forest shafts in adventure games.
Shader "ShaderShowcase/GodRays"
{
    Properties
    {
        [HDR] _Color ("Shaft Color", Color) = (1.6, 1.35, 0.85, 1)
        _Intensity ("Intensity", Range(0, 2)) = 0.22
        _EdgeSoftness ("Edge Softness", Range(0.5, 6)) = 3
        _SoftDepth ("Soft Intersection (m)", Float) = 0.8
        _StreakScale ("Streak Scale", Float) = 6
        _DustDensity ("Dust Motes per metre", Float) = 9
        [HDR] _DustColor ("Dust Color", Color) = (4, 3.4, 2.2, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "GodRaysForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Intensity;
                float _EdgeSoftness;
                float _SoftDepth;
                float _StreakScale;
                float _DustDensity;
                half4 _DustColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
                float eyeDepth : TEXCOORD4;
                float fogFactor : TEXCOORD5;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.screenPos = ComputeScreenPos(pos.positionCS);
                o.eyeDepth = -pos.positionVS.z;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float t = _Time.y;

                // Soft cone edges: bright where we look through the most "volume".
                float facing = pow(abs(dot(N, V)), _EdgeSoftness);

                // uv.y: 0 at the wide bottom, 1 at the narrow top. Bright high, fading low.
                float along = smoothstep(0.0, 0.4, i.uv.y) * smoothstep(1.0, 0.6, i.uv.y);

                // Slow streaks around the cone.
                float streak = Fbm2D(float2(i.uv.x * _StreakScale, i.uv.y * 0.6 + t * 0.05));
                streak = 0.55 + 0.9 * streak * streak;

                // Soft intersection with the ground.
                float2 screenUV = i.screenPos.xy / i.screenPos.w;
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float soft = saturate((sceneDepth - i.eyeDepth) / _SoftDepth);

                half3 color = _Color.rgb * facing * along * streak * soft * _Intensity;

                // Dust motes drifting slowly through the beam.
                float3 dp = i.positionWS * _DustDensity + float3(0, -t * 0.6, t * 0.2);
                float3 cell = floor(dp);
                float3 f = frac(dp) - 0.5;
                float3 jitter = Hash33(cell) - 0.5;
                float mote = smoothstep(0.12, 0.0, length(f - jitter * 0.6)) * step(0.85, Hash31(cell + 3.7));
                mote *= 0.6 + 0.4 * sin(t * 3.0 + Hash31(cell) * 30.0);
                color += _DustColor.rgb * mote * along * soft * facing * 0.6;

                color = MixFogColor(color, half3(0, 0, 0), i.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
