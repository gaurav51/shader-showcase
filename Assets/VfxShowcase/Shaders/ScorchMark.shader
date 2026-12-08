// Scorch mark / ground decal for a horizontal particle (or quad).
// Noisy burnt disc that darkens the ground, with ridged-noise cracks glowing like cooling
// embers. The glow cools from yellow to deep red and the decal fades as the particle ages.
// Premultiplied: alpha darkens, colour adds glow.
// Technique family: explosion craters, impact marks, fire spell residue.
Shader "VfxShowcase/ScorchMark"
{
    Properties
    {
        [HDR] _GlowColor ("Ember Glow", Color) = (4, 1.2, 0.2, 1)
        _Darkness ("Darkness", Range(0, 1)) = 0.85
        _CrackScale ("Crack Scale", Float) = 5
        _GlowLife ("Glow Lifetime Fraction", Range(0.05, 1)) = 0.6
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "ScorchForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex ParticleVert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "VfxCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _GlowColor;
                float _Darkness;
                float _CrackScale;
                float _GlowLife;
            CBUFFER_END

            half4 frag(ParticleVaryings i) : SV_Target
            {
                float2 p = i.uvAgeRand.xy * 2.0 - 1.0;
                float age = i.uvAgeRand.z;
                float rnd = i.uvAgeRand.w;
                float d = length(p);

                float n = Fbm2D(p * 2.5 + rnd * 19.0);
                float mask = smoothstep(1.0, 0.35, d + (n - 0.5) * 0.7);
                float fadeOut = 1.0 - smoothstep(0.6, 1.0, age);

                float2 q = p * _CrackScale + rnd * 7.0;
                float cracks = pow(saturate(1.0 - abs(ValueNoise2D(q) * 2.0 - 1.0)), 10.0);
                cracks += pow(saturate(1.0 - abs(ValueNoise2D(q * 2.3 + 3.0) * 2.0 - 1.0)), 14.0) * 0.6;
                float heat = saturate(1.0 - age / _GlowLife);
                float hot = smoothstep(0.9, 0.1, d) * heat;
                float3 glow = _GlowColor.rgb * cracks * hot * lerp(float3(0.6, 0.25, 0.15), float3(1.2, 1.0, 0.8), heat);
                glow += _GlowColor.rgb * 0.15 * hot * hot * smoothstep(0.5, 0.0, d);

                float alpha = mask * _Darkness * fadeOut * i.color.a;
                glow *= mask * fadeOut;
                glow = MixFogColor(glow, float3(0, 0, 0), i.fogFactor);
                return half4(glow, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
