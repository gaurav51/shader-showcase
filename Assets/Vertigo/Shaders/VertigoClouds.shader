Shader "Vertigo/Clouds"
{
    // A cloud sea on one big quad: a height field marched below the surface, lit by its own slope, soft against towers.
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-100" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "VertigoCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Varyings { float4 posCS : SV_POSITION; float3 posWS : TEXCOORD0; };
            Varyings Vert(float4 posOS : POSITION)
            {
                Varyings o;
                o.posWS = TransformObjectToWorld(posOS.xyz);
                o.posCS = TransformWorldToHClip(o.posWS);
                return o;
            }

            float Tops(float2 xz, int octaves)      // 0 deep .. 1 at the surface
            {
                float2 p = xz * 0.016 + _Time.y * float2(0.012, 0.005);
                float big = Noise(p * 0.45 + 3.0);
                float f = Fbm(p + Noise(p * 1.7 - _Time.y * 0.01) * 0.5, octaves);
                return saturate(f * 0.95 + big * 0.35 - 0.12);
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float3 ro = i.posWS, rd = normalize(i.posWS - _WorldSpaceCameraPos);
                float far = distance(i.posWS, _WorldSpaceCameraPos);
                float down = max(-rd.y, 0.02), reach = min(DECK_DEEP / down, 90.0), stepLen = reach / 16.0;
                float t = 0.0, h = 0.0, gap = 0.0, last = 0.0;
                for (int k = 0; k < 16; k++)
                {
                    float3 p = ro + rd * t;
                    h = Tops(p.xz, 4) * DECK_DEEP;
                    gap = (DECK_TOP - p.y) - (DECK_DEEP - h);       // > 0 once below the surface
                    if (gap > 0.0) { t -= stepLen * gap / max(gap - last, 1e-3); break; }
                    last = gap;
                    t += stepLen;
                }
                t = max(t, 0.0);
                float3 p = ro + rd * t, sun = _MainLightPosition.xyz;
                float a = Tops(p.xz, 5);
                float2 e = normalize(sun.xz) * 7.0;
                float toSun = Tops(p.xz + e, 4) - Tops(p.xz - e, 4);        // rising towards the sun means shaded
                float lit = saturate(0.58 - toSun * 1.9) * smoothstep(0.15, 0.85, a + 0.12);

                float3 c = lerp(float3(0.36, 0.42, 0.62), float3(1.18, 0.88, 0.72), lit);
                c += float3(1.0, 0.5, 0.2) * pow(saturate(dot(rd, sun)), 5.0) * 0.45 * a;      // silver lining
                c = lerp(c, SkyColor(normalize(float3(rd.x, 0.015, rd.z))), 1.0 - exp(-far * 0.0021));

                float scene = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.posCS)), _ZBufferParams);
                float eye = -TransformWorldToView(p).z;
                return float4(c, saturate((scene - eye) / 9.0));
            }
            ENDHLSL
        }
    }
}
