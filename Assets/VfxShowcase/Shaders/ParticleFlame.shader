// Procedural flame sprite for particle systems - no textures.
// Each particle is a soft teardrop whose outline is eaten away by scrolling, domain-warped
// fbm. The erosion threshold rises with particle age, so flames are born full and fiery,
// then break into wisps and vanish. A black-body temperature ramp maps the density to
// colour, and vertex colour tints it (green soul fire, blue gas flame...).
// Premultiplied output with an "additiveness" slider: 1 = pure additive glow,
// lower values let dense flame occlude what is behind it.
// Technique family: campfires, torches, fire spells and burning props in most action games.
Shader "VfxShowcase/ParticleFlame"
{
    Properties
    {
        _Intensity ("Intensity", Float) = 2.5
        _NoiseScale ("Noise Scale", Float) = 2.6
        _ScrollSpeed ("Scroll Speed", Float) = 1.6
        _Distortion ("Distortion", Range(0, 1)) = 0.35
        _ErodeStart ("Erosion at Birth", Range(0, 1)) = 0.05
        _ErodeEnd ("Erosion at Death", Range(0, 1)) = 0.8
        _Softness ("Edge Softness", Range(0.01, 0.5)) = 0.18
        _Additive ("Additiveness", Range(0, 1)) = 0.85
        _SoftDistance ("Soft Particle Distance", Float) = 0.4
        [HDR] _TintColor ("Tint (coloured fire)", Color) = (0.3, 0.8, 2.5, 1)
        _TintStrength ("Tint Strength", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "FlameForward"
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
                float _Intensity;
                float _NoiseScale;
                float _ScrollSpeed;
                float _Distortion;
                float _ErodeStart;
                float _ErodeEnd;
                float _Softness;
                float _Additive;
                float _SoftDistance;
                half4 _TintColor;
                float _TintStrength;
            CBUFFER_END

            half4 frag(ParticleVaryings i) : SV_Target
            {
                float2 uv = i.uvAgeRand.xy;
                float age = i.uvAgeRand.z;
                float rnd = i.uvAgeRand.w;

                // Noise scrolls downward in sprite space so the flame licks upward.
                float2 nuv = uv * float2(1.0, 1.3) * _NoiseScale + float2(rnd * 31.7, rnd * 17.3 - _Time.y * _ScrollSpeed);
                float2 warp = float2(Fbm2D(nuv * 0.7 + 4.1), Fbm2D(nuv * 0.7 + 11.3)) - 0.5;
                float2 duv = uv + warp * _Distortion * float2(0.6, 1.0) * (0.4 + uv.y);

                // Teardrop: wide base, pinched tip.
                float2 p = duv * 2.0 - 1.0;
                float width = lerp(1.0, 0.38, saturate(p.y * 0.5 + 0.5));
                float r = length(float2(p.x / width, p.y * 0.95 + 0.05));
                float shape = saturate(1.0 - r);

                float n = Fbm2D(nuv + warp * 2.0);
                float density = shape * (0.45 + n * 1.1);

                float erosion = lerp(_ErodeStart, _ErodeEnd, age);
                float mask = smoothstep(erosion, erosion + _Softness, density);

                // Temperature: hottest in the dense core of young particles.
                float temp = saturate(density * 0.85 - age * 0.45 + 0.1);
                float3 ramp = FireRamp(temp);
                // Coloured fire: keep the ramp's brightness but swap its hue, with a pale core.
                float lum = dot(ramp, float3(0.3, 0.55, 0.15));
                float3 tinted = _TintColor.rgb * lum + lum * pow(temp, 4.0) * 0.8;
                float3 col = lerp(ramp, tinted, _TintStrength) * _Intensity;
                col *= i.color.rgb;

                float fade = SoftParticleFade(i.positionCS, i.eyeDepth, _SoftDistance);
                float alpha = saturate(mask * i.color.a * fade);
                col = MixFogColor(col, float3(0, 0, 0), i.fogFactor);
                return half4(col * alpha, alpha * (1.0 - _Additive));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
