// PS1-style retro rendering. Vertices snap to a coarse screen grid (the famous wobble),
// textures are mapped affinely - interpolated in screen space without perspective
// correction - so big polygons warp and swim, lighting and fog are computed per vertex
// (Gouraud), texels are point-sampled from a tiny procedural texture, and the final
// colour is crushed to 15-bit with a 4x4 ordered dither.
// Technique family: retro horror and low-poly throwback games.
Shader "ShaderShowcase/PSXRetro"
{
    Properties
    {
        [Enum(Crate,0,Brick,1,Checker,2,Stripes,3)] _Pattern ("Pattern", Float) = 0
        _ColorA ("Color A", Color) = (0.62, 0.42, 0.22, 1)
        _ColorB ("Color B", Color) = (0.3, 0.18, 0.1, 1)
        _TexRes ("Texture Resolution", Float) = 32
        _Tiling ("Tiling", Vector) = (1, 1, 0, 0)
        _SnapRes ("Vertex Snap Grid (x,y)", Vector) = (160, 120, 0, 0)
        _ColorLevels ("Levels per Channel", Float) = 32
        _FogStart ("Vertex Fog Start", Float) = 4
        _FogEnd ("Vertex Fog End", Float) = 14
        _FogColor ("Vertex Fog Color", Color) = (0.08, 0.06, 0.12, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "PSXForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Pattern;
                half4 _ColorA;
                half4 _ColorB;
                float _TexRes;
                float4 _Tiling;
                float4 _SnapRes;
                float _ColorLevels;
                float _FogStart;
                float _FogEnd;
                half4 _FogColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uvw : TEXCOORD0;     // uv * w and w: dividing in the fragment gives affine mapping
                half3 light : TEXCOORD1;
                half fog : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                float4 cs = TransformWorldToHClip(positionWS);
                // Snap to a low-resolution grid in NDC.
                float2 grid = _SnapRes.xy * 0.5;
                cs.xy = round(cs.xy / cs.w * grid) / grid * cs.w;
                o.positionCS = cs;
                o.uvw = float3(v.uv * _Tiling.xy * cs.w, cs.w);

                // Per-vertex (Gouraud) lighting and fog.
                float3 N = TransformObjectToWorldNormal(v.normalOS);
                Light light = GetMainLight();
                o.light = light.color * saturate(dot(N, light.direction)) + SampleSH(N) * 0.9;
                float dist = distance(positionWS, _WorldSpaceCameraPos);
                o.fog = saturate((dist - _FogStart) / (_FogEnd - _FogStart));
                return o;
            }

            half3 Pattern(float2 uv)
            {
                float2 q = (floor(frac(uv) * _TexRes) + 0.5) / _TexRes;   // point sampling
                float n = frac(sin(dot(floor(frac(uv) * _TexRes), float2(12.9898, 78.233))) * 43758.5453);
                float m;
                if (_Pattern < 0.5)
                {
                    // Crate: frame, diagonal brace, plank lines.
                    float frame = step(min(min(q.x, q.y), min(1 - q.x, 1 - q.y)), 0.13);
                    float brace = step(abs(q.x - q.y), 0.09);
                    float planks = step(frac(q.y * 4.0), 0.08);
                    m = 1.0 - saturate(frame + brace) ;
                    m = m * (1.0 - planks * 0.6);
                }
                else if (_Pattern < 1.5)
                {
                    float2 b = q * float2(4, 8);
                    b.x += step(1.0, fmod(floor(b.y), 2.0)) * 0.5;
                    float2 f = frac(b);
                    m = step(0.08, f.x) * step(0.12, f.y);
                }
                else if (_Pattern < 2.5)
                {
                    float2 c = floor(q * 8.0);
                    m = fmod(c.x + c.y, 2.0);
                }
                else
                {
                    m = step(0.5, frac(q.y * 3.0 + q.x * 0.0));
                }
                return lerp(_ColorB.rgb, _ColorA.rgb, m) * (0.88 + 0.24 * n);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uvw.xy / i.uvw.z;   // affine, not perspective-correct
                half3 color = Pattern(uv) * i.light;
                color = lerp(color, _FogColor.rgb, i.fog);

                // 15-bit colour with a 4x4 Bayer dither on chunky 2x2 pixels.
                const float bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
                int2 px = int2(i.positionCS.xy * 0.5) & 3;
                float d = (bayer[px.y * 4 + px.x] + 0.5) / 16.0 - 0.5;
                color = floor(saturate(color) * _ColorLevels + 0.5 + d) / _ColorLevels;
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ShowcaseShadow.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = ShowcaseShadowPositionCS(TransformObjectToWorld(v.positionOS.xyz), TransformObjectToWorldNormal(v.normalOS));
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
