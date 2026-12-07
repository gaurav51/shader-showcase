// Black hole: a camera-facing billboard that bends the scene behind it toward its
// centre (gravitational lensing via the opaque texture), an event horizon, a
// bright photon ring and an Einstein-ring flip close to the horizon.
// Pair with ShaderShowcase/AccretionDisk on a tilted ring.
// Technique family: space games, sci-fi set pieces, spell "singularity" effects.
// Needs URP Opaque Texture (enabled in this project). Use with a unit quad.
Shader "ShaderShowcase/BlackHole"
{
    Properties
    {
        _Horizon ("Event Horizon Radius (0-1 of quad)", Range(0.05, 0.5)) = 0.22
        _Lensing ("Lensing Strength", Range(0, 3)) = 1.1
        [HDR] _PhotonRingColor ("Photon Ring Color", Color) = (6, 3.5, 1.6, 1)
        _PhotonRingWidth ("Photon Ring Width", Range(0.002, 0.05)) = 0.012
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "DisableBatching" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float _Horizon;
            float _Lensing;
            half4 _PhotonRingColor;
            float _PhotonRingWidth;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };

        // Billboard: orient the quad to the camera around the object's origin.
        float3 BillboardWS(float3 positionOS)
        {
            float3 centre = TransformObjectToWorld(float3(0, 0, 0));
            float size = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
            float3 right = UNITY_MATRIX_V[0].xyz;
            float3 up = UNITY_MATRIX_V[1].xyz;
            return centre + (right * positionOS.x + up * positionOS.y) * size;
        }
        ENDHLSL

        // Depth for the horizon disc only, so the far side of the accretion disk hides behind it.
        Pass
        {
            Name "HorizonDepth"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite On ColorMask 0 Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformWorldToHClip(BillboardWS(v.positionOS.xyz));
                o.uv = v.uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                clip(_Horizon * 2.0 - length(i.uv * 2.0 - 1.0));
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Lensing"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 centreSS : TEXCOORD1;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformWorldToHClip(BillboardWS(v.positionOS.xyz));
                o.uv = v.uv;
                o.centreSS = ComputeScreenPos(TransformWorldToHClip(TransformObjectToWorld(float3(0, 0, 0))));
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float r = length(p);
                float rs = _Horizon * 2.0;

                float2 screenUV = i.positionCS.xy / _ScaledScreenParams.xy;
                float2 centreUV = i.centreSS.xy / i.centreSS.w;

                // Deflection ~ 1/r: pull samples toward the centre; past ~1 the image flips (Einstein ring).
                float deflect = _Lensing * rs * rs / max(r * r, 1e-4) * 0.5;
                deflect *= smoothstep(1.0, 0.55, r);      // fade out at the quad edge
                deflect = min(deflect, 2.2);
                float2 sampleUV = centreUV + (screenUV - centreUV) * (1.0 - deflect);
                half3 scene = SampleSceneColor(sampleUV);

                // Slight blue-shift / brightening of light that skims the hole.
                scene *= 1.0 + saturate(deflect) * 0.6;

                // Photon ring right outside the horizon, plus a softer glow.
                float ring = exp(-pow((r - rs * 1.06) / _PhotonRingWidth, 2.0));
                float glow = exp(-(r - rs) * 9.0) * step(rs, r) * 0.25;
                half3 color = scene + _PhotonRingColor.rgb * (ring + glow);

                // Event horizon.
                float horizon = smoothstep(rs, rs * 0.97, r);
                color = lerp(color, half3(0, 0, 0), horizon);

                float alpha = smoothstep(1.0, 0.9, r);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
