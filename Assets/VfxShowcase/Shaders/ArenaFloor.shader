// Polished obsidian arena floor with glowing rune grooves, fully lit through URP's PBR
// path (main light + shadows, Forward+ point lights, reflection probes, fog).
// Procedural concentric tiles are split into radial slabs; each slab gets its own tint and
// roughness, the grooves between them glow with a slow pulse travelling outward, and a
// fine wet sheen keeps it glossy enough to catch every VFX light as a long reflection.
// Technique family: hero arenas, boss rooms, sci-fi hangars, any dark glossy stage.
Shader "VfxShowcase/ArenaFloor"
{
    Properties
    {
        _BaseColor ("Base Colour", Color) = (0.035, 0.035, 0.05, 1)
        _BaseColor2 ("Base Colour 2", Color) = (0.06, 0.05, 0.08, 1)
        [HDR] _GrooveColor ("Groove Glow", Color) = (0.1, 0.22, 0.8, 1)
        _RingSpacing ("Ring Spacing", Float) = 3
        _Slabs ("Slabs Per Ring", Float) = 12
        _Smoothness ("Smoothness", Range(0, 1)) = 0.86
        _GroovePulse ("Groove Pulse Speed", Float) = 0.25
        _Radius ("Floor Radius (clip)", Float) = 1000
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "../../ShaderShowcase/Shaders/ShowcaseNoise.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _BaseColor2;
            half4 _GrooveColor;
            float _RingSpacing;
            float _Slabs;
            float _Smoothness;
            float _GroovePulse;
            float _Radius;
        CBUFFER_END

        // x = groove mask (1 in groove), y = slab id, z = distance to edge in metres
        float3 FloorPattern(float2 p)
        {
            float r = length(p);
            float ringF = r / _RingSpacing;
            float ring = floor(ringF);
            float slabs = max(4.0, _Slabs * max(ring, 0.5));
            float ang = atan2(p.y, p.x) / 6.2831853 + 0.5;
            float slabF = ang * slabs + ring * 0.37;
            float id = Hash21(float2(ring, floor(slabF)));

            float dRing = min(frac(ringF), 1.0 - frac(ringF)) * _RingSpacing;
            float dSlab = min(frac(slabF), 1.0 - frac(slabF)) * 6.2831853 * r / slabs;
            float d = min(dRing, ring < 0.5 ? 1e3 : dSlab);
            float groove = 1.0 - smoothstep(0.015, 0.035, d);
            return float3(groove, id, d);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.positionOS = v.positionOS.xyz;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                clip(_Radius - length(i.positionOS.xz));
                float2 p = i.positionWS.xz;
                float3 pat = FloorPattern(p);
                float groove = pat.x;
                float id = pat.y;

                // Slab surface: subtle per-slab tint, marble-ish veins, tiny bevel normals.
                float veins = pow(saturate(1.0 - abs(Fbm2D(p * 0.9 + id * 10.0) * 2.0 - 1.0)), 12.0);
                float3 albedo = lerp(_BaseColor.rgb, _BaseColor2.rgb, id);
                albedo += veins * 0.05 * float3(0.6, 0.5, 1.0);
                albedo *= lerp(1.0, 0.4, groove);

                float bevel = 1.0 - smoothstep(0.03, 0.09, pat.z);
                // Bevel: height follows distance-to-edge near the seams; normal from central differences.
                float2 e = float2(0.02, 0);
                float hx = FloorPattern(p + e.xy).z - FloorPattern(p - e.xy).z;
                float hz = FloorPattern(p + e.yx).z - FloorPattern(p - e.yx).z;
                float slope = 0.45 * bevel / (2.0 * e.x);
                float3 N = normalize(float3(-hx * slope, 1.0, -hz * slope));
                // Micro ripple so reflections shimmer slightly.
                float2 micro = float2(ValueNoise2D(p * 6.0 + _Time.y * 0.05), ValueNoise2D(p * 6.0 + 7.0)) - 0.5;
                N = normalize(N + float3(micro.x, 0, micro.y) * 0.025);

                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.positionCS = i.positionCS;
                inputData.normalWS = N;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                inputData.fogCoord = i.fogFactor;
                inputData.bakedGI = SampleSH(N);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = 0.0;
                surface.specular = half3(0, 0, 0);
                surface.smoothness = lerp(_Smoothness, 0.3, groove) - veins * 0.1 + (id - 0.5) * 0.06;
                surface.occlusion = lerp(1.0, 0.5, groove);
                surface.alpha = 1.0;

                // Grooves glow with a pulse travelling outward from the centre.
                float r = length(p);
                float pulse = 0.18 + 1.6 * pow(0.5 + 0.5 * sin(r * 0.45 - _Time.y * _GroovePulse * 6.2831853), 12.0);
                surface.emission = _GrooveColor.rgb * groove * pulse * (0.6 + 0.4 * id);

                half4 color = UniversalFragmentPBR(inputData, surface);
                color.rgb = MixFog(color.rgb, i.fogFactor);
                return half4(color.rgb, 1);
            }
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
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionOS : TEXCOORD0; };
            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.positionOS = v.positionOS.xyz; return o; }
            half4 frag(Varyings i) : SV_Target { clip(_Radius - length(i.positionOS.xz)); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionOS : TEXCOORD0; };
            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.positionOS = v.positionOS.xyz; return o; }
            half4 frag(Varyings i) : SV_Target { clip(_Radius - length(i.positionOS.xz)); return half4(0, 1, 0, 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
