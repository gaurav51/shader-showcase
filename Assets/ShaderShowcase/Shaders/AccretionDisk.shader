// Accretion disk for the black hole: differential rotation (inner gas orbits
// faster), turbulent streaks, a temperature gradient from white-hot to deep
// orange, and relativistic Doppler beaming (the side moving toward you is brighter).
// Use with a flat annulus mesh (uv.x = angle 0..1, uv.y = radius 0 inner .. 1 outer).
Shader "ShaderShowcase/AccretionDisk"
{
    Properties
    {
        [HDR] _HotColor ("Inner (Hot) Color", Color) = (6, 5, 4.5, 1)
        [HDR] _WarmColor ("Mid Color", Color) = (5, 1.8, 0.4, 1)
        [HDR] _CoolColor ("Outer (Cool) Color", Color) = (1.2, 0.15, 0.05, 1)
        _Speed ("Orbit Speed", Float) = 1.2
        _Doppler ("Doppler Beaming", Range(0, 1)) = 0.7
        _Opacity ("Opacity", Range(0, 2)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Disk"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _HotColor;
                half4 _WarmColor;
                half4 _CoolColor;
                float _Speed;
                float _Doppler;
                float _Opacity;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 velocityWS : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                // Orbital velocity direction (counter-clockwise around local Y).
                o.velocityWS = TransformObjectToWorldDir(normalize(float3(-v.positionOS.z, 0, v.positionOS.x) + 1e-5));
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float r = i.uv.y;
                float angle = i.uv.x * 6.2831853;
                // Keplerian-ish: inner rings spin faster.
                float spin = _Time.y * _Speed / (0.35 + r);
                float a = angle + spin;
                float2 circle = float2(cos(a), sin(a));
                float streaks = Fbm3D(float3(circle * 2.5, r * 9.0));
                float fine = ValueNoise3D(float3(circle * 9.0, r * 40.0));
                float density = saturate(streaks * 1.3 - 0.2) * (0.6 + fine * 0.6);

                half3 color = lerp(_HotColor.rgb, _WarmColor.rgb, smoothstep(0.0, 0.35, r));
                color = lerp(color, _CoolColor.rgb, smoothstep(0.35, 1.0, r));

                // Doppler beaming: brighten gas moving toward the camera.
                float3 toCam = normalize(GetWorldSpaceViewDir(i.positionWS));
                float beam = 1.0 + dot(normalize(i.velocityWS), toCam) * _Doppler;

                float edge = smoothstep(0.0, 0.06, r) * smoothstep(1.0, 0.55, r);
                return half4(color * density * beam * edge * _Opacity, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
