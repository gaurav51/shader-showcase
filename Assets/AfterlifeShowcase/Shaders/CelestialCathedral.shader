// Realm III: the celestial cathedral. An Apollonian fractal (repeat, then invert in a sphere,
// many times) is carved by an arched nave, so its sides become lace-like walls and vaults of
// ivory stone with gold filigree. Fluted columns line the nave, the floor is a polished mirror
// (a second march for the reflection) and shafts of heaven-light fall through the holes,
// found by probing the fractal toward the light along the view ray.
Shader "Afterlife/Celestial Cathedral"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Speed ("Glide Speed", Float) = 0.55
        _ApoK ("Apollonian Inversion", Float) = 1.18
        _WorldScale ("Fractal Scale", Float) = 0.42
        [HDR] _Heaven ("Heaven Light", Color) = (3.0, 2.5, 1.7, 1)
        [HDR] _Gold ("Gold Filigree", Color) = (2.4, 1.5, 0.45, 1)
        _Stone ("Stone", Color) = (0.86, 0.82, 0.78, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Background" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Skybox" }
        Cull Front
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertRealm
            #pragma fragment frag
            #include "AfterlifeCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Fade;
                float _Speed;
                float _ApoK;
                float _WorldScale;
                half4 _Heaven;
                half4 _Gold;
                half4 _Stone;
            CBUFFER_END

            static const float FloorY = -1.5;

            float Apollonian(float3 p, out float4 orb)
            {
                float scale = 1.0;
                orb = 1e4;
                float k0 = _ApoK + 0.05 * sin(AL_TIME * 0.17) + AL_TRIP * 0.07 + AL_PULSE * 0.04;
                [loop] for (int i = 0; i < 7; i++)
                {
                    p = -1.0 + 2.0 * frac(0.5 * p + 0.5);
                    float r2 = dot(p, p);
                    orb = min(orb, float4(abs(p), r2));
                    float k = k0 / r2;
                    p *= k;
                    scale *= k;
                }
                return 0.25 * abs(p.y) / scale;
            }

            // Arched nave cross-section (2D SDF, negative inside): a box topped by a pointed arch.
            float Nave(float2 q)
            {
                float2 b = abs(q - float2(0, 0.25)) - float2(2.3, 1.75);
                float box = length(max(b, 0.0)) + min(max(b.x, b.y), 0.0);
                float arch = max(length(q - float2(-0.9, 1.9)), length(q - float2(0.9, 1.9))) - 3.2;
                return min(box, arch);
            }

            // material: 0 stone, 1 column, 2 floor
            float Map(float3 p, out float4 orb, out float mat)
            {
                float ws = _WorldScale;
                float stone = Apollonian(p * ws + float3(0.3, 0.9, 0.0), orb) / ws;
                stone = max(stone, -Nave(p.xy));
                float2 cq = float2(abs(p.x) - 1.75, Mod1(p.z, 3.2) - 1.6);
                float fl = 0.018 * cos(atan2(cq.y, cq.x) * 14.0);
                float column = length(cq) - 0.19 - fl - 0.05 * smoothstep(-1.2, -1.5, p.y);
                column = max(column, p.y - 2.2);
                float floorD = p.y - FloorY;
                float d = stone;
                mat = 0;
                if (column < d) { d = column; mat = 1; }
                if (floorD < d) { d = floorD; mat = 2; }
                return d;
            }

            float MapD(float3 p)
            {
                float4 o;
                float m;
                return Map(p, o, m);
            }

            float3 Normal(float3 p, float e)
            {
                const float2 k = float2(1, -1);
                return normalize(k.xyy * MapD(p + k.xyy * e) + k.yyx * MapD(p + k.yyx * e) +
                                 k.yxy * MapD(p + k.yxy * e) + k.xxx * MapD(p + k.xxx * e));
            }

            float March(float3 ro, float3 rd, int maxSteps, float maxT, out int steps)
            {
                float t = 0.02;
                steps = 0;
                [loop] for (int s = 0; s < maxSteps; s++)
                {
                    float d = MapD(ro + rd * t);
                    steps = s;
                    if (d < 0.0015 * t) return t;
                    t += d * 0.8;
                    if (t > maxT) break;
                }
                return -1.0;
            }

            float3 Sky(float3 rd, float3 L)
            {
                float c = saturate(dot(rd, L));
                float3 col = lerp(float3(0.25, 0.2, 0.42), float3(0.8, 0.68, 0.55), saturate(rd.y * 0.5 + 0.5)) * 0.5;
                col += _Heaven.rgb * (pow(c, 8.0) * 0.35 + pow(c, 90.0) * 3.0);
                return col;
            }

            float3 Shade(float3 p, float3 rd, float t, int steps, float3 L, out float mat)
            {
                float4 orb;
                Map(p, orb, mat);
                float3 n = Normal(p, 0.0008 + 0.0006 * t);
                float ao = saturate(1.0 - steps / 100.0);
                float diff = saturate(dot(n, L));
                float sky = 0.5 + 0.5 * n.y;
                float3 alb = _Stone.rgb;
                float3 em = 0;
                if (mat < 0.5)
                {
                    float vein = Fbm3(p * 1.7);
                    alb *= lerp(0.75, 1.05, vein);
                    float fil = exp(-orb.w * 9.0) + 0.6 * exp(-min(orb.x, orb.z) * 20.0);
                    float flow = 0.6 + 0.4 * sin(p.z * 0.8 - AL_TIME * 1.6 + orb.y * 6.0);
                    em = _Gold.rgb * fil * flow * (1.0 + AL_PULSE * 2.5);
                    alb = lerp(alb, _Gold.rgb * 0.4, saturate(fil));
                }
                else if (mat < 1.5)
                {
                    alb = lerp(_Stone.rgb, float3(1.0, 0.85, 0.55), 0.35);
                    float ring = pow(0.5 + 0.5 * sin(p.y * 9.0 - AL_TIME * 2.0), 20.0);
                    em = _Gold.rgb * ring * 0.6;
                }
                float3 col = alb * (diff * _Heaven.rgb * 0.3 + sky * float3(0.22, 0.2, 0.34)) * (0.2 + 0.8 * ao * ao);
                col += pow(1.0 - saturate(dot(n, -rd)), 4.0) * float3(0.6, 0.55, 0.9) * 0.5 * ao;
                return col + em;
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float z = AL_TIME * _Speed;
                float3 ro = float3(sin(AL_TIME * 0.11) * 0.35, 0.1 + 0.18 * sin(AL_TIME * 0.3), z);
                float3 L = normalize(float3(0.25, 0.85, 0.45));

                int steps;
                float t = March(ro, rd, 110, 45.0, steps);
                float3 col;
                float3 fogCol = Sky(rd, L) * 0.5;
                if (t > 0.0)
                {
                    float3 p = ro + rd * t;
                    float mat;
                    col = Shade(p, rd, t, steps, L, mat);
                    if (mat > 1.5)
                    {
                        // polished floor: march the reflection
                        float3 n = float3(0, 1, 0) + (Fbm3(p * 2.0) - 0.5) * float3(0.04, 0, 0.04);
                        n = normalize(n);
                        float3 rr = reflect(rd, n);
                        int s2;
                        float3 ro2 = p + n * 0.01;
                        float t2 = March(ro2, rr, 60, 30.0, s2);
                        float3 refl = Sky(rr, L);
                        if (t2 > 0.0)
                        {
                            float m2;
                            refl = Shade(ro2 + rr * t2, rr, t2, s2, L, m2);
                            refl = lerp(refl, fogCol, 1.0 - exp(-t2 * 0.05));
                        }
                        float fres = 0.35 + 0.6 * pow(1.0 - saturate(-rd.y), 4.0);
                        float tiles = step(0.5, frac(floor(p.x * 0.8) * 0.5 + floor(p.z * 0.8) * 0.5));
                        float3 base = lerp(float3(0.06, 0.05, 0.08), float3(0.16, 0.13, 0.12), tiles);
                        col = lerp(base, refl, fres);
                    }
                    col = lerp(col, fogCol, 1.0 - exp(-t * 0.035));
                }
                else
                {
                    col = Sky(rd, L);
                    t = 45.0;
                }

                // Shafts of light: probe toward the light at points along the ray.
                float shafts = 0.0;
                float jitter = Hash12(i.positionCS.xy);
                float span = min(t, 24.0);
                [loop] for (int k = 0; k < 14; k++)
                {
                    float st = (k + jitter) / 14.0 * span;
                    float3 sp = ro + rd * st;
                    float open = saturate(MapD(sp + L * 1.8) * 2.5);
                    shafts += open * exp(-st * 0.06);
                }
                shafts /= 14.0;
                float phase = 0.4 + 0.6 * pow(saturate(dot(rd, L)), 3.0);
                col += _Heaven.rgb * shafts * phase * (0.1 + AL_TRIP * 0.08);

                col += PulseRing(rd, float3(0, 0, 1)) * _Gold.rgb * 0.4;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
