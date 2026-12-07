// Procedural night-dusk skybox: three-colour gradient, twinkling star field,
// animated aurora curtains (ray-marched noise layers) and a sun/moon disc that
// follows the main directional light.
// Technique family: open-world day/night skies, exploration and survival games.
Shader "ShaderShowcase/AuroraSky"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.02, 0.03, 0.1, 1)
        _HorizonColor ("Horizon Color", Color) = (0.35, 0.22, 0.45, 1)
        _GroundColor ("Ground Color", Color) = (0.03, 0.03, 0.06, 1)
        _HorizonSharpness ("Horizon Sharpness", Range(1, 20)) = 5
        _StarDensity ("Star Density", Float) = 180
        _StarBrightness ("Star Brightness", Range(0, 5)) = 2.2
        [HDR] _AuroraColorA ("Aurora Color A", Color) = (0.1, 2.0, 0.9, 1)
        [HDR] _AuroraColorB ("Aurora Color B", Color) = (1.4, 0.2, 2.0, 1)
        _AuroraSpeed ("Aurora Speed", Float) = 0.05
        _AuroraIntensity ("Aurora Intensity", Range(0, 3)) = 1.2
        [HDR] _SunColor ("Sun Color", Color) = (6, 3.5, 2, 1)
        _SunSize ("Sun Size", Range(0.0, 0.2)) = 0.04
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                float _HorizonSharpness;
                float _StarDensity;
                float _StarBrightness;
                half4 _AuroraColorA;
                half4 _AuroraColorB;
                float _AuroraSpeed;
                float _AuroraIntensity;
                half4 _SunColor;
                float _SunSize;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            half3 Aurora(float3 dir)
            {
                if (dir.y <= 0.02) return 0;
                half3 acc = 0;
                // March a few stacked layers in a flat "aurora plane" above the viewer.
                [unroll] for (int k = 0; k < 12; k++)
                {
                    float h = 1.0 + k * 0.06;
                    float2 uv = dir.xz / dir.y * h;
                    float t = _Time.y * _AuroraSpeed;
                    float curtain = Fbm2D(float2(uv.x * 0.6 + t, uv.y * 0.15 - t * 0.4));
                    float band = pow(saturate(1.0 - abs(curtain - 0.5) * 6.0), 3.0);
                    float rays = 0.6 + 0.4 * ValueNoise2D(float2(uv.x * 8.0 + t * 4.0, k * 1.3));
                    half3 c = lerp(_AuroraColorA.rgb, _AuroraColorB.rgb, k / 11.0);
                    acc += c * band * rays * (1.0 - k / 12.0) / 12.0;
                }
                float fade = smoothstep(0.02, 0.25, dir.y) * (1.0 - smoothstep(0.7, 1.0, dir.y));
                return acc * fade * _AuroraIntensity * 4.0;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float y = dir.y;

                float up = pow(saturate(y), 1.0 / _HorizonSharpness * 2.0);
                half3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, saturate(up));
                half3 ground = lerp(_HorizonColor.rgb, _GroundColor.rgb, saturate(pow(saturate(-y), 0.35)));
                half3 color = y >= 0 ? sky : ground;

                // Stars on a 3D cell grid -> no pole pinching.
                float3 sp = dir * _StarDensity;
                float3 cell = floor(sp);
                float3 rnd = Hash33(cell);
                float3 starPos = cell + 0.2 + rnd * 0.6;
                float d = length(sp - starPos);
                float star = step(0.93, Hash31(cell + 11.0)) * smoothstep(0.18, 0.0, d);
                float twinkle = 0.6 + 0.4 * sin(_Time.y * (2.0 + rnd.x * 4.0) + rnd.y * 20.0);
                color += star * twinkle * _StarBrightness * smoothstep(0.0, 0.2, y) * lerp(half3(0.8, 0.9, 1.2), half3(1.2, 1.0, 0.8), rnd.z);

                color += Aurora(dir);

                // Sun disc + halo from main light.
                float3 sunDir = _MainLightPosition.xyz;
                float sunDot = saturate(dot(dir, sunDir));
                float disc = smoothstep(1.0 - _SunSize * 0.05, 1.0 - _SunSize * 0.04, sunDot);
                color += _SunColor.rgb * (disc + pow(sunDot, 64.0) * 0.12 + pow(sunDot, 8.0) * 0.05);

                return half4(color, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
