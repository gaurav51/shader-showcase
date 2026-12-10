// The veil: an additive overlay on a quad just in front of the camera. When the rig crosses from
// one realm to the next it floods the view with light (an iris of radial streaks that opens into
// white), each click sends a chromatic ring outward, and the screen edges breathe with a faint
// shifting aura that grows with the trip.
Shader "Afterlife/Veil"
{
    Properties
    {
        _Flash ("Flash (set by AfterlifeRig)", Range(0, 1)) = 0
        [HDR] _FlashColor ("Flash Colour (set by AfterlifeRig)", Color) = (2.5, 2.3, 2.1, 1)
        _Aura ("Edge Aura", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+100" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "AfterlifeCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Flash;
                half4 _FlashColor;
                float _Aura;
            CBUFFER_END

            float4 vert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }

            half4 frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                float2 uv = positionCS.xy / _ScreenParams.xy;
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 p = (uv - 0.5) * float2(aspect, 1.0);
                float r = length(p);
                float a = atan2(p.y, p.x);

                float3 col = 0;
                // Transition flash: radial streaks first, then a white-out.
                float f = _Flash;
                float streaks = pow(saturate(0.5 + 0.5 * sin(a * 24.0 + AL_TIME * 2.0) * sin(a * 11.0 - AL_TIME * 1.3)), 6.0);
                col += _FlashColor.rgb * (streaks * exp(-r * 2.0) * f * 1.5 + exp(-r * (6.0 - 5.0 * f)) * f * 2.0 + f * f * f * 1.2);

                // Click ring with a chromatic split.
                float rr = AL_PULSE_AGE * 1.1;
                float3 ring = float3(exp(-pow((r - rr - 0.015) * 40.0, 2)), exp(-pow((r - rr) * 40.0, 2)), exp(-pow((r - rr + 0.015) * 40.0, 2)));
                col += ring * AL_PULSE * 1.2;

                // Breathing aura at the edges.
                float edge = smoothstep(0.35, 0.95, r);
                float3 aura = Spectrum(a / TAU + AL_TIME * 0.05 + r * 0.6);
                col += aura * edge * _Aura * (0.25 + 0.2 * sin(AL_TIME * 0.8)) * (0.4 + AL_TRIP);
                return half4(col, 0);
            }
            ENDHLSL
        }
    }
}
