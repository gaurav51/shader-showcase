// Swirling rift portal on a quad. In polar coordinates the angle is twisted by 1/r and by time, so
// noise sampled there forms spiral arms that wind into the centre. Inside, a tunnel of stars streams
// towards a bright singularity (stars are hashed cells in (log r, angle) space, which is exactly the
// view down a tube). The rim is a hot, flickering ring; outside it the scene behind is resampled
// with a swirling offset so the portal visibly drags the world around it.
// Technique family: portals, vortices, summoning gates, warp tunnels, whirlpools.
Shader "VfxShowcase/VortexPortal"
{
    Properties
    {
        [HDR] _ArmColor ("Spiral Arm Colour", Color) = (0.8, 0.25, 2.8, 1)
        [HDR] _ArmColor2 ("Spiral Arm Colour 2", Color) = (0.2, 1.4, 2.6, 1)
        [HDR] _RimColor ("Rim Colour", Color) = (2.2, 1.6, 4.5, 1)
        [HDR] _CoreColor ("Core Colour", Color) = (5, 4, 6, 1)
        _VoidColor ("Void Colour", Color) = (0.01, 0.0, 0.04, 1)
        _PortalRadius ("Portal Radius (0..1 of quad half-size)", Range(0.2, 0.95)) = 0.72
        _Twist ("Twist", Float) = 2.2
        _SpinSpeed ("Spin Speed", Float) = 0.9
        _Arms ("Arm Count", Float) = 3
        _Distortion ("Outside Distortion", Range(0, 0.1)) = 0.035
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-50" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "PortalForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "../../ShaderShowcase/Shaders/ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ArmColor;
                half4 _ArmColor2;
                half4 _RimColor;
                half4 _CoreColor;
                half4 _VoidColor;
                float _PortalRadius;
                float _Twist;
                float _SpinSpeed;
                float _Arms;
                float _Distortion;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float fogFactor : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv * 2.0 - 1.0;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float r = length(i.uv);
                if (r > 1.0) discard;
                float ang = atan2(i.uv.y, i.uv.x);
                float rn = r / _PortalRadius;                    // 1 at the rim

                // ---- Outside: swirl-drag the scene behind ----
                float2 screenUV = i.positionCS.xy / _ScaledScreenParams.xy;
                float outside = smoothstep(1.0, 1.08, rn);
                float drag = _Distortion * smoothstep(1.0 / _PortalRadius, 1.0, rn) * outside;
                float2 tangent = float2(-i.uv.y, i.uv.x) / max(r, 1e-3);
                float3 scene = SampleSceneColor(screenUV + tangent * drag * (1.0 + 0.3 * sin(t * 2.0 + r * 9.0)) - i.uv * drag * 0.4);
                float halo = exp(-max(rn - 1.0, 0.0) * 9.0);

                // ---- Inside: spiral arms + star tunnel ----
                float swirlAng = ang + _Twist / max(rn, 0.08) + t * _SpinSpeed;
                float2 sw = float2(cos(swirlAng), sin(swirlAng)) * rn;
                float arms = 0.5 + 0.5 * cos(swirlAng * _Arms + Fbm2D(sw * 3.0) * 4.0);
                arms = pow(arms, 3.0);
                float wisps = Fbm2D(sw * 6.0 + t * 0.2);
                float armMix = 0.5 + 0.5 * sin(swirlAng * 1.3 + t * 0.4);

                // Star tunnel: cells in (log r, angle) scroll inwards.
                float lr = log(max(rn, 1e-3)) * 2.2 + t * 0.9;
                float2 cell = float2(lr * 3.0, (ang + t * 0.15) / 6.2831 * 28.0);
                float2 ci = floor(cell);
                float2 cf = frac(cell) - 0.5;
                float h = Hash21(ci);
                float2 off = float2(Hash21(ci + 3.1), Hash21(ci + 7.7)) - 0.5;
                float star = step(0.82, h) * exp(-dot(cf - off * 0.6, cf - off * 0.6) * 90.0) * smoothstep(0.05, 0.4, rn);

                float core = exp(-rn * 6.0);
                float3 inside = _VoidColor.rgb;
                inside += lerp(_ArmColor.rgb, _ArmColor2.rgb, armMix) * arms * (0.4 + wisps) * smoothstep(0.05, 0.6, rn);
                inside += _CoreColor.rgb * (core * 0.9 + star * 1.5);

                // ---- Rim ring ----
                float flick = 0.8 + 0.2 * ValueNoise2D(float2(ang * 6.0, t * 8.0));
                float rim = exp(-abs(rn - 1.0) * 28.0) * flick;
                float rimOuter = exp(-max(rn - 1.0, 0.0) * 14.0) * step(1.0, rn) * 0.5;

                // Fog only the portal's own light; the resampled scene is already fogged.
                inside = MixFogColor(inside, float3(0, 0, 0), i.fogFactor);
                float3 col = lerp(inside, scene, outside);
                col += _RimColor.rgb * (rim * 1.6 + rimOuter * 0.4) + _ArmColor.rgb * halo * outside * 0.15;
                // Fade the distortion out before the quad edge so the card never shows.
                float edgeFade = smoothstep(1.0, 0.85, r);
                float alpha = lerp(edgeFade, 1.0, 1.0 - outside);
                col *= lerp(alpha, 1.0, 1.0 - outside);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
