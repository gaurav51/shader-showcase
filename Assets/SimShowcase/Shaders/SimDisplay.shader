// Turns the flat simulations into pictures. Each reads its texture as a height map as well as a
// colour, so ink has a wet surface, slime trails glow like veins and the Turing patterns look
// like poured, oil-slicked metal.
Shader "SimShowcase/Display"
{
    Properties
    {
        [NoScaleOffset] _Tex ("Simulation", 2D) = "black" {}
        [HideInInspector] _Mode ("Mode: 0 ink, 1 slime, 2 reaction, 3 sparks, 4 finished picture", Float) = 0
        [HideInInspector] _Fade ("Fade", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Tex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Tex_TexelSize;
                float _Mode;
                float _Fade;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            float4 Tap(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_Tex, sampler_LinearClamp, uv, 0); }

            float Height(float2 uv)
            {
                float4 c = Tap(uv);
                if (_Mode < 0.5) return sqrt(dot(c.rgb, 0.333)) * 1.1;
                if (_Mode < 1.5) return sqrt(dot(c.rgb, 1.0)) * 0.9;
                return pow(smoothstep(0.0, 0.36, c.y), 0.75) * 7.0;
            }

            float3 Normal(float2 uv, float s)
            {
                float2 e = _Tex_TexelSize.xy * s;
                float hx = Height(uv + float2(e.x, 0)) - Height(uv - float2(e.x, 0));
                float hy = Height(uv + float2(0, e.y)) - Height(uv - float2(0, e.y));
                return normalize(float3(-hx, -hy, 1.0));
            }

            // a studio of soft boxes to be reflected
            float3 Studio(float3 r)
            {
                float a = atan2(r.y, r.x);
                float3 c = lerp(float3(0.02, 0.02, 0.05), float3(0.10, 0.12, 0.22), r.y * 0.5 + 0.5);
                c += float3(1.7, 1.5, 1.3) * smoothstep(0.35, 0.65, dot(r, normalize(float3(-0.5, 0.75, 0.35))));
                c += float3(0.35, 0.65, 1.6) * smoothstep(0.55, 0.80, dot(r, normalize(float3(0.85, -0.25, 0.4))));
                c += float3(1.4, 0.25, 0.65) * smoothstep(0.70, 0.90, dot(r, normalize(float3(-0.55, -0.75, 0.3)))) * 0.8;
                return c;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                float4 c = Tap(uv);
                float3 col;
                if (_Mode < 0.5)
                {
                    float3 n = Normal(uv, 1.5);
                    float3 L = normalize(float3(-0.45, 0.65, 0.6));
                    float amount = saturate(dot(c.rgb, 0.5));
                    float spec = pow(saturate(dot(reflect(-L, n), float3(0, 0, 1))), 28.0);
                    col = c.rgb * (0.55 + 0.75 * saturate(dot(n, L)));
                    col += spec * amount * 0.55;
                    col += float3(0.006, 0.008, 0.018);
                }
                else if (_Mode < 1.5)
                {
                    float3 t = c.rgb;
                    float3 n = Normal(uv, 1.0);
                    float3 q = 1.0 - exp(-t * 0.22);
                    q += t * t * 0.0035;                                    // busy junctions burn
                    col = q.r * lerp(float3(0.55, 0.05, 0.16), float3(2.0, 0.95, 0.25), q.r)
                        + q.g * lerp(float3(0.02, 0.20, 0.45), float3(0.25, 1.70, 1.55), q.g)
                        + q.b * lerp(float3(0.22, 0.05, 0.50), float3(1.35, 0.55, 2.00), q.b);
                    col *= 0.45 + 0.75 * saturate(dot(n, normalize(float3(-0.4, 0.6, 0.7))));
                    col += float3(0.004, 0.006, 0.014);
                }
                else if (_Mode > 3.5) col = c.rgb;
                else if (_Mode > 2.5)
                {
                    float2 d = (uv - 0.5) * float2(1.78, 1.0);
                    col = c.rgb + lerp(float3(0.010, 0.012, 0.034), float3(0.001, 0.001, 0.004), saturate(length(d) * 1.3));
                }
                else
                {
                    float3 n = Normal(uv, 1.0);
                    float2 view = (uv - 0.5) * float2(1.5, 0.85);
                    float3 r = reflect(normalize(float3(view, -1.4)), n);
                    float v = smoothstep(0.02, 0.34, c.y);
                    // oil film: thicker where the metal pooled, and it shifts with the angle
                    float film = v * 0.9 + (1.0 - n.z) * 0.8 + uv.x * 0.5 + c.x * 0.4;
                    float3 oil = 0.55 + 0.45 * cos(6.2831853 * (film + float3(0.0, 0.33, 0.67)));
                    float3 metal = Studio(r) * lerp(1.0, oil * 1.5, 0.75);
                    float3 floorCol = float3(0.012, 0.010, 0.030) + float3(0.10, 0.02, 0.14) * smoothstep(1.0, 0.4, c.x);
                    col = lerp(floorCol, metal + oil * 0.06, smoothstep(0.02, 0.22, v));
                }
                float2 edge = uv - 0.5;
                col *= 1.0 - dot(edge, edge) * 0.7;
                return half4(col * _Fade, 1.0);
            }
            ENDHLSL
        }
    }
}
