// Watercolour painting. Lighting is turned into a few soft "washes" whose borders
// are wobbled by noise; pigment pools (darkens) at wash borders and at the
// silhouette, like paint drying at the edge of a puddle; high-frequency granulation
// and screen-space paper texture break it up; and a hint of colour bleeds into the
// shadow side. No outlines, just edge darkening.
// Technique family: painterly indie games and storybook styles.
Shader "ShaderShowcase/Watercolor"
{
    Properties
    {
        _Pigment ("Pigment Color", Color) = (0.85, 0.3, 0.25, 1)
        _ShadowPigment ("Shadow Pigment", Color) = (0.35, 0.3, 0.6, 1)
        _PaperColor ("Paper Color", Color) = (0.97, 0.95, 0.9, 1)
        _Washes ("Number of Washes", Range(2, 6)) = 3
        _EdgeWobble ("Edge Wobble", Range(0, 0.5)) = 0.18
        _Pooling ("Edge Pooling", Range(0, 1)) = 0.8
        _Granulation ("Granulation", Range(0, 1)) = 0.55
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "WatercolorForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Pigment;
                half4 _ShadowPigment;
                half4 _PaperColor;
                float _Washes;
                float _EdgeWobble;
                float _Pooling;
                float _Granulation;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float2 px = i.positionCS.xy * (1080.0 / _ScreenParams.y);

                // Tone, with wobbly wash borders.
                float tone = saturate(dot(N, light.direction) * 0.5 + 0.5) * lerp(0.4, 1.0, light.shadowAttenuation);
                float wobble = (Fbm3D(i.positionWS * 3.0) - 0.5) * _EdgeWobble * 2.0;
                float t = saturate(tone + wobble);
                float level = t * _Washes;
                float wash = floor(level) / _Washes;                  // stepped washes
                float border = smoothstep(0.7, 0.95, abs(frac(level) - 0.5) * 2.0); // 1 near wash edges

                // Pigment density: more layers of paint in the shadows.
                float density = 1.0 - wash;
                half3 pigment = lerp(_Pigment.rgb, _ShadowPigment.rgb, smoothstep(0.35, 1.0, density));
                // Uneven pigment: colour blooms and backruns from slow noise.
                float bloom = Fbm3D(i.positionWS * 1.7 + 11.0);
                pigment = lerp(pigment, pigment * pigment * 1.25, saturate((bloom - 0.45) * 2.0) * 0.6);
                half3 color = lerp(_PaperColor.rgb, _PaperColor.rgb * pigment, saturate(0.35 + density * 0.75));

                // Pigment pooling at wash borders and at the silhouette.
                float rim = pow(1.0 - saturate(dot(N, V)), 2.5);
                float pool = saturate(border * 0.6 + rim) * _Pooling;
                color *= 1.0 - pool * 0.5 * (1.0 - pigment * 0.5);

                // Granulation (pigment settling in paper grain) and paper texture.
                float gran = ValueNoise2D(px * 0.9) * 0.6 + ValueNoise2D(px * 0.25) * 0.4;
                color *= 1.0 - (gran - 0.5) * _Granulation * 0.35 * density;
                float paper = ValueNoise2D(px * 0.5) * 0.04 + ValueNoise2D(px * 0.04) * 0.05;
                color *= 0.97 - paper;

                // White highlight left as bare paper.
                float3 H = normalize(light.direction + V);
                float hl = smoothstep(0.96, 0.985, dot(N, H) + wobble * 0.1) * light.shadowAttenuation;
                color = lerp(color, _PaperColor.rgb, hl);

                color = MixFog(color, i.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ShowcaseShadow.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = ShowcaseShadowPositionCS(TransformObjectToWorld(v.positionOS.xyz), TransformObjectToWorldNormal(v.normalOS));
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
