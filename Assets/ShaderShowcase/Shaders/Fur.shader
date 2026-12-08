// Shell-texture fur: the mesh is baked as N stacked "shells" (uv1.x = shell 0..1).
// Each shell is pushed out along the normal; per-strand random heights clip it into
// tapered hairs. Gravity, wind and motion bend the strands (ShowcaseFurDynamics
// feeds in inertia, air drag and spin lag as the object moves), roots get
// occlusion, and a Kajiya-Kay style anisotropic highlight runs along the strands.
// Technique family: creature fur, carpets, moss and fuzzy stylised characters.
Shader "ShaderShowcase/Fur"
{
    Properties
    {
        _RootColor ("Root Color", Color) = (0.25, 0.08, 0.12, 1)
        _TipColor ("Tip Color", Color) = (1.0, 0.55, 0.65, 1)
        _PatternColor ("Pattern Color", Color) = (1.0, 0.92, 0.85, 1)
        _PatternScale ("Pattern (spots) Scale", Float) = 3
        _FurLength ("Fur Length", Range(0.01, 0.4)) = 0.16
        _Density ("Strand Density", Float) = 70
        _Thickness ("Strand Thickness", Range(0.1, 1.5)) = 1.15
        _Gravity ("Gravity", Range(0, 1)) = 0.35
        _WindStrength ("Wind / Ruffle", Range(0, 1)) = 0.25
        [HDR] _SpecColor ("Anisotropic Highlight", Color) = (0.6, 0.5, 0.5, 1)
        _SpecShift ("Highlight Shift", Range(-1, 1)) = 0.15
        _RimColor ("Rim Fuzz Color", Color) = (1.0, 0.8, 0.85, 1)
        _Stiffness ("Strand Stiffness", Range(0.2, 3)) = 1.2
        // Written per renderer by ShowcaseFurDynamics (world space).
        [HideInInspector] _FurInertia ("Motion Bend", Vector) = (0, 0, 0, 0)
        [HideInInspector] _FurSpin ("Spin Lag", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "ShowcaseNoise.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _RootColor;
            half4 _TipColor;
            half4 _PatternColor;
            float _PatternScale;
            float _FurLength;
            float _Density;
            float _Thickness;
            float _Gravity;
            float _WindStrength;
            half4 _SpecColor;
            float _SpecShift;
            half4 _RimColor;
            float _Stiffness;
            float4 _FurInertia;
            float4 _FurSpin;
        CBUFFER_END

        struct FurAttributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 tangentOS : TANGENT;
            float2 uv : TEXCOORD0;
            float2 shell : TEXCOORD1;
        };

        float3 FurWorldPosition(FurAttributes v, out float3 normalWS)
        {
            float h = v.shell.x;
            normalWS = TransformObjectToWorldNormal(v.normalOS);
            float3 rootWS = TransformObjectToWorld(v.positionOS.xyz);
            float3 centerWS = TransformObjectToWorld(float3(0, 0, 0));

            // A travelling ruffle.
            float t = _Time.y;
            float ruffle = ValueNoise3D(rootWS * 3.0 + float3(t * 0.8, 0, t * 0.5)) - 0.5;
            float3 wind = float3(ruffle, 0, sin(t * 1.7 + rootWS.y * 4.0) * 0.5) * _WindStrength;

            // Everything the strands feel, in world space: gravity (always down, however
            // the object is turned), wind, and the inertia / drag of the object's motion.
            // Spinning drags each strand back against its own tangential velocity.
            float3 force = float3(0, -_Gravity, 0) + wind + _FurInertia.xyz
                         - cross(_FurSpin.xyz, rootWS - centerWS);
            float forceLen = length(force);
            force *= forceLen > 4.0 ? 4.0 / forceLen : 1.0;

            // The part across the skin bends the strand (more toward the tip); the part
            // along the normal squashes it into the skin or stretches it out.
            // N + tangent is never shorter than 1, so the normalize is always safe.
            float along = dot(force, normalWS);
            float3 across = force - normalWS * along;
            float3 dir = normalize(normalWS + across * (h / _Stiffness));
            float len = _FurLength * clamp(1.0 + along * 0.3 / _Stiffness, 0.55, 1.35);
            return rootWS + dir * (len * h);
        }

        // Returns how much of this shell survives at this uv (<0 = clip).
        float FurMask(float2 uv, float h)
        {
            float2 cells = uv * float2(2.0, 1.0) * _Density;
            float2 id = floor(cells);
            float2 local = frac(cells) * 2.0 - 1.0;
            float rnd = Hash21(id);
            float strandHeight = lerp(0.55, 1.0, rnd);
            // Tapered strand: radius shrinks with height.
            float radius = _Thickness * (1.0 - h / strandHeight);
            // Innermost shell is solid skin; others keep only the strand cross-section.
            return h < 0.02 ? 1.0 : radius - length(local);
        }
        ENDHLSL

        Pass
        {
            Name "FurForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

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
                float3 tangentWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float shell : TEXCOORD4;
                float3 positionOS : TEXCOORD5;
                float fogFactor : TEXCOORD6;
            };

            Varyings vert(FurAttributes v)
            {
                Varyings o;
                float3 n;
                o.positionWS = FurWorldPosition(v, n);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = n;
                o.tangentWS = TransformObjectToWorldDir(v.tangentOS.xyz);
                o.uv = v.uv;
                o.shell = v.shell.x;
                o.positionOS = v.positionOS.xyz;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float h = i.shell;
                clip(FurMask(i.uv, h));

                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float shadow = lerp(0.4, 1.0, light.shadowAttenuation);

                // Coat pattern (soft spots) in object space.
                float spots = smoothstep(0.55, 0.62, Fbm3D(i.positionOS * _PatternScale));
                half3 tip = lerp(_TipColor.rgb, _PatternColor.rgb, spots);
                half3 albedo = lerp(_RootColor.rgb, tip, smoothstep(0.0, 0.9, h));

                // Wrapped diffuse (fur scatters light) and self-occlusion toward the root.
                float wrap = saturate((dot(N, light.direction) + 0.5) / 1.5);
                float occlusion = lerp(0.25, 1.0, h);
                half3 color = albedo * (wrap * light.color * shadow + SampleSH(N) * 0.7) * occlusion;

                // Kajiya-Kay highlight along strand direction (shifted toward the normal).
                float3 T = normalize(N * _SpecShift + normalize(cross(N, normalize(i.tangentWS))));
                float3 H = normalize(light.direction + V);
                float TdotH = dot(T, H);
                float aniso = pow(sqrt(saturate(1.0 - TdotH * TdotH)), 80.0);
                color += _SpecColor.rgb * aniso * h * shadow * light.color;

                // Fuzzy silhouette.
                float rim = pow(1.0 - saturate(dot(N, V)), 3.0);
                color += _RimColor.rgb * rim * h * 0.5;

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
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float shell : TEXCOORD1; };
            Varyings vert(FurAttributes v)
            {
                Varyings o;
                float3 n;
                o.positionCS = ShowcaseShadowPositionCS(FurWorldPosition(v, n), n);
                o.uv = v.uv;
                o.shell = v.shell.x;
                return o;
            }
            half4 frag(Varyings i) : SV_Target { clip(FurMask(i.uv, i.shell)); return 0; }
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
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float shell : TEXCOORD1; };
            Varyings vert(FurAttributes v)
            {
                Varyings o;
                float3 n;
                o.positionCS = TransformWorldToHClip(FurWorldPosition(v, n));
                o.uv = v.uv;
                o.shell = v.shell.x;
                return o;
            }
            half4 frag(Varyings i) : SV_Target { clip(FurMask(i.uv, i.shell)); return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
