// Additive ribbon for TrailRenderers and particle trails.
// u runs along the trail (0 = head), v across it. A sharp hot core and a soft sheath,
// with value noise scrolling down the length so the ribbon shimmers like plasma.
// Fades at the very head so trails never start with a hard cap.
// Technique family: sword swipes, projectile tails, comet and firework streaks.
Shader "VfxShowcase/EnergyTrail"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1, 1, 1, 1)
        _CorePower ("Core Power", Float) = 6
        _CoreBoost ("Core Boost", Float) = 2.5
        _NoiseScale ("Noise Scale (along)", Float) = 6
        _NoiseScroll ("Noise Scroll", Float) = 4
        _NoiseAmount ("Noise Amount", Range(0, 1)) = 0.5
        _HeadFade ("Head Fade Length", Range(0.001, 0.3)) = 0.03
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "TrailForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../ShaderShowcase/Shaders/ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _CorePower;
                float _CoreBoost;
                float _NoiseScale;
                float _NoiseScroll;
                float _NoiseAmount;
                float _HeadFade;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; float fogFactor : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = v.uv;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float across = saturate(1.0 - abs(i.uv.y * 2.0 - 1.0));
                float core = pow(across, _CorePower);
                float sheath = across * across;
                float n = ValueNoise2D(float2(i.uv.x * _NoiseScale - _Time.y * _NoiseScroll, i.uv.y * 3.0));
                n = lerp(1.0, n * 1.8, _NoiseAmount);
                float head = smoothstep(0.0, _HeadFade, i.uv.x);

                float3 tint = _Color.rgb * i.color.rgb;
                float3 col = (tint * (core * _CoreBoost + sheath * n) + core * core * saturate(tint)) * head * i.color.a;
                col = MixFogColor(col, float3(0, 0, 0), i.fogFactor);
                return half4(col, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
