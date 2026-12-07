// Stylised wind grass: per-blade vertex animation driven by scrolling world noise
// (gust waves you can watch roll across the field), an interactive "push" from a
// moving object, root-to-tip colour, subsurface-style back lighting and shadows.
// Technique family: open-world meadows, stylised adventure fields.
// Mesh contract: uv0.y = height along blade (0 root .. 1 tip), uv1.xyz = blade root
// in object space, uv1.w = per-blade random.
Shader "ShaderShowcase/WindGrass"
{
    Properties
    {
        _RootColor ("Root Color", Color) = (0.05, 0.22, 0.12, 1)
        _TipColor ("Tip Color", Color) = (0.55, 0.95, 0.4, 1)
        _TipColor2 ("Tip Color Variant", Color) = (0.95, 0.85, 0.35, 1)
        [HDR] _TranslucencyColor ("Back-light Color", Color) = (1.2, 1.6, 0.4, 1)
        _WindDir ("Wind Direction (xz)", Vector) = (1, 0, 0.4, 0)
        _WindStrength ("Wind Strength", Range(0, 1)) = 0.35
        _WindScale ("Gust Scale", Float) = 0.35
        _WindSpeed ("Gust Speed", Float) = 1.2
        _InteractStrength ("Interaction Strength", Range(0, 2)) = 0.8
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "ShowcaseNoise.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _RootColor;
            half4 _TipColor;
            half4 _TipColor2;
            half4 _TranslucencyColor;
            float4 _WindDir;
            float _WindStrength;
            float _WindScale;
            float _WindSpeed;
            float _InteractStrength;
        CBUFFER_END

        // Set globally by ShowcaseGrassInteractor: xyz = world position, w = radius.
        float4 _GrassInteractor;

        struct GrassAttributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            float4 blade : TEXCOORD1;
        };

        float3 GrassWorldPosition(GrassAttributes v, out float gust)
        {
            float h = v.uv.y;
            float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
            float3 rootWS = TransformObjectToWorld(v.blade.xyz);
            float2 windDir = normalize(_WindDir.xz + 1e-5);
            float t = _Time.y;

            // Large rolling gusts + small per-blade flutter.
            gust = Fbm2D(rootWS.xz * _WindScale - windDir * t * _WindSpeed);
            float flutter = sin(t * 4.0 + v.blade.w * 40.0) * 0.06;
            float bend = (gust * 1.4 - 0.25) * _WindStrength + flutter;
            float h2 = h * h;
            float3 offset = float3(windDir.x, 0, windDir.y) * bend * h2;

            // Push away from the interactor.
            float3 toBlade = rootWS - _GrassInteractor.xyz;
            float radius = max(_GrassInteractor.w, 1e-3);
            float push = saturate(1.0 - length(toBlade) / radius) * step(1e-3, _GrassInteractor.w);
            float2 away = normalize(toBlade.xz + 1e-5);
            offset.xz += away * push * _InteractStrength * h2 * 0.6;
            offset.y -= push * _InteractStrength * h2 * 0.25;

            // Keep blades roughly the same length when bent.
            offset.y -= length(offset.xz) * 0.35 * h;
            return positionWS + offset;
        }
        ENDHLSL

        Pass
        {
            Name "GrassForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float height : TEXCOORD2;
                float rnd : TEXCOORD3;
                float gust : TEXCOORD4;
                float fogFactor : TEXCOORD5;
            };

            Varyings vert(GrassAttributes v)
            {
                Varyings o;
                float gust;
                o.positionWS = GrassWorldPosition(v, gust);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                // Blend blade normal toward up so the field shades like a soft surface.
                o.normalWS = normalize(lerp(TransformObjectToWorldNormal(v.normalOS), float3(0, 1, 0), 0.6));
                o.height = v.uv.y;
                o.rnd = v.blade.w;
                o.gust = gust;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float shadow = light.shadowAttenuation;

                half3 tip = lerp(_TipColor.rgb, _TipColor2.rgb, smoothstep(0.7, 1.0, i.rnd));
                half3 albedo = lerp(_RootColor.rgb, tip, smoothstep(0.0, 1.0, i.height));
                // Gusts brighten the field as blades flip their lighter undersides.
                albedo *= 0.85 + i.gust * 0.35;

                float halfLambert = dot(N, light.direction) * 0.5 + 0.5;
                half3 color = albedo * (halfLambert * shadow * light.color + SampleSH(N) * 0.8);

                // Back light glowing through thin blades.
                float back = pow(saturate(dot(V, -light.direction)), 4.0) * i.height * shadow;
                color += _TranslucencyColor.rgb * albedo * back;

                // Ambient occlusion at the roots.
                color *= lerp(0.35, 1.0, saturate(i.height * 1.5));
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
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(GrassAttributes v)
            {
                Varyings o;
                float gust;
                o.positionCS = ShowcaseShadowPositionCS(GrassWorldPosition(v, gust), float3(0, 1, 0));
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
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(GrassAttributes v)
            {
                Varyings o;
                float gust;
                o.positionCS = TransformWorldToHClip(GrassWorldPosition(v, gust));
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
