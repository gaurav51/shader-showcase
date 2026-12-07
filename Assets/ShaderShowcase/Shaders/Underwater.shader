// Underwater screen effect. A quad parented to the camera is stretched over the whole
// screen in the vertex shader and only draws while the camera is below the sea. For
// each pixel the world position is rebuilt from the depth buffer, then:
//  - the scene (opaque texture) is wobbled as if seen through moving water;
//  - light is absorbed with distance, red first, so far things fade to deep blue-green;
//  - animated Voronoi caustics are projected down onto upward-facing surfaces;
//  - light shafts are gathered by a short march along the view ray;
//  - anything above the sea is seen through the rippling surface: inside Snell's
//    window (about 48 degrees from straight up) it is bright and clear, outside it
//    the surface mirrors the deep water (total internal reflection).
// Technique family: diving sections and underwater levels in adventure games.
Shader "ShaderShowcase/Underwater"
{
    Properties
    {
        _WaterLevel ("Water Level (world Y)", Float) = 0
        _ShallowColor ("Shallow Color", Color) = (0.12, 0.62, 0.68, 1)
        _DeepColor ("Deep Color", Color) = (0.02, 0.16, 0.28, 1)
        _Absorption ("Absorption per metre (RGB)", Vector) = (0.22, 0.06, 0.04, 0)
        _FogDensity ("Fog Density", Float) = 0.055
        _Wobble ("Wobble", Range(0, 0.02)) = 0.004
        _Caustics ("Caustics Strength", Range(0, 3)) = 1.2
        _Shafts ("Light Shafts", Range(0, 2)) = 0.7
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+200" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Underwater"
            Tags { "LightMode" = "UniversalForward" }
            Blend One Zero
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _WaterLevel;
                half4 _ShallowColor;
                half4 _DeepColor;
                float4 _Absorption;
                float _FogDensity;
                float _Wobble;
                float _Caustics;
                float _Shafts;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                // Unity's quad is -0.5..0.5: blow it up to cover clip space.
                o.positionCS = float4(v.positionOS.xy * 2.0, UNITY_NEAR_CLIP_VALUE, 1.0);
                // Don't draw at all while the camera is above water (degenerate triangle).
                if (_WorldSpaceCameraPos.y > _WaterLevel - 0.05) o.positionCS = float4(2, 2, 2, 1);
                return o;
            }

            float Caustic(float2 p, float t)
            {
                float2 f = Voronoi3D(float3(p, t * 0.6), t).xy;
                return pow(saturate(1.0 - (f.y - f.x) * 6.0), 4.0);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);

                // Watery wobble on the whole image.
                float2 wob = float2(sin(uv.y * 28.0 + t * 1.7) + sin(uv.y * 11.0 - t * 1.1),
                                    cos(uv.x * 23.0 + t * 1.3) + sin(uv.x * 9.0 + t * 0.9)) * _Wobble;
                float2 suv = uv + wob;

                float rawDepth = SampleSceneDepth(suv);
                float3 camPos = _WorldSpaceCameraPos;
                float3 worldPos = ComputeWorldSpacePosition(suv, rawDepth, UNITY_MATRIX_I_VP);
                float3 toPix = worldPos - camPos;
                float sceneDist = length(toPix);
                float3 dir = toPix / max(sceneDist, 1e-4);
                #if UNITY_REVERSED_Z
                    bool isSky = rawDepth < 1e-6;
                #else
                    bool isSky = rawDepth > 1.0 - 1e-6;
                #endif
                if (isSky) sceneDist = 1e4;

                half3 scene = SampleSceneColor(suv);
                Light sun = GetMainLight();
                float camDepth = _WaterLevel - camPos.y;

                // Where does the ray leave the water (if it goes up)?
                float tSurface = dir.y > 1e-3 ? camDepth / dir.y : 1e5;
                bool throughSurface = tSurface < sceneDist;
                float dist = min(sceneDist, tSurface);
                dist = min(dist, 60.0);

                half3 color = scene;
                if (throughSurface)
                {
                    // Seen from below: Snell's window vs. total internal reflection.
                    float3 hit = camPos + dir * tSurface;
                    float rip = ValueNoise2D(hit.xz * 1.3 + t * 0.4) * 0.6 + ValueNoise2D(hit.xz * 3.1 - t * 0.7) * 0.4;
                    float window = smoothstep(0.58, 0.72, dir.y + (rip - 0.5) * 0.08);
                    half3 through = scene * 1.4 + _ShallowColor.rgb * 0.4 + pow(rip, 6.0) * 2.0 * sun.color;
                    float web = Caustic(hit.xz * 0.8 + (rip - 0.5) * 1.5, t);
                    half3 mirror = _DeepColor.rgb + _ShallowColor.rgb * (0.45 + 0.6 * rip * rip) + web * 0.15 * sun.color;
                    color = lerp(mirror, through, window);
                }
                else if (worldPos.y < _WaterLevel)
                {
                    // Caustics on upward-facing underwater surfaces, fading with depth.
                    float3 n = normalize(cross(ddy(worldPos), ddx(worldPos)));
                    float up = saturate(n.y * (dot(n, -dir) > 0 ? 1.0 : -1.0));
                    float2 proj = worldPos.xz - sun.direction.xz / max(sun.direction.y, 0.2) * (_WaterLevel - worldPos.y);
                    float c = Caustic(proj * 0.9, t) * 0.65 + Caustic(proj * 1.7 + 7.0, t * 1.3) * 0.35;
                    float depthFade = exp(-(_WaterLevel - worldPos.y) * 0.25);
                    color += (scene + 0.06) * c * _Caustics * up * depthFade * sun.color * 1.5;
                }

                // Absorption + in-scatter (red goes first).
                float3 trans = exp(-_Absorption.xyz * dist);
                float fog = 1.0 - exp(-dist * _FogDensity);
                float viewDepth = saturate((camDepth + max(0.0, -dir.y) * dist * 0.5) / 12.0);
                half3 waterCol = lerp(_ShallowColor.rgb, _DeepColor.rgb, viewDepth) * (0.6 + 0.4 * saturate(dir.y * 0.5 + 0.7));
                color = color * trans * (1.0 - fog) + waterCol * fog;

                // Light shafts: march along the view ray and sample slanted noise sheets.
                float shafts = 0;
                float marchLen = min(dist, 16.0);
                [unroll] for (int k = 0; k < 16; k++)
                {
                    float s = (k + 0.5 + (Hash21(uv * _ScreenParams.xy) - 0.5) * 0.6) / 16.0 * marchLen;
                    float3 p = camPos + dir * s;
                    float d = _WaterLevel - p.y;
                    float2 q = p.xz - sun.direction.xz / max(sun.direction.y, 0.2) * d;
                    float sh = ValueNoise2D(q * 0.55 + float2(t * 0.15, t * 0.05)) * ValueNoise2D(q * 1.1 - t * 0.1);
                    shafts += smoothstep(0.25, 0.7, sh) * exp(-d * 0.18);
                }
                shafts *= marchLen / 16.0 * 0.12 * _Shafts;
                color += shafts * sun.color * _ShallowColor.rgb * 1.6;

                // Darken the edges a touch, like a dive mask.
                float2 c2 = uv - 0.5;
                color *= 1.0 - dot(c2, c2) * 0.6;
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
