// Volcano cone: lit basalt with a cooling-crust crack network and lava rivers that pour down the
// flanks. Mesh contract: a lathe with uv.x = angle around (0..1) and uv.y = height (0 base .. 1 rim),
// inside of the crater included above _CraterStart. Rivers are channels in (angle, height) space
// that meander with noise; inside them a crust texture scrolls downhill and glows hotter near the
// crater. Crust cracks are Voronoi borders that glow faintly everywhere and brightly near rivers.
// Technique family: lava, magma veins, cooling metal, emissive flow maps.
Shader "VfxShowcase/VolcanoRock"
{
    Properties
    {
        _RockColor ("Rock Colour", Color) = (0.06, 0.05, 0.05, 1)
        [HDR] _LavaColor ("Lava Colour", Color) = (4, 0.9, 0.12, 1)
        [HDR] _HotColor ("Hot Lava Colour", Color) = (6, 3.2, 0.9, 1)
        _RiverCount ("River Count", Float) = 5
        _RiverWidth ("River Width", Range(0.01, 0.3)) = 0.09
        _FlowSpeed ("Flow Speed", Float) = 0.12
        _CrackScale ("Crack Scale", Float) = 9
        _CrackGlow ("Crack Glow", Range(0, 2)) = 0.35
        _Pulse ("Pulse", Range(0, 1)) = 0.3
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "../../ShaderShowcase/Shaders/ShowcaseNoise.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _RockColor;
            half4 _LavaColor;
            half4 _HotColor;
            float _RiverCount;
            float _RiverWidth;
            float _FlowSpeed;
            float _CrackScale;
            float _CrackGlow;
            float _Pulse;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "VolcanoForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.positionOS = v.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float h = i.uv.y;
                float t = _Time.y;

                // Rivers: periodic channels around the cone, meandering with height-driven noise.
                // Seam-free noise: sampled in object space rather than in the wrapping uv.x.
                float meander = (Fbm3D(i.positionOS * 0.9) - 0.5) * 0.9 + sin(h * 9.0) * 0.05;
                float a = i.uv.x * _RiverCount + meander;
                float dist = abs(frac(a) - 0.5) * 2.0;                       // 0 at channel centre
                float widen = lerp(0.5, 1.4, h);                              // rivers start wide at the rim
                float river = smoothstep(_RiverWidth * widen, _RiverWidth * widen * 0.35, dist);
                // Not every channel reaches the foot: each river dies out at its own height.
                float id = floor(a);
                float reach = lerp(0.05, 0.55, Hash11(id * 7.31));
                river *= smoothstep(reach, reach + 0.15, h);

                // Flowing crust inside the river: noise scrolled downhill (towards uv.y = 0).
                float crust = Fbm3D(float3(i.positionOS.x * 2.5, h * 10.0 + t * _FlowSpeed * 10.0, i.positionOS.z * 2.5));
                float lavaHeat = saturate(0.55 + h * 0.6 - crust * 0.7);
                float pulse = 1.0 + _Pulse * sin(t * 1.7 + h * 6.0 - i.uv.x * 3.0);

                // Cooling-crust cracks over the whole cone (Voronoi borders).
                float2 vor = Voronoi3D(i.positionOS * _CrackScale, 0.0);
                float crack = 1.0 - smoothstep(0.0, 0.08, vor.y - vor.x);
                float nearRiver = smoothstep(_RiverWidth * 4.0, 0.0, dist) * smoothstep(reach - 0.1, reach + 0.2, h);
                float crackGlow = crack * (_CrackGlow * 0.25 + nearRiver * _CrackGlow) * (0.3 + h);

                // Lit basalt.
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float ndl = saturate(dot(N, light.direction));
                float rough = 0.8 + 0.4 * ValueNoise3D(i.positionOS * 14.0);
                float3 rock = _RockColor.rgb * rough * (light.color * ndl * light.shadowAttenuation + SampleSH(N));

                float3 lava = lerp(_LavaColor.rgb, _HotColor.rgb, lavaHeat * lavaHeat) * (0.25 + lavaHeat) * pulse;
                float3 col = lerp(rock, lava, river);
                col += _LavaColor.rgb * crackGlow * (1.0 - river);
                // Crater rim glows from the lake below.
                col += _HotColor.rgb * pow(saturate((h - 0.9) / 0.1), 3.0) * 0.4 * pulse;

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

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            float4 vert(Attributes v) : SV_POSITION
            {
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
                return cs;
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
