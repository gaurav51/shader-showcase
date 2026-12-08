// Energy dome with impact ripples. A hex lattice is projected triplanar from object space; the
// fresnel rim, a slow upward energy flow and a soft glow where the dome cuts into the ground (from
// scene depth) give it volume. Up to eight hits (world position + age, set by VfxShieldHits from
// real particle collisions) each send out an expanding ring that lights the hex cells it crosses,
// plus a bright flash at the point of impact.
// Technique family: force fields, barriers, bubble shields, sci-fi domes.
Shader "VfxShowcase/HexShield"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (0.25, 0.9, 2.4, 1)
        [HDR] _HitColor ("Hit Colour", Color) = (2.5, 1.6, 0.7, 1)
        _HexScale ("Hex Scale", Float) = 7
        _RimPower ("Rim Power", Range(0.5, 8)) = 3
        _LineWidth ("Hex Line Width", Range(0.005, 0.15)) = 0.05
        _HitSpeed ("Ripple Speed (m/s)", Float) = 4
        _HitWidth ("Ripple Width (m)", Float) = 0.35
        _HitLife ("Ripple Life (s)", Float) = 1.4
        _GroundGlow ("Ground Intersection Glow", Float) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ShieldForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "VfxCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _HitColor;
                float _HexScale;
                float _RimPower;
                float _LineWidth;
                float _HitSpeed;
                float _HitWidth;
                float _HitLife;
                float _GroundGlow;
            CBUFFER_END

            // xyz = world position, w = age in seconds (large = inactive). Set per renderer.
            float4 _Hits[8];

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 normalOS : TEXCOORD3;
                float eyeDepth : TEXCOORD4;
                float fogFactor : TEXCOORD5;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.positionOS = v.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.normalOS = v.normalOS;
                o.eyeDepth = -TransformWorldToView(o.positionWS).z;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // Hex lattice: returns (edge distance 0 centre .. 0.5 edge, cell id).
            float3 Hex(float2 p)
            {
                const float2 s = float2(1.0, 1.7320508);
                float4 hc = floor(float4(p, p - float2(0.5, 1.0)) / s.xyxy) + 0.5;
                float4 h = float4(p - hc.xy * s, p - (hc.zw + 0.5) * s);
                float4 pick = dot(h.xy, h.xy) < dot(h.zw, h.zw) ? float4(h.xy, hc.xy) : float4(h.zw, hc.zw + 17.3);
                float2 q = abs(pick.xy);
                float e = max(dot(q, normalize(s)), q.x);
                return float3(e, pick.zw);
            }

            // Triplanar hex lines and per-cell random.
            float2 HexTri(float3 p, float3 n)
            {
                float3 w = pow(abs(n), 4.0);
                w /= dot(w, 1.0);
                float3 a = Hex(p.yz * _HexScale);
                float3 b = Hex(p.xz * _HexScale);
                float3 c = Hex(p.xy * _HexScale);
                float lineA = smoothstep(0.5 - _LineWidth, 0.5, a.x);
                float lineB = smoothstep(0.5 - _LineWidth, 0.5, b.x);
                float lineC = smoothstep(0.5 - _LineWidth, 0.5, c.x);
                float lines = lineA * w.x + lineB * w.y + lineC * w.z;
                float cell = Hash21(a.yz) * w.x + Hash21(b.yz + 3.1) * w.y + Hash21(c.yz + 7.7) * w.z;
                return float2(lines, cell);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float facing = abs(dot(N, V));
                float rim = pow(saturate(1.0 - facing), _RimPower);

                float2 hex = HexTri(i.positionOS, normalize(i.normalOS));
                float flow = ValueNoise3D(i.positionOS * 3.0 + float3(0, -_Time.y * 0.6, 0));
                float shimmer = step(0.93, frac(hex.y * 13.7 + _Time.y * 0.35));

                // Impacts.
                float hits = 0.0, flash = 0.0;
                [unroll] for (int k = 0; k < 8; k++)
                {
                    float age = _Hits[k].w;
                    float life = saturate(1.0 - age / _HitLife);
                    float d = distance(i.positionWS, _Hits[k].xyz);
                    float x = (d - age * _HitSpeed) / _HitWidth;
                    float ring = exp(-x * x);
                    hits += ring * life * life;
                    flash += exp(-d * 2.5) * saturate(1.0 - age * 3.0);
                }

                // Glow where the dome meets the floor.
                float2 suv = i.positionCS.xy / _ScaledScreenParams.xy;
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float ground = 1.0 - saturate((sceneDepth - i.eyeDepth) / 0.35);

                float3 col = _Color.rgb * (rim * 1.1 + hex.x * (0.18 + 0.35 * flow) + shimmer * 0.15 + ground * _GroundGlow + 0.02)
                           + _HitColor.rgb * (hits * (0.35 + hex.x * 2.5) + flash * 1.5);
                col = MixFogColor(col, float3(0, 0, 0), i.fogFactor);
                return half4(col, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
