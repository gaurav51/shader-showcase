// Heat haze: a camera-facing quad that re-samples the opaque texture with a rising,
// wobbling offset. The offset comes from the gradient of scrolling noise, so the
// background bends like air over something very hot. It fades to zero offset at
// the quad edges, which makes the quad itself invisible; only the shimmer shows.
// Technique family: heat over lava, desert roads, jet exhaust and explosions.
Shader "ShaderShowcase/HeatHaze"
{
    Properties
    {
        _Strength ("Distortion Strength", Range(0, 0.05)) = 0.018
        _Scale ("Noise Scale", Float) = 4
        _Speed ("Rise Speed", Float) = 1.2
        _Tint ("Heat Tint", Color) = (1.0, 0.85, 0.75, 1)
        _TintAmount ("Tint Amount (bottom)", Range(0, 1)) = 0.25
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "HazeForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One Zero
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Strength;
                float _Scale;
                float _Speed;
                half4 _Tint;
                float _TintAmount;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 screenPos : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.screenPos = ComputeScreenPos(o.positionCS);
                return o;
            }

            float HazeNoise(float2 p, float t)
            {
                return ValueNoise2D(p - float2(0, t)) * 0.6 + ValueNoise2D(p * 2.1 - float2(t * 0.3, t * 1.7)) * 0.4;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 screenUV = i.screenPos.xy / i.screenPos.w;
                float t = _Time.y * _Speed;
                float2 p = i.uv * _Scale * float2(1.0, 1.4);

                // Gradient of the noise gives a swirling offset.
                float e = 0.05;
                float n0 = HazeNoise(p, t);
                float2 grad = float2(HazeNoise(p + float2(e, 0), t) - n0, HazeNoise(p + float2(0, e), t) - n0) / e;

                // Strongest low and in the middle; zero at every edge.
                float mask = smoothstep(0.0, 0.25, i.uv.x) * smoothstep(1.0, 0.75, i.uv.x);
                mask *= smoothstep(0.0, 0.12, i.uv.y) * smoothstep(1.0, 0.45, i.uv.y);

                float2 offset = grad * _Strength * mask;
                half3 color = SampleSceneColor(screenUV + offset);
                color *= lerp(half3(1, 1, 1), _Tint.rgb, _TintAmount * mask * (1.0 - i.uv.y));
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
