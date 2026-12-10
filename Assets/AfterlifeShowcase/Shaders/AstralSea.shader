// Realm IV: the astral sea. A volumetric "kaliset" fractal: at each of 18 depths along the ray
// space is mirror-tiled, then folded by p = |p| / dot(p, p) - k fifteen times; how much the
// orbit's length jumps measures the fractal's density there. Each depth gets its own hue, so the
// whole sky is filled with luminous filaments. A river of souls (a drifting band of light along a
// great circle) crosses it, and the fold constant breathes with the trip and with each pulse.
Shader "Afterlife/Astral Sea"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Fold ("Fold Constant", Float) = 0.53
        _Tile ("Tile Size", Float) = 0.85
        _Brightness ("Brightness", Float) = 0.0024
        _DistFade ("Depth Fade", Range(0.5, 0.95)) = 0.74
        _Saturation ("Saturation", Range(0, 1)) = 0.9
        [HDR] _RiverColor ("River of Souls", Color) = (1.2, 1.6, 2.6, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Background" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Skybox" }
        Cull Front
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertRealm
            #pragma fragment frag
            #include "AfterlifeCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Fade;
                float _Fold;
                float _Tile;
                float _Brightness;
                float _DistFade;
                float _Saturation;
                half4 _RiverColor;
            CBUFFER_END

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 view = normalize(i.viewDirWS);
                float3 rd = view;
                rd.xz = mul(Rot2(AL_TIME * 0.012), rd.xz);
                rd.xy = mul(Rot2(AL_TIME * 0.008 + 0.4), rd.xy);

                float3 from = float3(1.0, 0.5, 0.5) + float3(AL_TIME * 0.011, AL_TIME * 0.007, -AL_TIME * 0.004);
                float fold = _Fold + 0.018 * sin(AL_TIME * 0.09) + AL_TRIP * 0.03 + AL_PULSE * 0.025;
                float tile = _Tile;

                float s = 0.1, fade = 1.0;
                float3 v = 0;
                [loop] for (int r = 0; r < 18; r++)
                {
                    float3 p = from + s * rd * 0.5;
                    p = abs(tile - Mod3(p, tile * 2.0));
                    float pa = 0.0, a = 0.0;
                    [loop] for (int k = 0; k < 15; k++)
                    {
                        p = abs(p) / dot(p, p) - fold;
                        float lp = length(p);
                        a += abs(lp - pa);
                        pa = lp;
                    }
                    float dm = max(0.0, 0.3 - a * a * 0.001);
                    a *= a * a;
                    if (r > 6) fade *= 1.0 - dm;
                    float3 hue = Palette(r / 18.0 * 0.9 + AL_TIME * 0.015 * (1.0 + AL_TRIP * 3.0),
                                         float3(0.55, 0.5, 0.6), float3(0.45, 0.4, 0.45), float3(1, 1, 1), float3(0.62, 0.25, 0.05));
                    v += fade * 0.5 * hue;
                    v += hue * s * a * _Brightness * fade;
                    fade *= _DistFade;
                    s += 0.1;
                }
                v = lerp(length(v).xxx, v, _Saturation);
                float3 col = v * 0.015;

                // River of souls: a band along a tilted great circle with streaming specks.
                float3 axis = normalize(float3(0.25, 1.0, -0.35));
                float b = dot(view, axis);
                float3 tangent = normalize(cross(axis, float3(0, 0, 1)));
                float along = atan2(dot(view, cross(axis, tangent)), dot(view, tangent));
                float flow = saturate(Fbm3(float3(along * 3.0 - AL_TIME * 0.25, b * 9.0, AL_TIME * 0.05)));
                float band = exp(-b * b * 160.0) * (0.2 + flow * 0.7);
                float2 g = float2(along * 50.0 - AL_TIME * 1.5, b * 50.0);
                float2 cell = floor(g);
                float hs = Hash12(cell);
                float2 o = float2(Hash12(cell + 7.1), Hash12(cell + 3.3)) - 0.5;
                float sd = length(frac(g) - 0.5 - o * 0.6);
                float specks = step(0.82, hs) * exp(-sd * sd * 90.0) * exp(-b * b * 60.0) * 2.5;
                col += _RiverColor.rgb * (band * 0.5 + specks) * (1.0 + AL_PULSE);

                col += Stars(view, 90.0) * 0.6;
                col += PulseRing(view, float3(0, 0, 1)) * _RiverColor.rgb * 0.5;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
