// Draws the gas of Fire.compute: rays gather fire and lit smoke, bounce off a chrome sphere and a
// polished floor, and gather again. The second pass draws the embers.
Shader "SimShowcase/FireTrace"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off

        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "SimCommon.hlsl"
        #include "FireCommon.hlsl"
        float3 _EyeO, _EyeX, _EyeY, _EyeZ;           // camera in cells; X and Y reach the picture's edge
        ENDHLSL

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            float3 _KeyCol;
            float _Paint;                            // 0 = soot, 1 = coloured smoke
            float _Seed;

            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(uint id : SV_VertexID)
            {
                Varyings o;
                o.positionCS = GetFullScreenTriangleVertexPosition(id);
                o.uv = GetFullScreenTriangleTexCoord(id);
                return o;
            }

            float3 Hue(float h)
            {
                float3 c = saturate(abs(frac(h + float3(0.0, 0.6667, 0.3333)) * 6.0 - 3.0) - 1.0);
                return lerp(1.0, c * c * (3.0 - 2.0 * c), 0.85);
            }

            float2 Box(float3 ro, float3 rd)
            {
                float3 a = -ro / rd, b = (ROOM - ro) / rd, n = min(a, b), f = max(a, b);
                return float2(max(max(max(n.x, n.y), n.z), 0.0), min(min(f.x, f.y), f.z));
            }

            // light gathered along a ray, and what is left of whatever lies behind
            float4 Gather(float3 ro, float3 rd, float stop, int steps, float grain)
            {
                float2 b = Box(ro, rd);
                b.y = min(b.y, stop);
                float4 sum = float4(0, 0, 0, 1);
                if (b.y <= b.x) return sum;
                float dt = (b.y - b.x) / steps, t = b.x + dt * grain;
                float mu = dot(rd, _Key);
                float phase = 0.7 + 0.9 * pow(saturate(mu * 0.5 + 0.5), 4.0);
                for (int k = 0; k < steps; k++, t += dt)
                {
                    float3 p = ro + rd * t;
                    float4 g = Gas(p);
                    float2 rim = min(p.xz, ROOM.xz - p.xz);
                    g *= smoothstep(2.0, 20.0, min(rim.x, rim.y));                     // no hard edge where the grid ends
                    if (g.x + g.z < 0.012) continue;
                    float3 uv = p / ROOM;
                    float shade = _Shade.SampleLevel(sampler_LinearClamp, uv, 0).r;
                    float3 glow = _Glow.SampleLevel(sampler_LinearClamp, uv, 0).rgb;
                    float3 tint = lerp(float3(0.42, 0.38, 0.36), Hue(g.w / max(g.z, 1e-3)), _Paint);
                    float3 lit = tint * (_KeyCol * shade * phase + glow * 2.4 + float3(0.020, 0.026, 0.042));
                    // Unburnt fuel is cooler and dark, which veins the fire. Flames are nearly opaque, so what shows is their surface, not a white sum of everything inside
                    float flame = smoothstep(0.08, 0.8, g.x) * 0.34, soot = g.z * 0.15, keep = exp(-(flame + soot) * dt);
                    sum.rgb += sum.a * (1.0 - keep) * (Fire(g.x * lerp(1.0, 0.35, smoothstep(0.05, 0.9, g.y))) * flame + lit * soot) / (flame + soot + 1e-4);
                    sum.a *= keep;
                    if (sum.a < 0.01) break;
                }
                return sum;
            }

            float3 Night(float3 rd)
            {
                float3 c = lerp(float3(0.020, 0.022, 0.032), float3(0.004, 0.005, 0.010), saturate(abs(rd.y) * 2.0));
                float lamp = saturate(dot(rd, _Key));
                return c + _KeyCol * (pow(lamp, 260.0) * 2.5 + pow(lamp, 12.0) * 0.05);
            }

            // lamp light left at p after the smoke and the sphere
            float Shadow(float3 p)
            {
                if (HitBall(p, _Key) > 0.0) return 0.0;
                float2 b = Box(p, _Key);
                float dt = (b.y - b.x) / 14.0, thick = 0.0;
                if (dt <= 0.0) return 1.0;
                for (int k = 0; k < 14; k++) thick += Gas(p + _Key * (b.x + dt * (k + 0.5))).z * dt;
                return exp(-thick * 0.10);
            }

            float3 Floor(float3 p, float dist)
            {
                float3 uv = float3(p.x, 1.0, p.z) / ROOM;
                float2 off = max(abs(p.xz - ROOM.xz * 0.5) - ROOM.xz * 0.5, 0.0);
                float away = length(off);
                float3 glow = _Glow.SampleLevel(sampler_LinearClamp, uv, 0).rgb * exp(-away * 0.022);
                float shade = Shadow(p);
                float2 g = abs(frac(p.xz / 36.0) - 0.5);
                float seam = smoothstep(0.492 - dist * 0.00001, 0.497, max(g.x, g.y));
                float4 h = Hash4(uint(int(floor(p.x / 36.0)) + 512) + uint(int(floor(p.z / 36.0)) + 512) * 1031u);
                float3 c = lerp(0.10, 0.15, h.x) * (1.0 - 0.7 * seam);
                float spot = exp(-dot(p.xz - ROOM.xz * 0.5, p.xz - ROOM.xz * 0.5) / 26000.0);
                return c * (_KeyCol * shade * spot * _Key.y + glow * 3.4 + 0.012);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 s = i.uv * 2.0 - 1.0;
                float3 rd = normalize(_EyeZ + _EyeX * s.x + _EyeY * s.y), ro = _EyeO;
                rd = abs(rd) < 1e-5 ? 1e-5 : rd;
                float grain = frac(52.9829189 * frac(dot(i.positionCS.xy + _Seed * 5.588238, float2(0.06711056, 0.00583715))));

                float3 col = 0.0, through = 1.0;
                [unroll] for (int bounce = 0; bounce < 3; bounce++)
                {
                    float ball = HitBall(ro, rd), ground = rd.y < 0.0 ? -ro.y / rd.y : -1.0;
                    bool onBall = ball > 0.01 && (ground < 0.0 || ball < ground), onFloor = !onBall && ground > 0.01;
                    float t = onBall ? ball : onFloor ? ground : 1e5;
                    float4 air = Gather(ro, rd, t, bounce == 0 ? 116 : bounce == 1 ? 52 : 26, grain);
                    col += through * air.rgb;
                    through *= air.a;
                    if (!onBall && !onFloor) { col += through * Night(rd); break; }
                    float3 p = ro + rd * t, n;
                    if (onBall)
                    {
                        n = normalize(p - _Ball.xyz);
                        through *= lerp(float3(0.80, 0.82, 0.86), 1.0, pow(1.0 - saturate(-dot(n, rd)), 5.0));
                    }
                    else
                    {
                        n = float3(0, 1, 0);
                        float far = exp(-t * 0.0022);
                        float3 q = p - _Ball.xyz;
                        float under = 1.0 - 0.75 * exp(-dot(q.xz, q.xz) / (_Ball.w * _Ball.w * 1.1)) * saturate(1.6 - _Ball.y / (_Ball.w * 1.8));
                        col += through * lerp(Night(rd), Floor(p, t) * under, far);
                        through *= (0.05 + 0.75 * pow(1.0 - saturate(-rd.y), 5.0)) * far;
                        n = normalize(n + (Hash4(uint(i.positionCS.x) + uint(i.positionCS.y) * 4096u).xyz - 0.5) * 0.02);
                    }
                    rd = reflect(rd, n);
                    rd = abs(rd) < 1e-5 ? 1e-5 : rd;
                    ro = p + n * 0.05;
                    if (max(through.r, through.b) < 0.02) break;
                }
                return half4(min(col, 30.0), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Blend One One

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            Texture3D<float4> _Vel;
            StructuredBuffer<float4> _Embers;
            float4x4 _ViewProj;                      // from cells

            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 col : TEXCOORD1; };

            Varyings vert(uint v : SV_VertexID, uint id : SV_InstanceID)
            {
                static const float2 CORNER[6] = { float2(-1, -1), float2(1, -1), float2(1, 1), float2(-1, -1), float2(1, 1), float2(-1, 1) };
                Varyings o;
                float4 e = _Embers[id];
                float3 d = e.xyz - _EyeO;
                float far = length(d), hit = HitBall(_EyeO, d / far);
                float size = e.w > 0.0 && !(hit > 0.0 && hit < far) ? 0.08 + 0.12 * Hash4(id).x : 0.0;
                // drawn out along its path, like a spark on film
                float3 path = _Vel.SampleLevel(sampler_LinearClamp, e.xyz / ROOM, 0).xyz / 95.0;
                path -= d / far * dot(path, d / far);
                float len = length(path);
                float3 along = len > 1e-3 ? path / len : normalize(_EyeX), across = cross(along, d / far);
                float3 p = e.xyz + along * CORNER[v].x * (size + min(len, 2.5) * step(1e-3, size)) + across * CORNER[v].y * size;
                o.positionCS = mul(_ViewProj, float4(p, 1.0));
                o.uv = CORNER[v];
                float hot = saturate(e.w);
                o.col = lerp(float3(1.0, 0.16, 0.02), float3(1.0, 0.45, 0.10), hot) * hot * 5.0;
                return o;
            }

            half4 frag(Varyings i) : SV_Target { return half4(i.col * saturate(1.0 - dot(i.uv, i.uv)), 0.0); }
            ENDHLSL
        }
    }
}
