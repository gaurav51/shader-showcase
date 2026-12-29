Shader "Vertigo/Sky"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "VertigoCommon.hlsl"
            struct Varyings { float4 posCS : SV_POSITION; float3 dir : TEXCOORD0; };
            Varyings Vert(float4 posOS : POSITION)
            {
                Varyings o;
                o.posCS = TransformObjectToHClip(posOS.xyz);
                o.dir = posOS.xyz;
                return o;
            }
            float4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir), sun = _MainLightPosition.xyz;
                float3 c = SkyColor(d);
                float s = dot(d, sun);
                c += float3(1.0, 0.82, 0.6) * (smoothstep(0.9988, 0.9992, s) * 9.0);

                // two layers of high cirrus, lit from the sun side
                if (d.y > 0.01)
                {
                    float2 p = d.xz / (d.y + 0.12);
                    float streak = Fbm(p * float2(0.9, 2.6) + float2(_Time.y * 0.006, 0) + Fbm(p * 1.3, 3) * 0.8, 5);
                    float puff = Fbm(p * 1.7 - float2(_Time.y * 0.01, 3.0), 5);
                    float a = (smoothstep(0.48, 0.80, streak) * 0.55 + smoothstep(0.56, 0.78, puff) * 0.35) * smoothstep(0.01, 0.18, d.y);
                    c = lerp(c, lerp(float3(0.86, 0.80, 0.86), float3(1.15, 0.86, 0.66), saturate(s * 0.5 + 0.5)), a);
                }
                return float4(c + (InterleavedGradientNoise(i.posCS.xy, 0) - 0.5) / 255.0, 1);
            }
            ENDHLSL
        }
    }
}
