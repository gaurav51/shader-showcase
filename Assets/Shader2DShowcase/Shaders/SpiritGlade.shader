// Spirit glade. Tree silhouettes occlude a cone of light, and a few steps along the ray toward
// the lamp decide how much of each shaft survives, the backdrop look of cinematic platformers.
// The lamp follows the pointer. Click leaves a glowing wisp.
Shader "Shader2D/Spirit Glade"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        [HDR] _LightColor ("Light", Color) = (2.4, 1.9, 0.85, 1)
        [HDR] _SpiritColor ("Spirit", Color) = (0.45, 2.1, 1.7, 1)
        _SkyTop ("Sky Top", Color) = (0.01, 0.04, 0.07, 1)
        _SkyBottom ("Sky Bottom", Color) = (0.05, 0.16, 0.14, 1)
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
                half4 _LightColor;
                half4 _SpiritColor;
                half4 _SkyTop;
                half4 _SkyBottom;
            CBUFFER_END

            float Canopy(float2 p)
            {
                float d = SdCircle(p - float2(0.16, 0.52), 0.13);
                d = min(d, SdCircle(p - float2(0.28, 0.58), 0.1));
                d = min(d, SdCircle(p - float2(0.08, 0.46), 0.08));
                d = min(d, SdCircle(p - float2(0.84, 0.5), 0.14));
                d = min(d, SdCircle(p - float2(0.72, 0.56), 0.09));
                d = min(d, SdCircle(p - float2(0.48, 0.42), 0.16));
                d = min(d, SdCircle(p - float2(0.58, 0.5), 0.1));
                return d;
            }

            float Trunks(float2 p)
            {
                float d = SdRoundBox(p - float2(0.18, 0.32), float2(0.012, 0.1), 0.008);
                d = min(d, SdRoundBox(p - float2(0.84, 0.3), float2(0.014, 0.11), 0.008));
                d = min(d, SdRoundBox(p - float2(0.5, 0.24), float2(0.016, 0.12), 0.008));
                return d;
            }

            float GroundLine(float x)
            {
                return 0.18 + (Fbm(float2(x * 5.0, 2.2), 3) - 0.45) * 0.05;
            }

            // Negative inside solid scenery.
            float Scenery(float2 p)
            {
                float d = min(Canopy(p), Trunks(p));
                d = min(d, p.y - GroundLine(p.x));
                return d;
            }

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 uv = i.uv;
                float2 lamp = lerp(float2(0.7, 0.82), _Pointer.xy, _Pointer.z);
                lamp = lerp(lamp, lamp + float2(sin(_Time.y * 0.6), cos(_Time.y * 0.4)) * 0.03, 1.0 - _Pointer.z);

                float skyT = smoothstep(0.15, 1.0, uv.y);
                float3 col = lerp(_SkyBottom.rgb, _SkyTop.rgb, skyT);
                float reach = length(uv - lamp);
                col += _LightColor.rgb * exp(-reach * 2.4) * 0.22;

                // Shafts: angular bands, eaten by anything solid between here and the lamp.
                float2 toLamp = lamp - uv;
                float ang = atan2(toLamp.y, toLamp.x);
                float bands = pow(saturate(0.5 + 0.5 * sin(ang * 11.0 + Fbm(uv * 2.5, 2) * 3.0)), 5.0);
                float occ = 0.0;
                [unroll] for (int s = 1; s <= 7; s++)
                {
                    float2 q = lerp(uv, lamp, s / 7.0);
                    float solid = 1.0 - saturate(Scenery(q) * 40.0);
                    occ = max(occ, solid * (1.0 - s / 8.0));
                }
                float shafts = bands * exp(-reach * 1.1) * saturate(1.0 - occ) * step(uv.y, lamp.y + 0.05);
                // Don't light the inside of the trees.
                shafts *= saturate(Scenery(uv) * 25.0 + 0.15);
                col += _LightColor.rgb * shafts * 0.85;

                // Scenery silhouettes, with a hair of transmitted light on the canopy edge facing the lamp.
                float scene = Scenery(uv);
                float solid = FillAA(scene);
                float rim = StrokeAA(scene, 0.004) * saturate(dot(normalize(toLamp + 1e-4), float2(0, 1)) * 0.5 + 0.5);
                col = lerp(col, float3(0.01, 0.015, 0.02), solid);
                col += _LightColor.rgb * rim * (1.0 - solid) * 0.35;

                // Drifting motes in the open air.
                float2 mg = uv * float2(14.0, 9.0) + float2(0.0, -_Time.y * 0.15);
                float2 mid = floor(mg);
                float2 mf = frac(mg) - 0.5;
                float mh = Hash21(mid);
                float mote = exp(-dot(mf, mf) * 50.0) * step(0.82, mh);
                mote *= saturate(Scenery(uv) * 10.0);
                col += _SpiritColor.rgb * mote * 0.8;

                // A wisp. It idles near the lamp until a click plants it.
                float2 wisp = float2(0.62, 0.6) + float2(sin(_Time.y * 0.8), cos(_Time.y * 0.55)) * 0.04;
                if (_Click.w > 0.5) wisp = _Click.xy;
                float wd = length(uv - wisp);
                float pulse = 0.85 + 0.15 * sin(_Time.y * 4.0);
                col += _SpiritColor.rgb * exp(-wd * 16.0) * pulse;
                col += float3(2.2, 2.6, 2.4) * exp(-wd * 50.0);
                col += _SpiritColor.rgb * StrokeAA(wd - 0.03, 0.004) * 0.6;

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
