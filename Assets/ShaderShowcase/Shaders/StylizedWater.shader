// Stylised ocean: three Gerstner waves (vertex), depth-based shallow/deep colour,
// screen-space refraction, animated shoreline foam, crest foam, fresnel sky
// reflection and a sharp sun glint.
// Technique family: stylised pirate/sailing and island adventure games.
// Needs URP Depth Texture + Opaque Texture (both enabled in this project).
Shader "ShaderShowcase/StylizedWater"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.08, 0.55, 0.6, 0.3)
        _DeepColor ("Deep Color", Color) = (0.02, 0.12, 0.3, 0.95)
        _HorizonColor ("Reflection / Horizon Color", Color) = (0.45, 0.55, 0.85, 1)
        _DepthMaxDistance ("Depth Max Distance", Float) = 2.2
        _RefractionStrength ("Refraction Strength", Range(0, 0.1)) = 0.03
        _FoamColor ("Foam Color", Color) = (1, 1, 1, 1)
        _FoamDistance ("Shore Foam Distance", Float) = 0.6
        _FoamScale ("Foam Noise Scale", Float) = 2.5
        _CrestFoam ("Crest Foam Threshold", Range(0, 1)) = 0.8
        _WaveSpeed ("Wave Speed", Float) = 1
        _WaveA ("Wave A (dirX, dirZ, steepness, wavelength)", Vector) = (1, 0.3, 0.16, 9)
        _WaveB ("Wave B", Vector) = (-0.4, 1, 0.13, 5.5)
        _WaveC ("Wave C", Vector) = (0.7, -0.8, 0.10, 3.2)
        _SpecPower ("Sun Glint Power", Range(16, 2048)) = 600
        [HDR] _SpecColor ("Sun Glint Color", Color) = (6, 5, 4, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-100" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _HorizonColor;
                float _DepthMaxDistance;
                float _RefractionStrength;
                half4 _FoamColor;
                float _FoamDistance;
                float _FoamScale;
                float _CrestFoam;
                float _WaveSpeed;
                float4 _WaveA;
                float4 _WaveB;
                float4 _WaveC;
                float _SpecPower;
                half4 _SpecColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
                float eyeDepth : TEXCOORD3;
                float waveHeight : TEXCOORD4;
                float fogFactor : TEXCOORD5;
            };

            float3 Gerstner(float4 wave, float3 p, inout float3 tangent, inout float3 binormal)
            {
                float steepness = wave.z;
                float k = 6.2831853 / wave.w;
                float c = sqrt(9.8 / k);
                float2 d = normalize(wave.xy);
                float f = k * (dot(d, p.xz) - c * _Time.y * _WaveSpeed);
                float a = steepness / k;
                float s = sin(f);
                float co = cos(f);
                tangent += float3(-d.x * d.x * steepness * s, d.x * steepness * co, -d.x * d.y * steepness * s);
                binormal += float3(-d.x * d.y * steepness * s, d.y * steepness * co, -d.y * d.y * steepness * s);
                return float3(d.x * a * co, a * s, d.y * a * co);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 gridWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 tangent = float3(1, 0, 0);
                float3 binormal = float3(0, 0, 1);
                float3 p = gridWS;
                p += Gerstner(_WaveA, gridWS, tangent, binormal);
                p += Gerstner(_WaveB, gridWS, tangent, binormal);
                p += Gerstner(_WaveC, gridWS, tangent, binormal);

                o.positionWS = p;
                o.normalWS = normalize(cross(binormal, tangent));
                o.positionCS = TransformWorldToHClip(p);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.eyeDepth = -TransformWorldToView(p).z;
                o.waveHeight = p.y - gridWS.y;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                // Ripple detail normal from scrolling noise.
                float2 rp = i.positionWS.xz * 1.3;
                float n1 = ValueNoise2D(rp + _Time.y * 0.4);
                float n2 = ValueNoise2D(rp * 1.7 - _Time.y * 0.3);
                N = normalize(N + float3(n1 - 0.5, 0, n2 - 0.5) * 0.25);

                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float2 screenUV = i.screenPos.xy / i.screenPos.w;

                // Refraction: offset the lookup, but don't pull in things above the water.
                float2 offset = N.xz * _RefractionStrength;
                float2 refrUV = screenUV + offset;
                float refrDepth = LinearEyeDepth(SampleSceneDepth(refrUV), _ZBufferParams);
                if (refrDepth < i.eyeDepth) refrUV = screenUV;

                float sceneDepth = LinearEyeDepth(SampleSceneDepth(refrUV), _ZBufferParams);
                float waterDepth = max(sceneDepth - i.eyeDepth, 0.0);
                float depth01 = saturate(waterDepth / _DepthMaxDistance);

                half3 sceneColor = SampleSceneColor(refrUV);
                half4 waterCol = lerp(_ShallowColor, _DeepColor, depth01);
                half3 color = lerp(sceneColor, waterCol.rgb, waterCol.a);

                // Fresnel reflection of the sky.
                float fresnel = pow(1.0 - saturate(dot(N, V)), 4.0);
                color = lerp(color, _HorizonColor.rgb, fresnel * 0.8);

                // Sun glint.
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float3 H = normalize(light.direction + V);
                float spec = pow(saturate(dot(N, H)), _SpecPower) * light.shadowAttenuation;
                color += _SpecColor.rgb * spec * light.color;

                // Shoreline foam: noise threshold that rises as water gets shallow.
                float rawDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams) - i.eyeDepth;
                float shore = 1.0 - saturate(rawDepth / _FoamDistance);
                float foamNoise = Fbm2D(i.positionWS.xz * _FoamScale + float2(_Time.y * 0.3, _Time.y * 0.2));
                float foamBands = 0.5 + 0.5 * sin(rawDepth * 12.0 - _Time.y * 3.0);
                float foam = smoothstep(foamNoise - 0.05, foamNoise + 0.05, shore * (0.75 + foamBands * 0.35));

                // Crest foam on tall waves.
                float crest = smoothstep(_CrestFoam, _CrestFoam + 0.15, i.waveHeight * 2.0 + 0.5 * foamNoise);
                foam = saturate(foam + crest * smoothstep(0.55, 0.6, foamNoise) * 0.85);

                color = lerp(color, _FoamColor.rgb * (0.6 + 0.6 * light.color), foam);
                color = MixFog(color, i.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
