// Reality as a pane of glass. The mesh is a Voronoi-fractured disc: every vertex carries the centre
// of its shard, so the vertex shader can throw each shard as a rigid body and later run the same
// motion backwards. Intact shards copy the scene behind them exactly, so the pane is invisible until
// the cracks run through it. With _Hole on, the unbroken outline is drawn instead, as a window whose
// view rays continue into another universe.
Shader "VfxShowcase/BeyondShatter"
{
    Properties
    {
        [Toggle] _Hole ("Is The Window", Float) = 0
        [HDR] _Crack ("Crack Light", Color) = (1.5, 0.42, 1.9, 1)
        [HDR] _GasA ("Other Universe A", Color) = (0.95, 0.07, 0.16, 1)
        [HDR] _GasB ("Other Universe B", Color) = (0.10, 0.09, 0.75, 1)
        _TimeOffset ("Time Offset (s)", Float) = 0
        [Enum(Off, 0, On, 1)] _ZWrite ("ZWrite", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite [_ZWrite]
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "BeyondCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Hole;
                half4 _Crack, _GasA, _GasB;
                float _TimeOffset, _ZWrite;
            CBUFFER_END

            #define LOOP 14.0
            #define HIT 2.0
            #define BURST 3.6
            #define REWIND 9.5
            #define SEALED 12.2

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 shard : TEXCOORD0;      // xy = shard centre, z = random, w = distance to the shard's rim
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posOS : TEXCOORD0;
                float3 restOS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 posWS : TEXCOORD3;
                float4 shard : TEXCOORD4;
                float away : TEXCOORD5;
            };

            float LoopTime() { return fmod(_Time.y + _TimeOffset, LOOP); }

            // How far the explosion has run: fast start, slow drift, then the same thing in reverse.
            float Burst(float t, float radius)
            {
                float s = max(t - BURST - radius * 0.35, 0.0);
                float go = 0.75 * (1.0 - exp(-s * 2.4)) + 0.07 * s;
                return go * (1.0 - smoothstep(REWIND, SEALED - radius * 0.5, t));
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 pos = v.positionOS.xyz, n = v.normalOS;
                float2 c = v.shard.xy;
                float radius = length(c);
                float b = _Hole > 0.5 ? 0.0 : Burst(LoopTime(), radius) * smoothstep(0.98, 0.55, radius);
                float3 h = Hash33(float3(c * 37.0, v.shard.z * 19.0));
                float3 local = pos - float3(c, 0);
                float3 axis = normalize(h - 0.5 + 1e-3);
                float s_, c_;
                sincos(b * (2.0 + 5.0 * h.y), s_, c_);
                local = local * c_ + cross(axis, local) * s_ + axis * dot(axis, local) * (1.0 - c_);
                n = n * c_ + cross(axis, n) * s_ + axis * dot(axis, n) * (1.0 - c_);
                float3 fly = float3(c * (0.9 + 0.8 * h.x) + (h.xy - 0.5) * 0.5, (0.35 + 1.5 * h.z) * (1.15 - radius));
                pos = float3(c, 0) + local + fly * b;
                o.posOS = pos;
                o.restOS = v.positionOS.xyz;
                o.posWS = TransformObjectToWorld(pos);
                o.positionCS = TransformWorldToHClip(o.posWS);
                o.normalWS = TransformObjectToWorldNormal(n);
                o.shard = v.shard;
                o.away = b;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = LoopTime();
                float3 camOS = TransformWorldToObject(GetCameraPositionWS());
                if (_Hole > 0.5)
                {
                    float3 rd = normalize(i.posOS - camOS);
                    if (rd.z > 0.0) rd.z = -rd.z;                    // from behind, look into the mirror image
                    float3 col = AlienWorld(i.posOS * 0.8, rd, _GasA.rgb, _GasB.rgb, 1.9, t);
                    // light spilling round the broken lip
                    col += _Crack.rgb * 0.12 * smoothstep(0.7, 1.0, length(i.posOS.xy));
                    return half4(col, 1);
                }

                float3 v = normalize(GetCameraPositionWS() - i.posWS);
                float3 n = normalize(i.normalWS);
                if (dot(n, v) < 0.0) n = -n;
                float loose = saturate(i.away * 5.0);
                float fres = pow(1.0 - saturate(dot(n, v)), 2.0);

                // the piece of our world this shard still carries, split into colours as it tilts
                float2 uv = i.positionCS.xy / _ScaledScreenParams.xy;
                float2 bend = TransformWorldToViewNormal(n).xy * 0.10 * loose;
                float3 scene = float3(SampleSceneColor(uv + bend * 0.85).r, SampleSceneColor(uv + bend).g, SampleSceneColor(uv + bend * 1.15).b);
                float3 film = Spectrum(fres * 1.3 + i.shard.z * 0.6 + dot(n, float3(0.3, 0.5, 0.2)));
                float3 col = scene * lerp(1.0, 0.85, loose) + film * loose * (0.03 + 0.38 * fres);
                float glint = pow(saturate(dot(reflect(-v, n), normalize(float3(0.4, 0.8, 0.45)))), 60.0);
                col += glint * loose * 0.8;

                // cracks race out from the impact, glow until the burst, and flare again as they heal
                float reach = (t - HIT) / (BURST - HIT) * 1.35;
                float cracked = smoothstep(0.0, 0.12, reach - length(i.restOS.xy) - 0.15 * i.shard.z) * (1.0 - smoothstep(SEALED, SEALED + 0.9, t));
                float line_ = exp(-i.shard.w * 300.0) + 0.10 * exp(-i.shard.w * 45.0);
                float power = lerp(1.0, 0.35, loose) + 2.0 * exp(-abs(t - BURST) * 5.0) + 1.0 * exp(-abs(t - SEALED) * 4.0);
                col += _Crack.rgb * line_ * cracked * power;
                col += _Crack.rgb * exp(-dot(i.restOS.xy, i.restOS.xy) * 40.0) * exp(-abs(t - HIT) * 6.0) * 2.0;
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
