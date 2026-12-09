// Top-down stylised water around islands. Islands are a noisy SDF; distance from the shore
// drives a toon depth ramp (shallow turquoise to deep blue), animated two-layer Voronoi
// caustics in the shallows, foam bands that roll toward the beach and break up with noise,
// and sparkling wave crests in open water. The pointer leaves a foamy wake ring; click splashes.
Shader "Shader2D/Top-Down Water"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        _Shallow ("Shallow Water", Color) = (0.25, 0.85, 0.85, 1)
        _Mid ("Mid Water", Color) = (0.07, 0.48, 0.72, 1)
        _Deep ("Deep Water", Color) = (0.03, 0.17, 0.42, 1)
        _Sand ("Sand", Color) = (0.95, 0.83, 0.55, 1)
        _Grass ("Grass", Color) = (0.35, 0.68, 0.25, 1)
        _FoamWidth ("Foam Reach", Range(0.01, 0.15)) = 0.06
        _CausticScale ("Caustic Scale", Float) = 14
        _Speed ("Speed", Float) = 1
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
                half4 _Shallow;
                half4 _Mid;
                half4 _Deep;
                half4 _Sand;
                half4 _Grass;
                float _FoamWidth;
                float _CausticScale;
                float _Speed;
            CBUFFER_END

            float Island(float2 uv)
            {
                float d = SdCircle(uv - float2(0.33, 0.62), 0.17);
                d = SmoothMin(d, SdCircle(uv - float2(0.48, 0.7), 0.1), 0.08);
                d = SmoothMin(d, SdCircle(uv - float2(0.25, 0.48), 0.07), 0.06);
                d = min(d, SdCircle(uv - float2(0.74, 0.28), 0.09));
                d = SmoothMin(d, SdCircle(uv - float2(0.82, 0.36), 0.05), 0.05);
                d = min(d, SdCircle(uv - float2(0.82, 0.78), 0.035));
                d += (GFbm(uv * 9.0, 3) - 0.5) * 0.06;
                return d;
            }

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _Time.y * _Speed;
                float d = Island(uv);

                // Toon depth ramp.
                float depth = saturate(d / 0.28);
                float3 water = _Shallow.rgb;
                water = lerp(water, _Mid.rgb, smoothstep(0.12, 0.16, depth));
                water = lerp(water, _Deep.rgb, smoothstep(0.5, 0.56, depth));

                // Caustics: min of two drifting Voronoi border fields.
                float2 cuv = uv * _CausticScale;
                float c1 = Voronoi(cuv + float2(t * 0.2, t * 0.1), t * 1.1).y;
                float c2 = Voronoi(cuv * 1.3 - float2(t * 0.15, -t * 0.12) + 3.0, t * 0.9).y;
                float caustic = pow(saturate(1.0 - min(c1, c2) * 5.0), 3.0);
                water += caustic * (1.0 - smoothstep(0.0, 0.5, depth)) * 0.45;

                // Foam bands rolling toward the shore.
                float bands = frac(d / _FoamWidth * 1.5 + t * 0.6);
                float bandLine = smoothstep(0.75, 0.82, bands) * (1.0 - smoothstep(0.88, 0.95, bands));
                float breakup = GFbm(uv * 22.0 + t * 0.3, 2);
                float near = 1.0 - smoothstep(0.0, _FoamWidth * 1.8, d);
                float foam = bandLine * near * step(0.42, breakup);
                foam = max(foam, (1.0 - smoothstep(0.0, 0.012, d)) * step(0.3, breakup + 0.2)); // shoreline foam
                // Open-water crests.
                float crest = smoothstep(0.78, 0.82, GFbm(uv * float2(10.0, 16.0) + float2(t * 0.25, -t * 0.4), 3)) * smoothstep(0.3, 0.6, depth);
                foam = max(foam, crest * 0.7);

                // Pointer wake and click splash.
                float pd = length(uv - _Pointer.xy);
                float wake = (sin(pd * 120.0 - t * 10.0) * 0.5 + 0.5) * exp(-pd * 14.0) * _Pointer.z;
                foam = max(foam, smoothstep(0.55, 0.8, wake) * 0.9);
                foam = max(foam, (1.0 - smoothstep(0.015, 0.025, pd)) * _Pointer.z);
                float splash = ClickRing(uv, _Click, 0.35, 0.015, 1.4) + ClickRing(uv, _Click, 0.22, 0.012, 1.4) * 0.6;
                foam = max(foam, saturate(splash) * step(0.0, d));

                float3 col = lerp(water, float3(0.95, 0.98, 1.0), saturate(foam));

                // Land: wet sand -> sand -> grass with toon shade and a few trees.
                float land = FillAA(d);
                float inland = saturate(-d / 0.08);
                float3 ground = lerp(_Sand.rgb * 0.8, _Sand.rgb, smoothstep(0.0, 0.1, inland));
                ground = lerp(ground, _Grass.rgb, smoothstep(0.35, 0.45, inland));
                ground *= 0.9 + 0.15 * step(0.5, GFbm(uv * 30.0, 2));
                [unroll] for (int k = 0; k < 7; k++)
                {
                    float2 tp = float2(0.22 + Hash11(k * 4.1) * 0.24, 0.52 + Hash11(k * 7.7) * 0.2);
                    if (k >= 5) tp = float2(0.72 + Hash11(k) * 0.05, 0.26 + Hash11(k * 3.0) * 0.06);
                    float inside = step(Island(tp), -0.05);
                    float shadow = FillAA(SdCircle(uv - tp - float2(0.012, -0.012), 0.032)) * inside;
                    float tree = FillAA(SdCircle(uv - tp, 0.03)) * inside;
                    ground = lerp(ground, ground * 0.6, shadow);
                    float3 leaf = lerp(float3(0.12, 0.38, 0.14), float3(0.35, 0.7, 0.25), saturate(0.5 + dot(normalize(uv - tp + 1e-4), float2(-0.7, 0.7)) * 0.5));
                    ground = lerp(ground, leaf, tree);
                }
                col = lerp(col, ground, land);
                return half4(col * i.color.rgb, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
