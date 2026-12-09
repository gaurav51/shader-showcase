// Shockwave distortion. Each wave is a ring whose radial displacement follows the derivative of
// a gaussian (pushes pixels out ahead of the front, pulls them in behind), so the texture
// visibly bulges. R, G and B are sampled with slightly different strengths for a chromatic
// fringe and the wavefront gets a bright rim. One wave pulses from the centre on a timer;
// clicking fires another from the click point.
Shader "Shader2D/Shockwave 2D"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        _MainTex ("Texture", 2D) = "white" {}
        _Strength ("Distortion Strength", Range(0, 0.2)) = 0.06
        _Width ("Ring Width", Range(0.01, 0.3)) = 0.08
        _Speed ("Ring Speed (UV/s)", Float) = 0.6
        _Period ("Auto Wave Period (s)", Float) = 2.4
        _Chromatic ("Chromatic Split", Range(0, 1)) = 0.35
        [HDR] _RimColor ("Rim Colour", Color) = (1.4, 1.6, 2.2, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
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
                float _Strength;
                float _Width;
                float _Speed;
                float _Period;
                float _Chromatic;
                half4 _RimColor;
            CBUFFER_END

            // Adds one wave's displacement; returns the rim intensity.
            float Wave(float2 uv, float2 center, float age, float life, inout float2 offset)
            {
                float2 d = uv - center;
                float dist = length(d);
                float x = (dist - age * _Speed) / _Width;
                float fade = saturate(1.0 - age / life);
                fade *= fade * smoothstep(0.0, 0.08, age);
                float profile = -x * exp(-x * x) * 2.0;         // derivative of a gaussian
                offset += (d / max(dist, 1e-4)) * profile * _Strength * fade;
                return exp(-x * x * 4.0) * fade;
            }

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _Time.y;
                float2 offset = 0;
                float rim = 0;
                rim += Wave(uv, float2(0.5, 0.5), fmod(t, _Period), _Period * 0.9, offset);
                float clickLife = 1.6;
                if (_Click.w > 0.5)
                    rim += Wave(uv, _Click.xy, _Click.z, clickLife, offset) * 1.3;

                float2 tuv = uv * _MainTex_ST.xy + _MainTex_ST.zw;
                float r = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, tuv - offset * (1.0 + _Chromatic)).r;
                float g = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, tuv - offset).g;
                float b = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, tuv - offset * (1.0 - _Chromatic)).b;
                float3 col = float3(r, g, b);
                col *= 1.0 + rim * 0.2;
                col += _RimColor.rgb * rim * 0.35;
                return half4(col * i.color.rgb, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
