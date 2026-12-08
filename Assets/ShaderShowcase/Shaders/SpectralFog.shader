// Spectral ground fog. A few stacked discs hug the ground; each scrolls two layers of
// fbm in different directions so banks of mist roll and curl. The depth texture
// softens the fog where it meets tombstones and the ground (no hard intersection
// lines), the disc edge fades out radially, and slow pulses of ghost-light travel
// through it.
// Technique family: graveyards, swamps and moody low-lying mist in horror games.
Shader "ShaderShowcase/SpectralFog"
{
    Properties
    {
        _FogColor ("Fog Color", Color) = (0.55, 0.75, 0.75, 1)
        [HDR] _GlowColor ("Ghost-light Color", Color) = (0.3, 1.2, 0.9, 1)
        _Density ("Density", Range(0, 1)) = 0.55
        _Scale ("Noise Scale", Float) = 0.7
        _Softness ("Soft Intersection (m)", Float) = 0.6
        _Radius ("Disc Radius", Float) = 4.2
        _Layer ("Layer Seed", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+5" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "FogForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _FogColor;
                half4 _GlowColor;
                float _Density;
                float _Scale;
                float _Softness;
                float _Radius;
                float _Layer;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.positionOS = v.positionOS.xyz;
                o.screenPos = ComputeScreenPos(pos.positionCS);
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 p = i.positionWS.xz * _Scale + _Layer * 7.3;
                float n1 = Fbm2D(p + float2(t * 0.12, t * 0.05));
                float n2 = Fbm2D(p * 1.9 + float2(-t * 0.07, t * 0.11) + n1 * 0.8);
                float fog = smoothstep(0.35 - _Density * 0.3, 0.85, n1 * 0.55 + n2 * 0.45);

                // Soft where it meets geometry.
                float2 uv = i.screenPos.xy / i.screenPos.w;
                float sceneEye = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float fragEye = i.screenPos.w;
                float soft = saturate((sceneEye - fragEye) / _Softness);

                // Fade toward the rim of the disc.
                float r = length(i.positionOS.xz) / _Radius;
                float edge = 1.0 - smoothstep(0.65, 1.0, r);

                // Pulses of ghost-light rolling through.
                float pulse = smoothstep(0.6, 1.0, sin(length(i.positionWS.xz - unity_ObjectToWorld._m03_m23) * 2.2 - t * 1.6) * 0.5 + 0.5);
                Light light = GetMainLight();
                half3 col = _FogColor.rgb * (SampleSH(float3(0, 1, 0)) * 1.2 + light.color * 0.15) + _GlowColor.rgb * pulse * fog * 0.35;

                float alpha = fog * soft * edge * (0.35 + _Density * 0.4);
                col = MixFog(col, i.fogFactor);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
