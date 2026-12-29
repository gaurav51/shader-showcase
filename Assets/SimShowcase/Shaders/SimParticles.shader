// Draws the particle buffer straight from the GPU, two triangles each, with no mesh. Particles off
// the focal plane grow into soft discs and dim by their area, which is how a lens blurs.
// They go to their own half-float target: a million faint lights would round to nothing in the
// camera's 11-bit one.
Shader "SimShowcase/Particles"
{
    Properties
    {
        _Brightness ("Brightness", Float) = 0.06
        _Pixel ("Smallest Size (pixels at 1080p)", Float) = 1.3
        _Aperture ("Lens Blur", Float) = 0.45
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend One One
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Particle
            {
                float4 pos;
                float4 vel;
            };
            StructuredBuffer<Particle> _Particles;

            CBUFFER_START(UnityPerMaterial)
                float _Brightness;
                float _Pixel;
                float _Aperture;
            CBUFFER_END
            float4x4 _ViewProj;
            float2 _Target;     // pixels
            float _Focus;       // distance that is sharp
            float _Hue;         // palette offset, drifts as the shapes change

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                nointerpolation half3 color : TEXCOORD1;
            };

            // four chosen colours joined in a loop: deep blue, teal, rose, amber
            float3 Ramp(float t)
            {
                static const float3 c[4] = { float3(0.06, 0.13, 1.0), float3(0.02, 0.62, 0.75), float3(1.0, 0.14, 0.42), float3(1.0, 0.50, 0.10) };
                t = frac(t) * 4.0;
                int k = (int)t;
                return lerp(c[k], c[(k + 1) & 3], smoothstep(0.0, 1.0, t - k));
            }

            Varyings vert(uint vid : SV_VertexID)
            {
                static const float2 corners[6] = { float2(-1, -1), float2(1, -1), float2(1, 1), float2(-1, -1), float2(1, 1), float2(-1, 1) };
                Particle p = _Particles[vid / 6];
                float2 c = corners[vid % 6];

                Varyings o;
                o.positionCS = mul(_ViewProj, float4(p.pos.xyz, 1.0));
                float depth = o.positionCS.w;
                float unit = _Target.y / 1080.0;
                float blur = abs(1.0 / max(depth, 0.5) - 1.0 / _Focus) * 100.0 * _Aperture;
                float size = min(_Pixel + blur, 14.0);
                o.positionCS.xy += c * size * unit * 2.0 / _Target * depth;
                o.uv = c;

                float speed = length(p.vel.xyz);
                float3 col = Ramp(p.pos.w * 0.8 + _Hue);
                col = lerp(col, float3(1.3, 1.1, 0.9), saturate(speed * 0.05 - 0.15) * 0.7);
                col *= 1.0 + min(speed, 6.0) * 0.10;
                o.color = col * (_Brightness * _Pixel * _Pixel / (size * size));
                if (depth < 0.3) o.positionCS = float4(2, 2, 2, 1);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float r2 = dot(i.uv, i.uv);
                clip(1.0 - r2);
                return half4(i.color * (1.0 - r2), 0.0);
            }
            ENDHLSL
        }
    }
}
