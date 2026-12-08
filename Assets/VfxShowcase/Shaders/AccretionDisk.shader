// Accretion disk on an annulus mesh (object-space XZ plane).
// Gas orbits with Keplerian speed (angular velocity ~ r^-1.5), so noise is rotated by a different
// angle at every radius; two flow phases are cross-faded so the shear never smears into stripes.
// Temperature rises toward the inner edge (deep red -> orange -> white-blue), and relativistic
// Doppler beaming brightens and blue-shifts the side moving toward the camera.
// Technique family: black holes, galaxies, whirlpools, vortex portals.
Shader "VfxShowcase/AccretionDisk"
{
    Properties
    {
        _Intensity ("Intensity", Float) = 1.6
        _InnerRadius ("Inner Radius (object units)", Range(0, 0.9)) = 0.25
        _Speed ("Orbit Speed", Float) = 1.2
        _NoiseScale ("Noise Scale", Float) = 7
        _Streaks ("Ring Streaks", Range(0, 1)) = 0.6
        _Doppler ("Doppler Beaming", Range(0, 1)) = 0.7
        _FlowPeriod ("Flow Period (s)", Float) = 5
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "DiskForward"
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
                float _Intensity;
                float _InnerRadius;
                float _Speed;
                float _NoiseScale;
                float _Streaks;
                float _Doppler;
                float _FlowPeriod;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.positionOS = v.positionOS.xyz;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float2 Rot(float2 p, float a) { float s = sin(a), c = cos(a); return float2(c * p.x - s * p.y, s * p.x + c * p.y); }

            float Gas(float2 p, float r, float phaseTime)
            {
                float omega = _Speed * pow(max(r, 0.05), -1.5);
                float2 q = Rot(p, -omega * phaseTime);
                float n = Fbm2D(q * _NoiseScale);
                float rings = ValueNoise2D(float2(r * 90.0, 0.5));
                return lerp(n, n * (0.4 + 1.2 * rings), _Streaks);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.positionOS.xz;
                float r = length(p);
                float rn = saturate((r - _InnerRadius) / (1.0 - _InnerRadius));

                // Two-phase flow so the differential rotation never shears the noise to nothing.
                float t = _Time.y / _FlowPeriod;
                float f0 = frac(t), f1 = frac(t + 0.5);
                float blend = abs(f0 * 2.0 - 1.0);
                float g = lerp(Gas(p, r, f0 * _FlowPeriod), Gas(p + 3.7, r, f1 * _FlowPeriod), blend);

                float temp = pow(1.0 - rn, 1.4);
                float3 hot = float3(1.6, 1.75, 2.2);
                float3 warm = float3(2.0, 0.95, 0.3);
                float3 cool = float3(0.55, 0.08, 0.02);
                float3 c = lerp(cool, warm, smoothstep(0.0, 0.55, temp));
                c = lerp(c, hot, smoothstep(0.55, 1.0, temp));

                float density = smoothstep(0.0, 0.05, rn) * smoothstep(1.0, 0.45, rn);
                density *= 0.25 + 1.5 * g * g;

                // Doppler beaming: material moving toward the camera is brighter and bluer.
                float3 tangentWS = normalize(TransformObjectToWorldDir(float3(-p.y, 0, p.x)));
                float3 toCam = normalize(GetCameraPositionWS() - i.positionWS);
                float approach = dot(tangentWS, toCam);
                float beam = 1.0 + _Doppler * approach * 1.4;
                c = lerp(c, c.bgr * float3(0.8, 1.0, 1.4), saturate(approach * _Doppler * 0.5));

                float3 col = c * density * (0.35 + temp * 1.8) * max(beam, 0.15) * _Intensity;
                col = MixFogColor(col, float3(0, 0, 0), i.fogFactor);
                return half4(col, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
