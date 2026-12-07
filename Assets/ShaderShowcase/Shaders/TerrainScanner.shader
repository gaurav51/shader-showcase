// Topographic scanner: a pulse expands across the terrain; everything behind the
// wavefront is "revealed" with glowing contour lines, a survey grid and pinging
// points of interest, which then fade until the next pulse.
// Technique family: sci-fi scanner / detective-vision / survey modes in exploration games.
// Use with a terrain mesh whose object-space Y is height; the circle is centred on the origin.
Shader "ShaderShowcase/TerrainScanner"
{
    Properties
    {
        _LowColor ("Low Ground", Color) = (0.1, 0.13, 0.2, 1)
        _HighColor ("High Ground", Color) = (0.36, 0.4, 0.46, 1)
        [HDR] _ContourColor ("Contour Color", Color) = (0.2, 1.6, 1.4, 1)
        [HDR] _GridColor ("Grid Color", Color) = (0.2, 0.6, 1.4, 1)
        [HDR] _FrontColor ("Wavefront Color", Color) = (1.2, 2.2, 2.0, 1)
        [HDR] _PingColor ("Ping Color", Color) = (4, 1.2, 0.4, 1)
        _ContourDensity ("Contour Density", Float) = 28
        _GridDensity ("Grid Density", Float) = 6
        _Radius ("Terrain Radius", Float) = 1.6
        _Period ("Pulse Period (s)", Float) = 3.5
        _Trail ("Reveal Trail Length", Float) = 1.4
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _LowColor;
            half4 _HighColor;
            half4 _ContourColor;
            half4 _GridColor;
            half4 _FrontColor;
            half4 _PingColor;
            float _ContourDensity;
            float _GridDensity;
            float _Radius;
            float _Period;
            float _Trail;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ScannerForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ShowcaseNoise.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.positionOS = v.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            float AALine(float x, float width)
            {
                float d = abs(frac(x - 0.5) - 0.5);
                float w = fwidth(x) * width;
                return 1.0 - smoothstep(w * 0.5, w * 1.5, d);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 p = i.positionOS;
                float dist = length(p.xz);
                clip(_Radius - dist);

                float3 N = normalize(i.normalWS);
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float height01 = saturate(p.y / 0.6);
                half3 ground = lerp(_LowColor.rgb, _HighColor.rgb, height01);
                half3 color = ground * (saturate(dot(N, light.direction)) * light.shadowAttenuation * light.color + SampleSH(N) * 0.6);

                // Pulse timing.
                float phase = frac(_Time.y / _Period);
                float front = phase * (_Radius + _Trail);
                float behind = front - dist;                       // >0 once revealed
                float reveal = saturate(1.0 - behind / _Trail) * step(0.0, behind);
                float wave = exp(-pow(behind * 22.0, 2.0));

                float contour = AALine(p.y * _ContourDensity, 1.2);
                float majorContour = AALine(p.y * _ContourDensity / 5.0, 2.0);
                float grid = max(AALine(p.x * _GridDensity, 1.0), AALine(p.z * _GridDensity, 1.0));

                // Points of interest: random cells ping when the wave passes.
                float2 cell = floor(p.xz * 3.0);
                float poi = step(0.9, Hash21(cell));
                float2 cellCentre = (cell + 0.5) / 3.0;
                float poiDist = length(p.xz - cellCentre);
                float poiRing = poi * reveal * (1.0 - smoothstep(0.02, 0.05, abs(poiDist - (1.0 - reveal) * 0.15)));
                float poiDot = poi * reveal * (1.0 - smoothstep(0.015, 0.03, poiDist));

                color += _ContourColor.rgb * (contour * 0.5 + majorContour) * reveal;
                color += _GridColor.rgb * grid * reveal * 0.35;
                color += _FrontColor.rgb * wave * (0.35 + contour * 0.5);
                color += _PingColor.rgb * (poiRing + poiDot);

                // Rim glow at the terrain edge.
                color += _GridColor.rgb * smoothstep(_Radius - 0.04, _Radius, dist) * 0.8;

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
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionOS : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = ShowcaseShadowPositionCS(TransformObjectToWorld(v.positionOS.xyz), TransformObjectToWorldNormal(v.normalOS));
                o.positionOS = v.positionOS.xyz;
                return o;
            }
            half4 frag(Varyings i) : SV_Target { clip(_Radius - length(i.positionOS.xz)); return 0; }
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
    }
    FallBack Off
}
