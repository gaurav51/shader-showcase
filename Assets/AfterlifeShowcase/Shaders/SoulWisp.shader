// Wandering souls: additive particles with a hot core, a soft halo and a flickering heart,
// tinted by the particle colour (the rig shifts it to suit each realm).
Shader "Afterlife/Soul Wisp"
{
    Properties
    {
        _Intensity ("Intensity", Float) = 2.5
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "AfterlifeCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Intensity;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; float seed : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.uv = v.uv;
                o.color = v.color;
                o.seed = Hash13(floor(ws * 3.0));
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float r2 = dot(p, p);
                float flicker = 0.75 + 0.25 * sin(AL_TIME * 9.0 + i.seed * 40.0);
                float core = exp(-r2 * 28.0) * 2.0;
                float halo = exp(-r2 * 4.0) * 0.35;
                float3 col = i.color.rgb * (core * flicker + halo) + core * 0.6;
                col *= i.color.a * _Intensity * (1.0 + AL_PULSE);
                col *= saturate(1.0 - r2);
                return half4(col, 0);
            }
            ENDHLSL
        }
    }
}
