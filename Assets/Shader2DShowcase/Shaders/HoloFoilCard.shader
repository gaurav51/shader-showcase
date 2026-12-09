// Holographic foil trading card. A tilt vector (from the pointer, or a slow idle wobble) shifts
// a rainbow along a diagonal, broken up by a fine diamond emboss and fbm, as thin-film foil
// does. The foil is strongest on the frame and in the dark parts of the art, a specular glare
// band slides across with the tilt and glitter cells flash when their random facet lines up.
Shader "Shader2D/Holo Foil Card"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        _MainTex ("Card Art", 2D) = "white" {}
        _FoilStrength ("Foil Strength", Range(0, 2)) = 0.75
        _FoilScale ("Foil Bands", Float) = 2.2
        _Diamond ("Diamond Pattern Density", Float) = 26
        _Glitter ("Glitter", Range(0, 3)) = 1.4
        _Glare ("Glare", Range(0, 2)) = 0.45
        _FrameWidth ("Frame Width (UV)", Range(0, 0.2)) = 0.07
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert2D
            #pragma fragment frag
            #include "Shader2DCommon.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                SHADER2D_POINTER_PROPS
                float4 _MainTex_ST;
                float _FoilStrength;
                float _FoilScale;
                float _Diamond;
                float _Glitter;
                float _Glare;
                float _FrameWidth;
            CBUFFER_END

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 uv = i.uv;
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv) * i.color;
                float t = _Time.y;
                float2 tilt = lerp(float2(sin(t * 0.55), cos(t * 0.4)) * 0.45, (_Pointer.xy - 0.5) * 2.0, _Pointer.z);

                // Diamond emboss pattern -> facet normal offset.
                float2 dg = uv * _Diamond;
                float2 df = abs(frac(dg) - 0.5);
                float diamond = df.x + df.y;
                float2 facet = (frac(dg) - 0.5) * 2.0;

                float n = Fbm(uv * 5.0, 3);
                float phase = (uv.x * 0.8 + uv.y) * _FoilScale + dot(tilt, float2(1.3, 0.9)) + n * 0.6 + diamond * 0.15;
                float3 foil = Rainbow(phase) * 1.25;

                // Where foil shows: frame + dark art + stars pattern.
                float2 e = min(uv, 1.0 - uv);
                float frame = 1.0 - smoothstep(_FrameWidth - 0.005, _FrameWidth + 0.005, min(e.x, e.y));
                float lum = Luma(tex.rgb);
                float foilMask = saturate(frame + (1.0 - smoothstep(0.02, 0.2, lum)) * 0.45);
                // Viewing angle makes the foil fade in and out.
                float angleGain = 0.55 + 0.45 * sin(dot(tilt, float2(2.0, 1.4)) + uv.y * 3.0);

                float3 rgb = tex.rgb;
                float k = foilMask * _FoilStrength * angleGain;
                rgb = lerp(rgb, rgb * 0.35 + foil * 0.7, k * 0.8);
                rgb += foil * 0.04 * _FoilStrength; // faint sheen everywhere

                // Glare band.
                float band = dot(uv - 0.5, normalize(float2(1.0, 0.7))) - tilt.x * 0.45 - tilt.y * 0.2;
                rgb += exp(-band * band * 140.0) * _Glare * (0.5 + 0.5 * foilMask);

                // Glitter: each cell flashes when its random facet faces the "light".
                float2 gg = uv * 70.0;
                float2 gc = floor(gg);
                float2 gh = Hash22(gc) * 2.0 - 1.0;
                float facing = saturate(1.0 - length(gh - tilt * 0.9) * 2.2);
                float gd = length(frac(gg) - 0.5);
                rgb += pow(facing, 6.0) * exp(-gd * gd * 30.0) * _Glitter * (0.4 + foilMask);

                return half4(rgb * tex.a, tex.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
