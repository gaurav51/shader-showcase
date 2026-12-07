// Clear pool water surface that pairs with CausticsSurface: animated ripple normals,
// refraction of the opaque texture (guarded so things above the water aren't pulled
// in), depth-based absorption, fresnel sky reflection, a sun glint and a soft foam
// line where the surface meets the walls.
Shader "ShaderShowcase/PoolWater"
{
    Properties
    {
        _ShallowColor ("Shallow Tint", Color) = (0.8, 1.0, 1.0, 1)
        _DeepColor ("Deep Tint", Color) = (0.1, 0.55, 0.7, 1)
        _Absorption ("Absorption", Float) = 1.6
        _RefractionStrength ("Refraction Strength", Range(0, 0.1)) = 0.02
        _RippleScale ("Ripple Scale", Float) = 3
        _RippleStrength ("Ripple Strength", Range(0, 1)) = 0.35
        [HDR] _SpecColor ("Specular Color", Color) = (4, 3.6, 3, 1)
        _FoamColor ("Edge Foam Color", Color) = (0.9, 0.97, 1, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "PoolWaterForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One Zero
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                float _Absorption;
                float _RefractionStrength;
                float _RippleScale;
                float _RippleStrength;
                half4 _SpecColor;
                half4 _FoamColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                float eyeDepth : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.eyeDepth = -TransformWorldToView(o.positionWS).z;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // Height of the rippling surface; its gradient gives the normal.
            float Height(float2 p, float t)
            {
                float h = sin(dot(p, float2(0.8, 0.6)) * 4.0 + t * 1.7) * 0.5
                        + sin(dot(p, float2(-0.5, 0.85)) * 5.3 + t * 2.1) * 0.35
                        + sin(dot(p, float2(0.95, -0.3)) * 7.1 - t * 2.6) * 0.2;
                h += (ValueNoise2D(p * 1.5 + t * 0.35) - 0.5) * 1.0 + (ValueNoise2D(p * 3.1 - t * 0.5) - 0.5) * 0.35;
                return h;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 p = i.positionWS.xz * _RippleScale;
                float e = 0.02;
                float h0 = Height(p, t);
                float hx = Height(p + float2(e, 0), t);
                float hz = Height(p + float2(0, e), t);
                float3 N = normalize(float3(-(hx - h0) / e * _RippleStrength * 0.15, 1.0, -(hz - h0) / e * _RippleStrength * 0.15));

                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float2 screenUV = i.screenPos.xy / i.screenPos.w;

                float2 refrUV = screenUV + N.xz * _RefractionStrength;
                if (LinearEyeDepth(SampleSceneDepth(refrUV), _ZBufferParams) < i.eyeDepth) refrUV = screenUV;
                float waterDepth = max(LinearEyeDepth(SampleSceneDepth(refrUV), _ZBufferParams) - i.eyeDepth, 0.0);

                // Beer-Lambert style absorption toward the deep tint.
                half3 sceneColor = SampleSceneColor(refrUV);
                float absorb = 1.0 - exp(-waterDepth * _Absorption);
                half3 color = sceneColor * lerp(_ShallowColor.rgb, _DeepColor.rgb, absorb);

                // Fresnel reflection of the environment.
                float fresnel = 0.02 + 0.98 * pow(1.0 - saturate(dot(N, V)), 5.0);
                half3 env = GlossyEnvironmentReflection(reflect(-V, N), 0.05, 1.0);
                color = lerp(color, env, fresnel);

                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float3 H = normalize(light.direction + V);
                color += _SpecColor.rgb * pow(saturate(dot(N, H)), 400.0) * light.color * light.shadowAttenuation;

                // Foam line where the water touches the walls.
                float edgeDepth = max(LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams) - i.eyeDepth, 0.0);
                float foamNoise = ValueNoise2D(i.positionWS.xz * 18.0 + t * 0.8);
                float foam = smoothstep(0.06, 0.0, edgeDepth - foamNoise * 0.05);
                color = lerp(color, _FoamColor.rgb * (0.5 + 0.5 * light.color), foam * 0.8);

                color = MixFog(color, i.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
