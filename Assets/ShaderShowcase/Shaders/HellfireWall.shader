// A wall of hellfire on an open tube: scrolling fbm flames that erode with height,
// mapped through a black-body style ramp (deep red -> orange -> yellow-white),
// with a second faster layer for licks. Additive and double-sided, so the far side
// of the ring shows through the near side.
// Technique family: fire walls, burning arenas and hell gates.
Shader "ShaderShowcase/HellfireWall"
{
    Properties
    {
        [HDR] _ColorLow ("Ember Color", Color) = (1.4, 0.08, 0.02, 1)
        [HDR] _ColorMid ("Flame Color", Color) = (3.0, 0.7, 0.08, 1)
        [HDR] _ColorHigh ("Hot Color", Color) = (4.0, 2.6, 0.9, 1)
        _Repeats ("Flame Columns", Float) = 10
        _Speed ("Rise Speed", Float) = 1.4
        _Height ("Flame Height Falloff", Range(0.2, 2)) = 1.0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "FireWallForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ColorLow;
                half4 _ColorMid;
                half4 _ColorHigh;
                float _Repeats;
                float _Speed;
                float _Height;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float fogFactor : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = v.positionOS.xyz;
                // Lick the top edge.
                p.y += sin(v.uv.x * 6.2831 * _Repeats * 0.5 + _Time.y * 3.0) * 0.04 * v.uv.y;
                o.positionCS = TransformObjectToHClip(p);
                o.uv = v.uv;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y * _Speed;
                // Sample 3D noise on a circle (cos/sin of the angle) so the ring has no seam.
                float ang = i.uv.x * 6.2831853;
                float k = _Repeats / 6.2831853;
                float3 q = float3(cos(ang) * k, i.uv.y * 1.6, sin(ang) * k);
                float n1 = Fbm3D(q - float3(0, t, 0));
                float n2 = Fbm3D(q * float3(2.3, 1.7, 2.3) - float3(0, t * 1.9, 0) + 4.1);
                float n = n1 * 0.65 + n2 * 0.45;

                float h = i.uv.y / _Height;
                float flame = saturate((n - h * 0.85 + 0.05) * 3.0);
                flame *= smoothstep(0.0, 0.08, i.uv.y);        // soft base

                half3 color = lerp(_ColorLow.rgb, _ColorMid.rgb, smoothstep(0.15, 0.55, flame));
                color = lerp(color, _ColorHigh.rgb, smoothstep(0.65, 1.0, flame));
                color *= flame;

                color = MixFogColor(color, half3(0, 0, 0), i.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
