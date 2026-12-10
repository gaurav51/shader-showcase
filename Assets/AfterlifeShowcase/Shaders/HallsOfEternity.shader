// Realm VI: the halls of eternity. An infinite Menger sponge: space is filled solid and a cross
// of corridors is cut out at every scale (repeat, fold, triple, four times). You drift down the
// widest corridor while the lattice slowly twists around you. Every surface is coloured by the
// level of the sponge that carved it, light pulses race along the halls and near misses glow.
Shader "Afterlife/Halls of Eternity"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Speed ("Drift Speed", Float) = 0.9
        _Scale ("Sponge Scale", Float) = 0.38
        _Twist ("Twist", Float) = 0.035
        [HDR] _PulseColor ("Pulse Colour", Color) = (0.6, 2.4, 2.8, 1)
        [HDR] _FogColor ("Fog Colour", Color) = (0.08, 0.02, 0.14, 1)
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
                float _Scale;
                float _Twist;
                half4 _PulseColor;
                half4 _FogColor;
            CBUFFER_END

            // Corridor the camera travels along: centre of the widest tunnel.
            static const float2 Axis = float2(0.0, 0.0);

            float Map(float3 p, out float level)
            {
                // Twist the lattice around the travel axis.
                float2 q = p.xy - Axis;
                q = mul(Rot2(p.z * _Twist * (0.4 + AL_TRIP) + sin(AL_TIME * 0.1) * 0.4), q);
                p.xy = q + Axis;

                float3 sp = p * _Scale;
                float d = -1e5;
                float s = 1.0;
                level = 0;
                [loop] for (int m = 0; m < 4; m++)
                {
                    float3 a = Mod3(sp * s, 2.0) - 1.0;
                    s *= 3.0;
                    float3 r = abs(1.0 - 3.0 * abs(a));
                    float da = max(r.x, r.y), db = max(r.y, r.z), dc = max(r.z, r.x);
                    float c = (min(da, min(db, dc)) - 1.0) / s;
                    if (c > d) { d = c; level = m; }
                }
                return d / _Scale;
            }

            float3 LevelColor(float lv)
            {
                float3 c0 = float3(0.22, 0.16, 0.55), c1 = float3(0.95, 0.22, 0.7), c2 = float3(0.15, 0.85, 0.95), c3 = float3(1.0, 0.75, 0.3);
                float3 c = lv < 0.5 ? c0 : (lv < 1.5 ? c1 : (lv < 2.5 ? c2 : c3));
                return lerp(c, Spectrum(lv * 0.25 + AL_TIME * 0.03), 0.25 + 0.3 * AL_TRIP);
            }

            float MapD(float3 p)
            {
                float l;
                return Map(p, l);
            }

            float3 Normal(float3 p, float e)
            {
                const float2 k = float2(1, -1);
                return normalize(k.xyy * MapD(p + k.xyy * e) + k.yyx * MapD(p + k.yyx * e) +
                                 k.yxy * MapD(p + k.yxy * e) + k.xxx * MapD(p + k.xxx * e));
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                rd.xy = mul(Rot2(sin(AL_TIME * 0.08) * 0.35), rd.xy);
                float z0 = AL_TIME * _Speed;
                float3 ro = float3(Axis + float2(sin(AL_TIME * 0.21), cos(AL_TIME * 0.17)) * 0.12, z0);

                float t = 0.02, d = 1.0, level = 0.0;
                float3 glow = 0;
                bool hit = false;
                int steps = 0;
                [loop] for (steps = 0; steps < 120; steps++)
                {
                    float3 p = ro + rd * t;
                    d = Map(p, level);
                    glow += LevelColor(level) * exp(-max(d, 0.0) * 30.0) * 0.01;
                    if (d < 0.001 * t) { hit = true; break; }
                    t += d * 0.7;
                    if (t > 40.0) break;
                }

                float3 col = _FogColor.rgb;
                if (hit)
                {
                    float3 p = ro + rd * t;
                    float3 n = Normal(p, 0.0005 + 0.0005 * t);
                    float lv;
                    Map(p, lv);
                    float3 alb = LevelColor(lv);
                    float ao = saturate(1.0 - steps / 120.0);
                    ao = ao * ao;
                    // a lantern travelling with the viewer plus a cool fill
                    float3 toCam = normalize(ro - p);
                    float head = saturate(dot(n, toCam)) / (1.0 + t * t * 0.02);
                    float fill = 0.5 + 0.5 * dot(n, normalize(float3(0.3, 0.8, -0.2)));
                    col = alb * (head * 0.9 + fill * 0.15) * ao;
                    // light pulses racing along the halls, brightest on edges (deeper levels)
                    float pulse = pow(0.5 + 0.5 * sin(p.z * 0.9 - AL_TIME * 4.0 + lv * 1.7), 18.0);
                    col += _PulseColor.rgb * pulse * (0.3 + lv * 0.35) * ao;
                    col += pow(1.0 - saturate(dot(n, -rd)), 5.0) * alb * 0.6;
                    col = lerp(col, _FogColor.rgb, 1.0 - exp(-t * 0.1));
                }
                col += glow * (1.0 + AL_TRIP * 1.5);
                // Distant light at the end of the corridor
                col += _PulseColor.rgb * pow(saturate(rd.z), 300.0) * 2.0;
                col += PulseRing(rd, float3(0, 0, 1)) * _PulseColor.rgb * 0.5;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
