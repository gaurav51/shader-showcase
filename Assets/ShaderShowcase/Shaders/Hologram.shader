// Sci-fi hologram: fresnel glow, world-space scanlines, a sweeping scan band,
// flicker, and occasional vertex "glitch" slices.
// Technique family: sci-fi shooters and RPG mission briefings / comms holograms.
Shader "ShaderShowcase/Hologram"
{
    Properties
    {
        [HDR] _HoloColor ("Hologram Color", Color) = (0.2, 1.4, 2.2, 1)
        _FresnelPower ("Fresnel Power", Range(0.5, 8)) = 2.5
        _BaseAlpha ("Base Alpha", Range(0, 1)) = 0.12
        _ScanlineDensity ("Scanline Density", Float) = 60
        _ScanlineSpeed ("Scanline Speed", Float) = 1.5
        _BandSpeed ("Scan Band Speed", Float) = 0.6
        _FlickerSpeed ("Flicker Speed", Float) = 18
        _GlitchStrength ("Glitch Strength", Range(0, 0.5)) = 0.12
        _GlitchFrequency ("Glitch Frequency", Range(0, 1)) = 0.25
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Hologram"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _HoloColor;
                float _FresnelPower;
                float _BaseAlpha;
                float _ScanlineDensity;
                float _ScanlineSpeed;
                float _BandSpeed;
                float _FlickerSpeed;
                float _GlitchStrength;
                float _GlitchFrequency;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float glitch : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);

                // Every ~1/8s roll a die; when it hits, displace thin horizontal slices.
                float tick = floor(_Time.y * 8.0);
                float active = step(1.0 - _GlitchFrequency, Hash11(tick * 1.37));
                float slice = step(0.7, Hash11(floor(positionWS.y * 14.0) + tick * 3.1));
                float offset = (Hash11(tick + floor(positionWS.y * 14.0)) - 0.5) * 2.0 * _GlitchStrength * active * slice;
                positionWS += TransformObjectToWorldDir(float3(1, 0, 0)) * offset;

                o.positionWS = positionWS;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.glitch = active * slice;
                return o;
            }

            half4 frag(Varyings i, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                float3 N = normalize(i.normalWS) * (isFrontFace ? 1.0 : -1.0);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float fresnel = pow(1.0 - saturate(abs(dot(N, V))), _FresnelPower);

                float y = i.positionWS.y;
                float scan = pow(abs(sin((y * _ScanlineDensity - _Time.y * _ScanlineSpeed * 10.0))), 6.0);
                float fineScan = 0.5 + 0.5 * sin(y * _ScanlineDensity * 6.0);
                float band = smoothstep(0.92, 1.0, frac(y * 0.35 - _Time.y * _BandSpeed));

                float flicker = 0.85 + 0.15 * sin(_Time.y * _FlickerSpeed) * sin(_Time.y * _FlickerSpeed * 0.37 + 1.3);
                flicker *= lerp(1.0, 0.4, step(0.97, Hash11(floor(_Time.y * 20.0))));

                float alpha = (_BaseAlpha + fresnel * 0.9 + scan * 0.25 * fineScan + band * 0.6) * flicker;
                alpha *= isFrontFace ? 1.0 : 0.45;

                half3 color = _HoloColor.rgb * (1.0 + band * 1.5);
                // Chromatic tint on glitching slices.
                color = lerp(color, half3(_HoloColor.b, _HoloColor.r * 0.3, _HoloColor.g), i.glitch * 0.8);

                return half4(color, saturate(alpha));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
