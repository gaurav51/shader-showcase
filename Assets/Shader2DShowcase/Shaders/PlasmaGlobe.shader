// Plasma globe. Filaments are distance fields to noise-displaced lines pinned at the centre and
// at a point on the glass; one of them is dragged to the pointer, the way a finger pulls a real
// globe. A click yanks every arc to that spot for a flash. The shell is a fresnel rim plus a
// hard highlight, over a slow inner gas.
Shader "Shader2D/Plasma Globe"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        [HDR] _FilamentColor ("Filament", Color) = (0.55, 0.85, 2.6, 1)
        [HDR] _CoreColor ("Core", Color) = (1.6, 1.2, 2.8, 1)
        _Radius ("Globe Radius", Range(0.2, 0.48)) = 0.4
        _Jaggedness ("Jaggedness", Range(0, 0.2)) = 0.07
        _Background ("Background", Color) = (0.015, 0.02, 0.04, 1)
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

            CBUFFER_START(UnityPerMaterial)
                SHADER2D_POINTER_PROPS
                half4 _FilamentColor;
                half4 _CoreColor;
                float _Radius;
                float _Jaggedness;
                half4 _Background;
            CBUFFER_END

            float Jag(float x, float seed)
            {
                float i = floor(x);
                float f = frac(x);
                return lerp(Hash21(float2(i, seed)), Hash21(float2(i + 1.0, seed)), f) * 2.0 - 1.0;
            }

            float Filament(float2 p, float2 tip, float seed, float time)
            {
                float tipL = length(tip);
                tip = tipL > 0.02 ? tip : float2(0.0, 0.18);
                float h = saturate(dot(p, tip) / max(dot(tip, tip), 1e-5));
                float2 side = float2(-tip.y, tip.x);
                float sl = length(side);
                side = sl > 1e-4 ? side / sl : float2(0, 1);
                float n = Jag(h * 5.0 + time * 2.2, seed) * 0.65;
                n += Jag(h * 11.0 - time * 3.4, seed + 5.0) * 0.28;
                n += Jag(h * 23.0 + time * 6.0, seed + 13.0) * 0.12;
                // sin(pi h) pins the displacement at both ends.
                float2 along = tip * h + side * n * _Jaggedness * sin(h * TAU * 0.5);
                return length(p - along);
            }

            float2 ClampToGlobe(float2 v, float radius)
            {
                float L = length(v);
                return v * min(1.0, radius / max(L, 1e-4));
            }

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 p = i.uv - 0.5;
                float t = _Time.y;
                float R = _Radius;
                float r = length(p);
                float inside = FillAA(r - R);
                float shell = StrokeAA(r - R, 0.01);
                float fres = pow(saturate(r / R), 3.0) * inside;

                // Click briefly retargets every filament, then eases back.
                float grab = exp(-max(_Click.z, 0.0) * 3.2) * step(0.5, _Click.w);
                float2 clickTip = ClampToGlobe(_Click.xy - 0.5, R * 0.96);

                float2 ptr = ClampToGlobe(_Pointer.xy - 0.5, R * 0.96);
                float3 acc = 0;
                [unroll] for (int k = 0; k < 6; k++)
                {
                    float ang = t * (0.25 + k * 0.04) + k * 1.17;
                    float reach = (0.55 + 0.45 * sin(t * 0.7 + k * 1.3)) * R * 0.98;
                    float2 tip = float2(cos(ang), sin(ang)) * reach;
                    tip = lerp(tip, ptr, (k == 0) ? _Pointer.z : 0.0);
                    tip = lerp(tip, clickTip, grab);
                    float d = Filament(p, tip, k * 3.1 + 1.0, t);
                    float core = exp(-pow(d * 220.0, 2.0));
                    float glow = exp(-d * 55.0);
                    acc += float3(core, glow, glow * glow);
                }

                float gas = GFbm(p * 5.0 + float2(0, -t * 0.15), 3);
                float3 col = _Background.rgb;
                col += _CoreColor.rgb * gas * inside * (0.18 + 0.12 * fres);
                col += _FilamentColor.rgb * acc.y * inside * 0.85;
                col += lerp(_FilamentColor.rgb, float3(2.4, 2.6, 3.0), 0.65) * acc.x * inside * (1.4 + grab);
                // Centre electrode.
                col += float3(2.0, 2.2, 2.6) * exp(-r * 22.0);
                col += _CoreColor.rgb * StrokeAA(r - 0.035, 0.004) * 0.8;

                // Glass: rim, inner fresnel tint, and a hard highlight.
                float3 glass = float3(0.65, 0.8, 1.0);
                col += glass * shell * 1.1;
                col += glass * fres * 0.22;
                col += float3(1.8, 1.95, 2.1) * exp(-pow(length(p - float2(-0.11, 0.14)) * 14.0, 2.0)) * smoothstep(R + 0.02, R - 0.04, r);

                // Pedestal.
                float stand = FillAA(SdRoundBox(p - float2(0, -R - 0.02), float2(0.05, 0.045), 0.015));
                float foot = FillAA(SdRoundBox(p - float2(0, -R - 0.07), float2(0.16, 0.018), 0.01));
                col = lerp(col, float3(0.08, 0.09, 0.12), saturate(stand + foot));
                col += glass * StrokeAA(SdRoundBox(p - float2(0, -R - 0.07), float2(0.16, 0.018), 0.01), 0.004) * 0.4;

                float vign = smoothstep(0.72, 0.2, length(i.uv - 0.5));
                col *= lerp(0.65, 1.0, vign);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
