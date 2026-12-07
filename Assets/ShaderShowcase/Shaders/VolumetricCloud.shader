// Ray-marched volumetric cloud inside a box. The view ray is clipped to the box,
// then marched through a density field (an ellipsoid with a flatter base, eroded by
// 3D noise that drifts with the wind). At each step a short march toward the sun
// gives self-shadowing (Beer's law), a powder term darkens the dense core's sunlit
// edge, and a Henyey-Greenstein phase function gives the bright silver lining when
// looking toward the sun. Rendered on the back faces so it still works from inside.
// Technique family: real-time skies and cloud fly-throughs in modern open-world games.
Shader "ShaderShowcase/VolumetricCloud"
{
    Properties
    {
        _Density ("Density", Range(0.5, 20)) = 6
        _Coverage ("Coverage", Range(0, 1)) = 0.5
        _NoiseScale ("Noise Scale", Float) = 1.4
        _Wind ("Wind (xyz)", Vector) = (0.25, 0.04, 0.1, 0)
        _LightAbsorption ("Light Absorption", Range(0.1, 5)) = 1.6
        _ShadowColor ("Shadow Color", Color) = (0.35, 0.38, 0.55, 1)
        _AmbientColor ("Ambient (sky) Color", Color) = (0.6, 0.62, 0.85, 1)
        [IntRange] _Steps ("March Steps", Range(16, 96)) = 56
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "CloudMarch"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Front

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Density;
                float _Coverage;
                float _NoiseScale;
                float4 _Wind;
                float _LightAbsorption;
                half4 _ShadowColor;
                half4 _AmbientColor;
                float _Steps;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.screenPos = ComputeScreenPos(o.positionCS);
                return o;
            }

            // Density in object space (box is -0.5..0.5); world-space noise so it drifts.
            float Density(float3 pOS, float3 pWS)
            {
                // A few overlapping billows (box is about twice as wide as tall).
                float3 p = pOS * float3(2.0, 1.0, 2.0);
                float shape = 0;
                shape = max(shape, 1.0 - length(p - float3( 0.00, -0.08,  0.00)) / 0.42);
                shape = max(shape, 1.0 - length(p - float3(-0.48, -0.15,  0.10)) / 0.30);
                shape = max(shape, 1.0 - length(p - float3( 0.46, -0.13, -0.12)) / 0.33);
                shape = max(shape, 1.0 - length(p - float3( 0.12,  0.14,  0.05)) / 0.30);
                shape = max(shape, 1.0 - length(p - float3(-0.22,  0.06, -0.32)) / 0.27);
                shape = max(shape, 1.0 - length(p - float3( 0.25, -0.05,  0.38)) / 0.26);
                shape *= smoothstep(-0.36, -0.22, p.y);                // flat base
                if (shape <= 0.0) return 0.0;
                float3 np = pWS * _NoiseScale - _Wind.xyz * _Time.y;
                float n = ValueNoise3D(np) * 0.5 + ValueNoise3D(np * 2.3) * 0.3 + ValueNoise3D(np * 5.1) * 0.2;
                float d = shape * 1.5 - (1.0 - n) * 0.75 + (_Coverage - 0.5) * 0.4;
                return saturate(d * 2.0);
            }

            float HG(float cosTheta, float g)
            {
                float g2 = g * g;
                return (1.0 - g2) / (4.0 * PI * pow(max(1.0 + g2 - 2.0 * g * cosTheta, 1e-4), 1.5));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 camWS = _WorldSpaceCameraPos;
                float3 dirWS = normalize(i.positionWS - camWS);
                float3 camOS = TransformWorldToObject(camWS);
                float3 dirOS = TransformWorldToObjectDir(dirWS, false);
                float dirScale = length(dirOS);          // object units per world unit
                dirOS /= dirScale;

                // Ray vs unit box in object space.
                float3 inv = 1.0 / dirOS;
                float3 t0 = (-0.5 - camOS) * inv, t1 = (0.5 - camOS) * inv;
                float3 tmin = min(t0, t1), tmax = max(t0, t1);
                float tNear = max(max(tmin.x, tmin.y), max(tmin.z, 0.0));
                float tFar = min(min(tmax.x, tmax.y), tmax.z);
                if (tFar <= tNear) discard;

                // Stop at opaque geometry.
                float2 screenUV = i.screenPos.xy / i.screenPos.w;
                float sceneEye = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float3 fwd = -UNITY_MATRIX_V[2].xyz;
                float sceneDistWS = sceneEye / max(dot(dirWS, fwd), 1e-3);
                tFar = min(tFar, sceneDistWS * dirScale);
                if (tFar <= tNear) discard;

                Light light = GetMainLight();
                float3 L = light.direction;
                float3 LOS = normalize(TransformWorldToObjectDir(L, false));
                float phase = min(lerp(HG(dot(dirWS, L), 0.55), HG(dot(dirWS, L), -0.25), 0.5) * 4.0 * PI, 2.5);

                int steps = (int)_Steps;
                float stepOS = (tFar - tNear) / steps;
                float stepWS = stepOS / dirScale;
                float jitter = Hash21(screenUV * _ScreenParams.xy + frac(_Time.y));
                float transmittance = 1.0;
                half3 light_acc = 0;

                [loop] for (int s = 0; s < steps; s++)
                {
                    float tt = tNear + (s + jitter) * stepOS;
                    float3 pOS = camOS + dirOS * tt;
                    float3 pWS = TransformObjectToWorld(pOS);
                    float d = Density(pOS, pWS);
                    if (d < 0.01) continue;

                    // Light march toward the sun for self-shadowing.
                    float lightDepth = 0;
                    [unroll] for (int k = 1; k <= 4; k++)
                    {
                        float3 lp = pOS + LOS * (k * 0.07);
                        lightDepth += Density(lp, TransformObjectToWorld(lp)) * 0.07;
                    }
                    float sunT = exp(-lightDepth * _Density * _LightAbsorption * 3.0);
                    float powder = 1.0 - exp(-d * _Density * 0.6);

                    half3 sunLit = light.color * sunT * phase * lerp(1.0, powder * 2.0, 0.5) * 0.9;
                    half3 ambient = _AmbientColor.rgb * (0.55 + 0.75 * saturate(pOS.y + 0.5)) + _ShadowColor.rgb * 0.25;
                    half3 radiance = sunLit + ambient;

                    float sigma = d * _Density;
                    float stepT = exp(-sigma * stepWS);
                    light_acc += transmittance * radiance * (1.0 - stepT);
                    transmittance *= stepT;
                    if (transmittance < 0.02) break;
                }

                float alpha = 1.0 - transmittance;
                return half4(light_acc, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
