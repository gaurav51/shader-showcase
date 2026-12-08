// Anime-style sword slash for crescent mesh particles (uv.x along the arc 0 = tail .. 1 = head,
// uv.y across 0 = inner .. 1 = outer edge). Over the particle's life the head sweeps along the
// arc and the tail chases it. The crescent is thick mid-arc and razor thin at both tips, with a
// white-hot cutting edge on the outside, streaky noise dragged along the swing and a fade-out.
// Technique family: melee swings, claw swipes, wind blades, dash trails.
Shader "VfxShowcase/SlashArc"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1.5, 0.5, 3, 1)
        _EdgeBoost ("Edge Boost", Float) = 3
        _Thickness ("Max Thickness", Range(0.1, 1)) = 0.75
        _SweepSpeed ("Sweep Speed", Float) = 3.2
        _TailDelay ("Tail Delay", Range(0, 0.8)) = 0.18
        _Streaks ("Streak Amount", Range(0, 1)) = 0.6
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "SlashForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "VfxCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _EdgeBoost;
                float _Thickness;
                float _SweepSpeed;
                float _TailDelay;
                float _Streaks;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float4 uvAgeRand : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float4 uvAgeRand : TEXCOORD0; float fogFactor : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uvAgeRand = v.uvAgeRand;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float u = i.uvAgeRand.x;
                float v = i.uvAgeRand.y;
                float age = i.uvAgeRand.z;
                float rnd = i.uvAgeRand.w;

                // Sweep: head runs ahead, tail follows.
                float head = age * _SweepSpeed;
                float tail = (age - _TailDelay) * _SweepSpeed * 0.8;
                float along = smoothstep(tail, tail + 0.25, u) * (1.0 - smoothstep(head - 0.04, head, u));

                // Crescent profile: thickest mid-arc, thin at the tips, measured in from the outer edge.
                float w = _Thickness * pow(saturate(sin(u * PI)), 0.8);
                float a = saturate((v - (1.0 - w)) / max(w, 1e-3));      // 0 inner edge of crescent .. 1 outer edge
                float inside = step(1.0 - w, v);
                float body = pow(a, 1.6) * inside;
                float edge = pow(a, 10.0) * inside;

                float n = ValueNoise2D(float2(u * 16.0 - age * 10.0, v * 26.0 + rnd * 40.0));
                body *= lerp(1.0, 0.35 + 1.3 * n, _Streaks);

                float fade = 1.0 - smoothstep(0.55, 1.0, age);
                float3 tint = _Color.rgb * i.color.rgb;
                float3 col = tint * (body * 0.9 + edge * _EdgeBoost) + edge * edge * 2.0;
                col *= along * fade * i.color.a;
                col = MixFogColor(col, float3(0, 0, 0), i.fogFactor);
                return half4(col, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
