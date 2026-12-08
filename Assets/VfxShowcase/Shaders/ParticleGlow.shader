// Additive glow sprite for sparks, embers, motes and stars - no textures.
// A tight gaussian core with a white-hot centre plus an exponential halo. On stretched
// billboards the same falloff becomes a streak. Optional 4-point star flare (diffraction
// spikes) and per-particle twinkle using the particle's stable random value.
// Technique family: sparks, embers, magic sparkles, fireflies and firework stars.
Shader "VfxShowcase/ParticleGlow"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1, 1, 1, 1)
        _CoreSharpness ("Core Sharpness", Float) = 14
        _CoreBoost ("Core Boost", Float) = 3
        _Halo ("Halo Amount", Range(0, 2)) = 0.6
        _HaloFalloff ("Halo Falloff", Float) = 4
        _WhiteCore ("White-hot Core", Range(0, 4)) = 1
        _Flare ("Star Flare", Range(0, 2)) = 0
        _Twinkle ("Twinkle", Range(0, 1)) = 0
        _TwinkleSpeed ("Twinkle Speed", Float) = 9
        _SoftDistance ("Soft Particle Distance", Float) = 0.15
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "GlowForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex ParticleVert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "VfxCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _CoreSharpness;
                float _CoreBoost;
                float _Halo;
                float _HaloFalloff;
                float _WhiteCore;
                float _Flare;
                float _Twinkle;
                float _TwinkleSpeed;
                float _SoftDistance;
            CBUFFER_END

            half4 frag(ParticleVaryings i) : SV_Target
            {
                float2 p = i.uvAgeRand.xy * 2.0 - 1.0;
                float rnd = i.uvAgeRand.w;
                float d2 = dot(p, p);
                float d = sqrt(d2);

                float core = exp(-d2 * _CoreSharpness);
                float halo = exp(-d * _HaloFalloff) * _Halo;
                float spikes = exp(-abs(p.x) * 40.0) * exp(-abs(p.y) * 3.5) + exp(-abs(p.y) * 40.0) * exp(-abs(p.x) * 3.5);
                float edge = 1.0 - smoothstep(0.75, 1.0, d);

                float tw = lerp(1.0, 0.35 + 0.65 * pow(0.5 + 0.5 * sin(_Time.y * _TwinkleSpeed * (0.6 + rnd) + rnd * 61.0), 3.0), _Twinkle);

                float3 tint = _Color.rgb * i.color.rgb;
                float3 col = tint * (core * _CoreBoost + halo + spikes * _Flare) + core * core * _WhiteCore * saturate(tint);
                col *= edge * tw * i.color.a * _Color.a;
                col *= SoftParticleFade(i.positionCS, i.eyeDepth, _SoftDistance);
                col = MixFogColor(col, float3(0, 0, 0), i.fogFactor);
                return half4(col, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
