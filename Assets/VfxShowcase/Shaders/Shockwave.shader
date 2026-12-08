// Screen-space shockwave ring for particle systems.
// Samples the camera opaque texture with a radial offset concentrated in a ring that
// thins as the particle ages; R, G and B are offset by different amounts for a chromatic
// fringe. A hot rim glow rides on the front of the ring. Use with size-over-lifetime to
// make it expand, and horizontal or billboard alignment for ground or air blasts.
// Technique family: explosion blast waves, ground slams, sonic booms, teleport pops.
Shader "VfxShowcase/Shockwave"
{
    Properties
    {
        _Strength ("Distortion Strength", Range(0, 0.2)) = 0.06
        _RingRadius ("Ring Radius", Range(0.2, 0.95)) = 0.72
        _WidthStart ("Ring Width at Birth", Range(0.02, 0.6)) = 0.3
        _WidthEnd ("Ring Width at Death", Range(0.01, 0.4)) = 0.06
        _Chromatic ("Chromatic Split", Range(0, 1)) = 0.35
        [HDR] _RimColor ("Rim Glow", Color) = (2, 1, 0.5, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "ShockwaveForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex ParticleVert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "VfxCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Strength;
                float _RingRadius;
                float _WidthStart;
                float _WidthEnd;
                float _Chromatic;
                half4 _RimColor;
            CBUFFER_END

            half4 frag(ParticleVaryings i) : SV_Target
            {
                float2 p = i.uvAgeRand.xy * 2.0 - 1.0;
                float age = i.uvAgeRand.z;
                float d = length(p);
                float2 dir = p / max(d, 1e-4);

                float width = lerp(_WidthStart, _WidthEnd, age);
                float x = (d - _RingRadius) / width;               // <0 inside, >0 outside the ring
                float ring = saturate(1.0 - abs(x));
                ring = ring * ring * (3.0 - 2.0 * ring);
                float front = saturate(1.0 - abs(x - 0.4) * 1.6);   // bright leading edge

                float life = (1.0 - age) * i.color.a;
                float strength = ring * _Strength * life;
                // Push outward on the outside of the ring, inward on the inside: a lens bump.
                float2 offset = dir * strength * sign(x + 1e-3) * -1.0;
                offset.y *= _ScaledScreenParams.x / _ScaledScreenParams.y;

                float2 suv = i.positionCS.xy / _ScaledScreenParams.xy;
                float3 col;
                col.r = SampleSceneColor(suv + offset * (1.0 + _Chromatic)).r;
                col.g = SampleSceneColor(suv + offset).g;
                col.b = SampleSceneColor(suv + offset * (1.0 - _Chromatic)).b;

                col += _RimColor.rgb * i.color.rgb * front * front * life;
                float alpha = saturate(ring * 3.0) * saturate(life * 4.0);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
