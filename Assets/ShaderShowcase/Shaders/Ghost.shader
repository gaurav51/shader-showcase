// Ghost. A plain lathed sheet-ghost made spectral: the vertex shader scallops the hem
// and swirls the lower body like a trailing tail; the surface is see-through except
// for a fresnel glow on the silhouette and wisps of 3D noise drifting up inside; the
// bottom dissolves into noise; and the whole thing breathes and occasionally blinks
// out. Eyes and mouth are carved in object space as dark ovals.
// Technique family: spirits, haunted enemies and spectral allies.
Shader "ShaderShowcase/Ghost"
{
    Properties
    {
        [HDR] _GlowColor ("Glow Color", Color) = (0.45, 1.6, 1.35, 1)
        _BodyColor ("Body Tint", Color) = (0.6, 0.9, 1.0, 1)
        _Height ("Mesh Height", Float) = 1.4
        _Sway ("Tail Sway", Range(0, 0.3)) = 0.1
        _Flicker ("Flicker", Range(0, 1)) = 0.6
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "GhostForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _GlowColor;
                half4 _BodyColor;
                float _Height;
                float _Sway;
                float _Flicker;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float t = _Time.y;
                float3 p = v.positionOS.xyz;
                float y01 = saturate(p.y / _Height);
                float ang = atan2(p.x, p.z);
                float low = 1.0 - smoothstep(0.0, 0.45, y01);
                // Ragged, rippling hem.
                p.y += sin(ang * 7.0 + t * 3.0) * 0.06 * (1.0 - smoothstep(0.0, 0.12, y01));
                // Tail swirls more the lower it is.
                p.x += sin(t * 1.7 + p.y * 4.0) * _Sway * low * low;
                p.z += cos(t * 1.3 + p.y * 3.0) * _Sway * 0.7 * low * low;
                // Slow breathing.
                p.xz *= 1.0 + sin(t * 2.0) * 0.03 * (1.0 - low);
                VertexPositionInputs pos = GetVertexPositionInputs(p);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionOS = v.positionOS.xyz;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            float Oval(float2 p, float2 c, float2 r)
            {
                return 1.0 - smoothstep(0.85, 1.0, length((p - c) / r));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float NdotV = abs(dot(N, V));
                float3 p = i.positionOS;
                float y01 = saturate(p.y / _Height);

                float fresnel = pow(1.0 - NdotV, 2.5);
                float wisps = Fbm3D(p * 3.0 + float3(0, -t * 0.6, t * 0.1));
                float body = 0.1 + smoothstep(0.35, 0.8, wisps) * 0.45;

                // Breathing glow and the occasional blink-out.
                float blink = smoothstep(0.78, 0.85, ValueNoise2D(float2(t * 0.7, 3.1)));
                float flick = lerp(1.0, (0.8 + 0.2 * sin(t * 11.0)) * (1.0 - blink * 0.75), _Flicker);

                // Bottom dissolves into wisps.
                float fade = smoothstep(0.0, 0.35, y01 + (wisps - 0.5) * 0.35);

                half3 color = (_GlowColor.rgb * fresnel * 1.6 + _BodyColor.rgb * body * _GlowColor.rgb * 0.6) * flick;
                float alpha = saturate(fresnel * 0.5 + body * 0.4) * flick;

                // Face on the front (-Z) side.
                float front = step(p.z, 0.0);
                float face = max(max(Oval(p.xy, float2(-0.11, _Height * 0.72), float2(0.055, 0.085)),
                                     Oval(p.xy, float2( 0.11, _Height * 0.72), float2(0.055, 0.085))),
                                 Oval(p.xy, float2(0.0, _Height * 0.57), float2(0.05, 0.07) * (1.0 + 0.25 * sin(t * 2.3)))) * front;
                color *= 1.0 - face;
                alpha = max(alpha, face * 0.92);

                color *= fade; alpha *= fade;
                color = MixFog(color, i.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
