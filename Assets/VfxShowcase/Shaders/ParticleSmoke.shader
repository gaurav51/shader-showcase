// Lit procedural smoke puff for particle systems - no textures.
// Density is a soft disc multiplied by billowing fbm and eroded with age so puffs
// thin out and tear apart as they rise. The sprite gets a fake sphere normal in view
// space, which is lit by the main light (wrapped diffuse) and the ambient probe, with
// darker self-shadowed cores. An optional under-glow colour fakes light from a fire or
// explosion below, strongest on young particles.
// Technique family: chimney and campfire smoke, explosion plumes, dust clouds, fog banks.
Shader "VfxShowcase/ParticleSmoke"
{
    Properties
    {
        _Color ("Smoke Colour", Color) = (0.55, 0.55, 0.6, 1)
        [HDR] _GlowColor ("Under-glow Colour", Color) = (0, 0, 0, 1)
        _GlowAgeFade ("Under-glow Age Fade", Range(0.05, 1)) = 0.35
        _NoiseScale ("Noise Scale", Float) = 2.2
        _Erosion ("Erosion Over Life", Range(0, 1)) = 0.55
        _Density ("Density", Range(0, 4)) = 1.4
        _LightWrap ("Light Wrap", Range(0, 1)) = 0.5
        _Ambient ("Ambient Strength", Range(0, 3)) = 1.1
        _SoftDistance ("Soft Particle Distance", Float) = 0.8
        _Emission ("Self Emission (Tint Only)", Range(0, 4)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "SmokeForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex ParticleVert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "VfxCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _GlowColor;
                float _GlowAgeFade;
                float _NoiseScale;
                float _Erosion;
                float _Density;
                float _LightWrap;
                float _Ambient;
                float _SoftDistance;
                float _Emission;
            CBUFFER_END

            half4 frag(ParticleVaryings i) : SV_Target
            {
                float2 uv = i.uvAgeRand.xy;
                float age = i.uvAgeRand.z;
                float rnd = i.uvAgeRand.w;
                float2 p = uv * 2.0 - 1.0;

                // Billows: two fbm layers drifting against each other, evolving with age.
                float2 q = p * _NoiseScale + rnd * 23.1;
                float2 warp = float2(Fbm2D(q * 0.6 + age * 0.8), Fbm2D(q * 0.6 + 5.2 - age * 0.6)) - 0.5;
                float n = Fbm2D(q + warp * 1.6 + float2(0, age * 1.2));
                float n2 = Fbm2D(q * 2.1 - warp + 9.0);

                float r = length(p + warp * 0.35);
                float disc = saturate(1.0 - r * r);
                float density = disc * (n * 1.35 + n2 * 0.35 - 0.25);
                float erosion = age * _Erosion;
                density = saturate((density - erosion) * _Density / max(1.0 - erosion, 0.15));

                // Fake sphere normal, bumped by the noise, in view space -> world.
                float3 nV = normalize(float3(p * 0.9 + warp * 0.8, sqrt(saturate(1.0 - dot(p, p))) + 0.35));
                float3 N = normalize(mul((float3x3)UNITY_MATRIX_I_V, nV));

                Light mainLight = GetMainLight();
                float ndl = saturate((dot(N, mainLight.direction) + _LightWrap) / (1.0 + _LightWrap));
                float selfShadow = lerp(0.45, 1.0, saturate(1.0 - density * 0.8 + n2 * 0.3));
                float3 lighting = mainLight.color * ndl * selfShadow + SampleSH(N) * _Ambient;

                float3 col = _Color.rgb * i.color.rgb * lighting;
                col += _Color.rgb * i.color.rgb * _Emission;

                // Light from below: fire / explosion core bleeding into the young smoke.
                float under = saturate(-N.y * 0.6 + 0.5) * saturate(1.0 - age / _GlowAgeFade);
                col += _GlowColor.rgb * under * (0.4 + density);

                float fade = SoftParticleFade(i.positionCS, i.eyeDepth, _SoftDistance);
                float alpha = saturate(density * i.color.a * _Color.a * fade);
                col = MixFog(col, i.fogFactor);
                return half4(col * alpha, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
