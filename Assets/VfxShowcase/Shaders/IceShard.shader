// Ice crystal for mesh particles (or static meshes).
// Refracts the opaque texture through the view-space normal, tints it glacial blue, adds
// a fresnel rim, a sharp sun glint and sparkling internal flecks. Near the end of the
// particle's life it shatters: 3D noise is compared to a rising threshold and clipped,
// with a bright frost edge along the break.
// Technique family: ice spells, frost novas, crystal growth and freeze effects.
Shader "VfxShowcase/IceShard"
{
    Properties
    {
        _Tint ("Refraction Tint", Color) = (0.55, 0.85, 1.0, 1)
        [HDR] _RimColor ("Rim Colour", Color) = (0.7, 1.4, 2.4, 1)
        [HDR] _EdgeColor ("Shatter Edge", Color) = (2, 3.5, 5, 1)
        [HDR] _FrostColor ("Inner Frost Glow", Color) = (0.12, 0.35, 0.7, 1)
        _Refraction ("Refraction", Range(0, 0.15)) = 0.05
        _ShatterStart ("Shatter Start (age)", Range(0, 1)) = 0.75
        _Sparkle ("Sparkle", Range(0, 4)) = 1.5
        _Static ("Static Mesh (1) / Particle (0)", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "IceForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "VfxCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half4 _RimColor;
                half4 _EdgeColor;
                half4 _FrostColor;
                float _Refraction;
                float _ShatterStart;
                float _Sparkle;
                float _Static;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float4 uvAgeRand : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 uvAgeRand : TEXCOORD2;
                half4 color : COLOR;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uvAgeRand = lerp(v.uvAgeRand, float4(0, 0, 0, 0.5), _Static);
                o.color = lerp(v.color, half4(1, 1, 1, 1), _Static);
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float age = i.uvAgeRand.z;
                float rnd = i.uvAgeRand.w;
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float ndv = saturate(dot(N, V));

                // Shatter.
                float n = Fbm3D(i.positionWS * 7.0 + rnd * 13.0);
                float threshold = smoothstep(_ShatterStart, 1.0, age) * 1.1;
                clip(n - threshold);
                float edge = 1.0 - smoothstep(0.0, 0.08, n - threshold);
                edge *= step(0.001, threshold);

                float3 nVS = mul((float3x3)UNITY_MATRIX_V, N);
                float2 suv = i.positionCS.xy / _ScaledScreenParams.xy + nVS.xy * _Refraction;
                float3 refr = SampleSceneColor(suv) * _Tint.rgb;

                Light mainLight = GetMainLight();
                float3 H = normalize(mainLight.direction + V);
                float spec = pow(saturate(dot(N, H)), 180.0) * 6.0;
                float rim = pow(1.0 - ndv, 3.0);

                float3 cell = floor(i.positionWS * 22.0);
                float fleck = step(0.985, Hash31(cell + rnd * 17.0)) * pow(saturate(dot(reflect(-V, N), mainLight.direction) * 0.5 + 0.5), 4.0);

                float3 col = refr * (0.75 + 0.25 * ndv)
                           + _RimColor.rgb * rim
                           + mainLight.color * spec
                           + SampleSH(N) * 0.15 * _Tint.rgb
                           + _RimColor.rgb * fleck * _Sparkle
                           + _EdgeColor.rgb * edge
                           + _FrostColor.rgb * (0.4 + 0.9 * n) * (0.35 + 0.65 * (1.0 - ndv));
                col *= i.color.rgb;
                col = MixFog(col, i.fogFactor);
                return half4(col * i.color.a, i.color.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
