// Volumetric fireball: ray-marches a sphere of rising, churning 3D noise and
// integrates emission + absorption front-to-back, coloured by a black-body
// temperature ramp. Real volume, so you can see depth and swirling layers.
// Technique family: spell projectiles, explosions, suns, magic orbs.
// Use with a sphere mesh (radius 0.5 in object space).
Shader "ShaderShowcase/VolumetricFireball"
{
    Properties
    {
        _NoiseScale ("Noise Scale", Float) = 4.5
        _RiseSpeed ("Rise Speed", Float) = 1.2
        _Swirl ("Swirl", Range(0, 2)) = 0.8
        _Density ("Density", Range(0.5, 20)) = 7
        _Brightness ("Brightness", Range(0, 10)) = 1.3
        _CoreSize ("Core Size", Range(0, 1)) = 0.45
        [IntRange] _Steps ("March Steps", Range(8, 64)) = 36
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "DisableBatching" = "True" }

        Pass
        {
            Name "Volume"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Front

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _NoiseScale;
                float _RiseSpeed;
                float _Swirl;
                float _Density;
                float _Brightness;
                float _CoreSize;
                float _Steps;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionOS : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.positionOS = v.positionOS.xyz;
                return o;
            }

            // Black-body-ish ramp: black -> red -> orange -> yellow -> white.
            half3 Blackbody(float t)
            {
                half3 c = half3(0, 0, 0);
                c = lerp(c, half3(0.8, 0.05, 0.0), smoothstep(0.0, 0.3, t));
                c = lerp(c, half3(1.0, 0.35, 0.02), smoothstep(0.25, 0.55, t));
                c = lerp(c, half3(1.0, 0.8, 0.25), smoothstep(0.5, 0.8, t));
                c = lerp(c, half3(1.0, 0.97, 0.9), smoothstep(0.8, 1.0, t));
                return c;
            }

            float DensityAt(float3 p, out float temperature)
            {
                float r = length(p) * 2.0;                 // 0 centre .. 1 surface
                float t = _Time.y;
                // Swirl around Y, increasing with height, then rise.
                float ang = _Swirl * (p.y * 3.0 + t * 0.5);
                float s = sin(ang), c = cos(ang);
                float3 q = float3(c * p.x - s * p.z, p.y, s * p.x + c * p.z) * _NoiseScale;
                q.y -= t * _RiseSpeed;
                float n = Fbm3D(q);
                n += 0.5 * ValueNoise3D(q * 2.7 + t);
                float shape = (1.0 - r) + (_CoreSize - 0.5);
                float d = saturate((n - 0.55 + shape) * 2.2);
                temperature = saturate(d * 0.65 + (1.0 - r) * 0.45);
                return d;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 camOS = TransformWorldToObject(_WorldSpaceCameraPos);
                float3 rd = normalize(i.positionOS - camOS);

                // Ray / sphere (r = 0.5) intersection in object space.
                float b = dot(camOS, rd);
                float c = dot(camOS, camOS) - 0.25;
                float disc = b * b - c;
                clip(disc);
                float sq = sqrt(disc);
                float tNear = max(-b - sq, 0.0);
                float tFar = -b + sq;

                // Stop at opaque geometry inside the volume.
                float2 screenUV = i.positionCS.xy / _ScaledScreenParams.xy;
                float sceneEye = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float3 viewDirWS = normalize(TransformObjectToWorldDir(rd));
                float3 camFwd = -UNITY_MATRIX_V[2].xyz;
                float objScale = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
                float sceneT = sceneEye / max(dot(viewDirWS, camFwd), 1e-3) / objScale;
                tFar = min(tFar, sceneT);
                clip(tFar - tNear);

                int steps = (int)_Steps;
                float stepLen = (tFar - tNear) / steps;
                float jitter = Hash21(i.positionCS.xy + frac(_Time.y) * 37.0);
                float t = tNear + stepLen * jitter;

                half3 col = 0;
                float transmittance = 1.0;
                [loop] for (int s = 0; s < steps; s++)
                {
                    float3 p = camOS + rd * t;
                    float temp;
                    float d = DensityAt(p, temp);
                    if (d > 0.001)
                    {
                        float a = 1.0 - exp(-d * _Density * stepLen);
                        col += transmittance * a * Blackbody(temp) * _Brightness * (0.3 + temp * temp * 2.0);
                        transmittance *= 1.0 - a;
                        if (transmittance < 0.01) break;
                    }
                    t += stepLen;
                }
                return half4(col, 1.0 - transmittance);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
