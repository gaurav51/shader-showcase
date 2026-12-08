// Gravitational lens for a black hole, drawn on a camera-facing quad (billboarded in the vertex shader).
// Each pixel is treated as an image-plane angle theta from the hole; the thin point-mass lens
// equation  beta = theta - thetaE^2 / theta  gives the source position, which is projected back to
// the screen and sampled from the opaque texture. Inside the Einstein radius beta flips sign, so the
// far side of the sky appears as a mirrored ring around the shadow. A thin, Doppler-boosted photon
// ring hugs the black shadow. The lens fades to the identity at the quad edge, so there is no seam.
// Technique family: black holes, wormholes, portals and other space-bending effects.
Shader "VfxShowcase/GravLens"
{
    Properties
    {
        _Shadow ("Shadow Radius (fraction of quad)", Range(0.02, 0.5)) = 0.17
        _Einstein ("Einstein Radius (fraction of quad)", Range(0.02, 0.6)) = 0.3
        [HDR] _RingColor ("Photon Ring", Color) = (3, 1.9, 1.1, 1)
        _RingWidth ("Photon Ring Width", Range(0.002, 0.08)) = 0.012
        _Doppler ("Ring Doppler Asymmetry", Range(0, 1)) = 0.6
        _CameraOffset ("Pull Toward Camera (m)", Float) = 1.2
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-60" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "DisableBatching" = "True" }

        Pass
        {
            Name "LensForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Shadow;
                float _Einstein;
                half4 _RingColor;
                float _RingWidth;
                float _Doppler;
                float _CameraOffset;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;          // -1..1 across the quad
                float3 centerVS : TEXCOORD1;    // true centre of the hole in view space
                float halfSize : TEXCOORD2;     // quad half-size in metres
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 centerWS = TransformObjectToWorld(float3(0, 0, 0));
                float scale = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
                float3 centerVS = TransformWorldToView(centerWS);
                float3 posVS = centerVS + float3(v.positionOS.xy * scale, 0);
                // Draw the quad a little in front of the event-horizon sphere so it is not depth-clipped by it.
                posVS += normalize(-centerVS) * _CameraOffset;
                o.positionCS = TransformWViewToHClip(posVS);
                o.uv = v.positionOS.xy * 2.0;
                o.centerVS = centerVS;
                o.halfSize = scale * 0.5;
                return o;
            }

            float2 ViewToScreenUV(float3 pVS)
            {
                float4 cs = TransformWViewToHClip(pVS);
                // Same convention as ComputeScreenPos, which matches SampleSceneColor.
                float2 ndc = cs.xy / cs.w;
                return float2(ndc.x, ndc.y * _ProjectionParams.x) * 0.5 + 0.5;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float r = length(i.uv);
                if (r > 1.0) discard;
                float2 dir = i.uv / max(r, 1e-4);

                // Thin point-mass lens. beta < 0 means the image comes from the opposite side.
                float beta = r - (_Einstein * _Einstein) / max(r, 1e-3);
                float w = smoothstep(1.0, 0.55, r);                 // identity at the rim
                float2 src = lerp(i.uv, dir * beta, w);

                float3 pVS = i.centerVS + float3(src * i.halfSize, 0);
                float3 scene = SampleSceneColor(ViewToScreenUV(pVS));

                // Slight blue-shifted brightening of the lensed sky close to the hole.
                scene *= 1.0 + 0.6 * w * smoothstep(_Einstein * 1.6, _Shadow, r);

                // Photon ring: thin, brighter on the approaching (left) side.
                float ringR = _Shadow * 1.06;
                float x0 = (r - ringR) / _RingWidth;
                float x1 = (r - ringR * 1.12) / (_RingWidth * 3.0);
                float ring = exp(-x0 * x0) + 0.35 * exp(-x1 * x1);
                float doppler = 1.0 + _Doppler * (-dir.x);
                float3 col = scene + _RingColor.rgb * ring * doppler;

                // Event-horizon shadow.
                float shadow = smoothstep(_Shadow, _Shadow * 0.92, r);
                col *= 1.0 - shadow;

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
