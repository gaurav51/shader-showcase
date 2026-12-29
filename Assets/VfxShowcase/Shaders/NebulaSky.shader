// Procedural deep-space skybox - no textures.
// A tilted galactic band of domain-warped 3D fbm in two nebula colours, cut by dark dust
// lanes, over three layers of cell-hashed stars with colour temperature and twinkle.
// A low violet horizon glow keeps the arena silhouette readable.
// Technique family: space games, fantasy night skies, menu backdrops.
Shader "VfxShowcase/NebulaSky"
{
    Properties
    {
        _TopColor ("Zenith", Color) = (0.01, 0.01, 0.035, 1)
        _HorizonColor ("Horizon", Color) = (0.16, 0.06, 0.22, 1)
        [HDR] _NebulaA ("Nebula A", Color) = (0.9, 0.2, 0.9, 1)
        [HDR] _NebulaB ("Nebula B", Color) = (0.1, 0.55, 1.1, 1)
        _NebulaStrength ("Nebula Strength", Range(0, 3)) = 1
        _BandTilt ("Band Normal", Vector) = (0.35, 0.8, 0.45, 0)
        _StarDensity ("Star Density", Range(0, 1)) = 0.6
        _StarBrightness ("Star Brightness", Float) = 3
        _Ground ("Dark Below Horizon", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../ShaderShowcase/Shaders/ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _HorizonColor;
                half4 _NebulaA;
                half4 _NebulaB;
                float _NebulaStrength;
                float4 _BandTilt;
                float _StarDensity;
                float _StarBrightness;
                float _Ground;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            float3 Stars(float3 dir, float scale, float density, float seed)
            {
                float3 p = dir * scale;
                float3 cell = floor(p);
                float3 f = frac(p) - 0.5;
                float3 h = Hash33(cell + seed);
                if (h.x > density) return 0;
                float3 offset = (h - 0.5) * 0.7;
                float d = length(f - offset);
                float size = 0.03 + h.y * 0.06;
                float star = exp(-d * d / (size * size) * 2.0);
                float tw = 0.65 + 0.35 * sin(_Time.y * (2.0 + h.z * 5.0) + h.y * 40.0);
                // Temperature: red dwarfs to blue giants.
                float3 tint = lerp(float3(1.0, 0.6, 0.45), float3(0.65, 0.8, 1.2), h.z);
                tint = lerp(tint, float3(1, 1, 1), 0.4);
                return tint * star * tw;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float up = lerp(abs(dir.y), dir.y, _Ground);

                float3 col = lerp(_HorizonColor.rgb, _TopColor.rgb, smoothstep(-0.05, 0.55, up));
                col += _HorizonColor.rgb * 0.6 * exp(-abs(up) * 9.0);

                // Galactic band.
                float3 bandN = normalize(_BandTilt.xyz);
                float band = exp(-pow(dot(dir, bandN) / 0.32, 2.0));
                float3 q = dir * 2.2;
                float3 warp = float3(Fbm3D(q + 1.3), Fbm3D(q + 7.7), Fbm3D(q + 3.1)) - 0.5;
                float neb = Fbm3D(q * 1.6 + warp * 2.5);
                float neb2 = Fbm3D(q * 3.1 - warp * 1.5 + 11.0);
                float dust = smoothstep(0.45, 0.7, Fbm3D(q * 4.0 + warp * 3.0 + 4.0));
                float3 nebCol = lerp(_NebulaA.rgb, _NebulaB.rgb, smoothstep(0.35, 0.65, neb2));
                float nebMask = band * smoothstep(0.3, 0.8, neb) * (1.0 - dust * 0.85);
                col += nebCol * nebMask * _NebulaStrength * 0.6;
                col += nebCol * band * 0.06 * _NebulaStrength;

                // Stars, denser inside the band.
                float dens = _StarDensity * (0.35 + band * 0.65);
                float3 stars = Stars(dir, 140.0, dens * 0.5, 0.0) + Stars(dir, 300.0, dens * 0.6, 17.0) * 0.6 + Stars(dir, 60.0, dens * 0.12, 41.0) * 1.8;
                col += stars * _StarBrightness * (1.0 - dust * 0.7) * lerp(1.0, smoothstep(-0.02, 0.12, up), _Ground);

                // Below the horizon: dark.
                col = lerp(col, _HorizonColor.rgb * 0.25, smoothstep(0.0, -0.15, up));
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
