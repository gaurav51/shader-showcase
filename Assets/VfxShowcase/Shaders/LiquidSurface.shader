// Liquid surface for flat discs: fountain pools, a bubbling cauldron, rain puddles.
// A height field is summed from: rings spreading from the centre (a jet landing), random raindrop
// rings in a grid of cells, gentle fbm swell and, for boiling liquids, Voronoi cells that bulge and
// foam at their borders. Normals come from finite differences. Shading mixes depth-tinted refraction
// of the opaque texture with box-projected probe reflections by Fresnel, plus sun glints, shoreline
// foam from scene depth and optional self-emission for glowing liquids.
// Technique family: water, potions, lava-lite, acid pools, puddles.
Shader "VfxShowcase/LiquidSurface"
{
    Properties
    {
        _ShallowColor ("Shallow Tint", Color) = (0.55, 0.95, 1.0, 1)
        _DeepColor ("Deep Colour", Color) = (0.01, 0.06, 0.1, 1)
        _Depth ("Absorption Depth (m)", Float) = 0.6
        [HDR] _Emission ("Emission", Color) = (0, 0, 0, 1)
        [HDR] _FoamColor ("Foam Colour", Color) = (0.8, 0.9, 1, 1)
        _Refraction ("Refraction", Range(0, 0.1)) = 0.03
        _Smoothness ("Smoothness", Range(0, 1)) = 0.95
        _Swell ("Swell", Range(0, 1)) = 0.3
        _CenterRipples ("Centre Ripples", Range(0, 1)) = 0
        _RippleFreq ("Centre Ripple Frequency", Float) = 14
        _RippleSpeed ("Centre Ripple Speed", Float) = 1.6
        _Rain ("Raindrop Rings", Range(0, 1)) = 0
        _RainScale ("Raindrop Cell Size (m)", Float) = 0.5
        _Boil ("Boiling Cells", Range(0, 1)) = 0
        _BoilScale ("Boil Cell Scale", Float) = 5
        _NormalStrength ("Normal Strength", Float) = 1
        _ShoreFoam ("Shoreline Foam", Range(0, 1)) = 1
        _RaggedEdge ("Ragged Edge (puddles)", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "LiquidForward"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            #include "VfxCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                float _Depth;
                half4 _Emission;
                half4 _FoamColor;
                float _Refraction;
                float _Smoothness;
                float _Swell;
                float _CenterRipples;
                float _RippleFreq;
                float _RippleSpeed;
                float _Rain;
                float _RainScale;
                float _Boil;
                float _BoilScale;
                float _NormalStrength;
                float _ShoreFoam;
                float _RaggedEdge;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 local : TEXCOORD1;   // metres from the disc centre, world-aligned
                float rn : TEXCOORD4;       // 0 centre .. 1 rim of the unit disc mesh
                float eyeDepth : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.local = o.positionWS.xz - TransformObjectToWorld(float3(0, 0, 0)).xz;
                o.rn = length(v.positionOS.xz);
                o.eyeDepth = -TransformWorldToView(o.positionWS).z;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // Returns (height, foam).
            float2 Field(float2 p)
            {
                float t = _Time.y;
                float h = (Fbm2D(p * 1.7 + t * 0.25) - 0.5) * 0.05 * _Swell;
                float foam = 0.0;

                float r = length(p);
                h += sin(r * _RippleFreq - t * _RippleSpeed * 6.2831) * 0.012 * exp(-r * 0.9) * _CenterRipples;

                // Raindrop rings: one drop per cell, each on its own clock.
                float2 cell = floor(p / _RainScale);
                float2 f = p / _RainScale - cell;
                float rnd = Hash21(cell);
                float phase = frac(t * 0.9 + rnd);
                float2 c = float2(Hash21(cell + 3.1), Hash21(cell + 7.4)) * 0.6 + 0.2;
                float dd = length(f - c);
                float ringR = phase * 0.55;
                h += sin((dd - ringR) * 60.0) * exp(-(dd - ringR) * (dd - ringR) * 144.0) * (1.0 - phase) * 0.012 * _Rain;

                // Boiling: Voronoi cells bulge up and foam at their borders.
                float2 vor = Voronoi3D(float3(p * _BoilScale, t * 0.6), t * 1.3);
                h += (1.0 - saturate(vor.x)) * (1.0 - saturate(vor.x)) * 0.03 * _Boil;
                foam += (1.0 - smoothstep(0.0, 0.12, vor.y - vor.x)) * _Boil;
                return float2(h, foam);
            }

            half4 frag(Varyings i, bool isFront : SV_IsFrontFace) : SV_Target
            {
                // Puddles: eat into the rim with noise so the edge is irregular, not a perfect circle.
                clip(1.0 - i.rn - (Fbm2D(i.local * 1.3) * 0.55 + 0.02) * _RaggedEdge);

                const float e = 0.02;
                float2 c0 = Field(i.local);
                float hx = Field(i.local + float2(e, 0)).x;
                float hz = Field(i.local + float2(0, e)).x;
                float3 N = normalize(float3(-(hx - c0.x) / e * _NormalStrength, 1.0, -(hz - c0.x) / e * _NormalStrength));

                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float ndv = saturate(dot(N, V));
                float fresnel = 0.02 + 0.98 * pow(1.0 - ndv, 5.0);

                float2 suv = i.positionCS.xy / _ScaledScreenParams.xy;
                float2 ruv = suv + N.xz * _Refraction;
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(ruv), _ZBufferParams);
                if (sceneDepth < i.eyeDepth) { ruv = suv; sceneDepth = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams); }
                float thickness = max(sceneDepth - i.eyeDepth, 0.0);
                float absorb = exp(-thickness / max(_Depth, 1e-3));
                float3 refr = lerp(_DeepColor.rgb, SampleSceneColor(ruv) * _ShallowColor.rgb, absorb);

                float3 R = reflect(-V, N);
                float3 refl = GlossyEnvironmentReflection(R, i.positionWS, 1.0 - _Smoothness, 1.0, suv);

                Light light = GetMainLight();
                float3 H = normalize(light.direction + V);
                float spec = pow(saturate(dot(N, H)), 600.0) * 8.0;

                float shore = 1.0 - smoothstep(0.0, 0.06, thickness);
                float foam = saturate(c0.y + shore * 0.8 * _ShoreFoam);

                float3 col = lerp(refr, refl, fresnel) + light.color * spec;
                col += _Emission.rgb * (0.6 + 6.0 * c0.x + 0.4 * c0.y);
                col = lerp(col, _FoamColor.rgb, foam * 0.6);
                col = MixFog(col, i.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
