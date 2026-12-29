// Polished black floor. It is transparent: what shows through is the mirrored copy of the blocks.
Shader "Entropy/Floor"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "EntropyCommon.hlsl"

            struct Varyings { float4 posCS : SV_POSITION; float3 posWS : TEXCOORD0; };
            Varyings Vert(float4 posOS : POSITION)
            {
                Varyings o;
                o.posWS = TransformObjectToWorld(posOS.xyz);
                o.posCS = TransformWorldToHClip(o.posWS);
                return o;
            }

            float Lines(float x)
            {
                float w = fwidth(x) + 1e-4, d = abs(frac(x - 0.5) - 0.5);
                return (1.0 - smoothstep(0.012, 0.012 + w * 1.5, d)) * saturate(0.06 / w);
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float3 v = normalize(GetCameraPositionWS() - i.posWS), n = float3(0, 1, 0);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.posWS));
                float r = length(i.posWS.xz);

                float3 c = float3(0.030, 0.032, 0.042) * (sun.color * sun.shadowAttenuation * sun.direction.y + 0.35);
                float spokes = r > 3.0 ? Lines(atan2(i.posWS.z, i.posWS.x) * 24.0 / TWO_PI) : 0.0;
                float grid = max(Lines(r / 3.0), spokes * 0.7);
                c += grid * float3(0.018, 0.022, 0.034);
                c += GlowLight(i.posWS, n, 0.0) * (0.06 + grid * 0.12);

                // shock ring: a sharp front with a wake behind it, brightest where it crosses the engraving
                float d = distance(i.posWS.xz, _EntropyShock.xy) - _EntropyShock.z;
                float front = exp(-abs(d) * 2.2) + 0.35 * exp(min(d, 0.0) * 0.35) * step(d, 0.0);
                c += _EntropyGlowColor.rgb * front * _EntropyShock.w * (0.5 + grid * 2.5);

                float fresnel = pow(1.0 - saturate(v.y), 4.0);
                float alpha = lerp(0.64, 0.22, fresnel);
                float fog = Fog(i.posWS);
                float3 far = Backdrop(-v * float3(1, 0, 1));
                return float4(lerp(c / alpha * 0.8, far, fog), lerp(alpha, 1.0, fog));
            }
            ENDHLSL
        }
    }
}
