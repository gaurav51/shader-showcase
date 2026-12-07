// Electric arcs on a strip (quad) between two points, x = along the arc.
// Each bolt is a jagged fbm offset pinned at both ends; the noise seed jumps many
// times per second so the arc re-strikes, with brightness flashes on each strike.
// Several bolts and short side branches are layered, each with a white-hot core
// and a coloured glow. Additive, so crossed strips read from any angle.
// Technique family: tesla coils, lightning spells, electrified hazards and sci-fi machinery.
Shader "ShaderShowcase/ElectricArc"
{
    Properties
    {
        [HDR] _GlowColor ("Glow Color", Color) = (0.5, 0.8, 3.0, 1)
        [HDR] _CoreColor ("Core Color", Color) = (4, 4, 5, 1)
        _StrikeRate ("Strikes per second", Float) = 14
        _Amplitude ("Jaggedness Amplitude", Range(0, 0.5)) = 0.28
        _Frequency ("Jaggedness Frequency", Float) = 5
        _Width ("Core Width", Range(0.001, 0.05)) = 0.018
        _GlowFalloff ("Glow Falloff", Float) = 20
        _Bolts ("Bolt Count", Range(1, 4)) = 3
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ArcForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _GlowColor;
                half4 _CoreColor;
                float _StrikeRate;
                float _Amplitude;
                float _Frequency;
                float _Width;
                float _GlowFalloff;
                float _Bolts;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float seed : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                // Different seed per strip (uses its orientation and position).
                o.seed = Hash31(unity_ObjectToWorld._m01_m11_m21 * 7.3 + unity_ObjectToWorld._m03_m13_m23 * 1.7) * 100.0;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // Pinned jagged path: fbm offset that is zero at both ends.
            float BoltOffset(float x, float s)
            {
                float n = Fbm2D(float2(x * _Frequency, s * 37.1)) - 0.5;
                float fine = ValueNoise2D(float2(x * _Frequency * 6.0, s * 11.3)) - 0.5;
                return (n * 2.0 + fine * 0.35) * _Amplitude * sin(x * 3.14159);
            }

            float Bolt(float d, float width)
            {
                float core = 1.0 - smoothstep(width * 0.4, width, d);
                float glow = exp(-d * _GlowFalloff) * 0.35;
                return core * 1.6 + glow;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float x = i.uv.x;
                float y = i.uv.y - 0.5;
                float strike = floor(_Time.y * _StrikeRate);
                half3 color = 0;

                [unroll] for (int k = 0; k < 4; k++)
                {
                    if (k >= (int)_Bolts) break;
                    float s = Hash11(strike * 1.37 + i.seed + k * 17.3);
                    // Bolts flash on and off independently.
                    float on = step(0.3, Hash11(strike * 3.1 + i.seed * 0.7 + k * 5.1));
                    float flash = (0.5 + 0.8 * Hash11(strike + k * 2.9 + i.seed)) * on;
                    float off = BoltOffset(x, s);
                    float b = Bolt(abs(y - off), _Width);

                    // A short branch splitting off the main bolt.
                    float bStart = 0.15 + 0.6 * Hash11(s * 9.1);
                    float bLen = 0.12 + 0.2 * Hash11(s * 4.7);
                    float bx = (x - bStart) / bLen;
                    if (bx > 0.0 && bx < 1.0)
                    {
                        float dir = Hash11(s * 2.3) > 0.5 ? 1.0 : -1.0;
                        float branchOff = BoltOffset(bStart, s) + dir * bx * 0.18 + (ValueNoise2D(float2(bx * 8.0, s * 21.0)) - 0.5) * 0.06;
                        b += Bolt(abs(y - branchOff), _Width * 0.6) * (1.0 - bx) * 0.8;
                    }

                    float core = 1.0 - smoothstep(_Width * 0.3, _Width * 0.7, abs(y - off));
                    color += (_GlowColor.rgb * b + _CoreColor.rgb * core * 0.6) * flash;
                }

                // Fade to the strip's edges so the quad outline never shows.
                color *= saturate((0.5 - abs(y)) * 8.0);
                color = MixFogColor(color, half3(0, 0, 0), i.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
