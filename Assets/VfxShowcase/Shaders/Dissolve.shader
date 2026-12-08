// Lit dissolve for a teleporting figure. A height sweep perturbed by 3D fbm is compared with a
// threshold driven by _Progress (0 = solid, 1 = gone): pixels below it are clipped and a hot band
// glows along the cut. The surface is a dark lacquered stone with faint arcane veins, lit by the
// main light (with shadows), SH ambient, Blinn spec and rim. Shadow and depth passes share the clip
// so the shadow dissolves with the figure.
// Technique family: teleports, spawn-ins, deaths, burning paper, holograms materialising.
Shader "VfxShowcase/Dissolve"
{
    Properties
    {
        _BaseColor ("Base Colour", Color) = (0.08, 0.075, 0.1, 1)
        _Gloss ("Gloss", Range(8, 256)) = 64
        [HDR] _VeinColor ("Vein Glow", Color) = (0.2, 0.9, 1.6, 1)
        [HDR] _EdgeColor ("Edge Glow", Color) = (1.2, 3.5, 5, 1)
        [HDR] _EdgeHotColor ("Edge Core", Color) = (4, 5, 6, 1)
        _Progress ("Progress", Range(0, 1)) = 0
        _Height ("Figure Height (m)", Float) = 2.2
        _NoiseScale ("Noise Scale", Float) = 4
        _NoiseAmp ("Noise Amplitude", Range(0, 0.6)) = 0.25
        _EdgeWidth ("Edge Width", Range(0.01, 0.3)) = 0.08
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "../../ShaderShowcase/Shaders/ShowcaseNoise.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Gloss;
            half4 _VeinColor;
            half4 _EdgeColor;
            half4 _EdgeHotColor;
            float _Progress;
            float _Height;
            float _NoiseScale;
            float _NoiseAmp;
            float _EdgeWidth;
        CBUFFER_END

        // Returns distance above the cut (negative = clipped).
        float DissolveField(float3 positionOS, float3 positionWS)
        {
            float3 pivotWS = TransformObjectToWorld(float3(0, 0, 0));
            float h01 = (positionWS.y - pivotWS.y) / _Height;
            float n = Fbm3D(positionOS * _NoiseScale + 11.0);
            float d = h01 + (n - 0.5) * _NoiseAmp * 2.0;
            float thr = lerp(-_NoiseAmp - _EdgeWidth, 1.0 + _NoiseAmp, _Progress);
            return d - thr;
        }
        ENDHLSL

        Pass
        {
            Name "DissolveForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.positionOS = v.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float d = DissolveField(i.positionOS, i.positionWS);
                clip(d);
                float edge = 1.0 - saturate(d / _EdgeWidth);
                float active = step(0.001, _Progress) * step(_Progress, 0.999);

                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float ndl = saturate(dot(N, light.direction) * 0.8 + 0.2);
                float3 H = normalize(light.direction + V);
                float spec = pow(saturate(dot(N, H)), _Gloss) * 1.5;
                float atten = light.shadowAttenuation * light.distanceAttenuation;
                float rim = pow(1.0 - saturate(dot(N, V)), 4.0);

                // Arcane veins: thin ridges of 3D noise that breathe slowly.
                float vein = pow(saturate(1.0 - abs(ValueNoise3D(i.positionOS * 6.0) * 2.0 - 1.0)), 18.0);
                vein *= 0.6 + 0.4 * sin(_Time.y * 2.0 + i.positionOS.y * 4.0);

                float3 col = _BaseColor.rgb * (light.color * ndl * atten + SampleSH(N))
                           + light.color * spec * atten
                           + _VeinColor.rgb * (vein * 0.6 + rim * 0.25);
                col += (_EdgeColor.rgb * edge * edge + _EdgeHotColor.rgb * pow(edge, 8.0)) * active;
                col = MixFog(col, i.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 positionOS : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float3 nws = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDir = normalize(_LightPosition - ws);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, nws, lightDir));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = cs;
                o.positionWS = ws;
                o.positionOS = v.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                clip(DissolveField(i.positionOS, i.positionWS));
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 positionOS : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.positionOS = v.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                clip(DissolveField(i.positionOS, i.positionWS));
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
