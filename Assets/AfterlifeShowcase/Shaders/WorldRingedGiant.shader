// Strange World II: the ringed giant. Everything is solved exactly instead of marched: the planet
// and moons are ray-sphere hits and the rings a ray-plane hit, so it stays sharp and cheap. Cloud
// bands are latitude pushed around by layered noise, with one great storm whose surroundings are
// twisted into a spiral. The rings shade the planet, and the planet's shadow cuts the rings.
Shader "StrangeWorlds/Ringed Giant"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Distance ("Camera Distance", Float) = 10
        _Radius ("Planet Radius", Float) = 3.2
        _RingInner ("Ring Inner Radius", Float) = 4.0
        _RingOuter ("Ring Outer Radius", Float) = 7.6
        _BandA ("Band Dark", Color) = (0.42, 0.20, 0.11, 1)
        _BandB ("Band Mid", Color) = (0.82, 0.55, 0.32, 1)
        _BandC ("Band Light", Color) = (0.95, 0.86, 0.70, 1)
        [HDR] _Sun ("Sunlight", Color) = (2.0, 1.8, 1.55, 1)
        [HDR] _Air ("Atmosphere", Color) = (0.45, 0.65, 1.1, 1)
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
                float _Distance;
                float _Radius;
                float _RingInner;
                float _RingOuter;
                half4 _BandA;
                half4 _BandB;
                half4 _BandC;
                half4 _Sun;
                half4 _Air;
            CBUFFER_END

            static const float3 SUN = float3(0.80, 0.34, -0.50);   // in the planet's frame, close to unit length

            float3 ToPlanet(float3 v)
            {
                v.xy = mul(Rot2(0.32), v.xy);
                v.yz = mul(Rot2(-0.24), v.yz);
                return v;
            }

            // nearest hit distance, or -1
            float Sphere(float3 ro, float3 rd, float3 c, float r)
            {
                float3 o = ro - c;
                float b = dot(o, rd);
                float h = b * b - dot(o, o) + r * r;
                if (h < 0.0) return -1.0;
                float t = -b - sqrt(h);
                return t > 0.0 ? t : -1.0;
            }

            // rgb = colour, a = opacity, at radius r
            float4 Ring(float r)
            {
                float x = (r - _RingInner) / (_RingOuter - _RingInner);
                if (x < 0.0 || x > 1.0) return 0;
                float fw = max(fwidth(r), 1e-4);
                float n = Noise3(float3(r * 5.0, 1.0, 0.0)) * 0.5 + lerp(Noise3(float3(r * 19.0, 2.0, 0.0)), 0.5, saturate(fw * 19.0)) * 0.3
                        + lerp(Noise3(float3(r * 70.0, 3.0, 0.0)), 0.5, saturate(fw * 70.0)) * 0.2;
                float a = smoothstep(0.22, 0.62, n) * smoothstep(0.0, 0.05, x) * smoothstep(1.0, 0.96, x);
                a *= 1.0 - 0.94 * smoothstep(0.03, 0.015, abs(x - 0.62));                 // the great gap
                float3 c = lerp(float3(0.75, 0.60, 0.45), float3(0.95, 0.90, 0.85), n) * lerp(0.75, 1.1, x);
                return float4(c, a * 0.92);
            }

            float3 Clouds(float3 n)
            {
                float T = AL_TIME;
                n.xz = mul(Rot2(T * 0.05), n.xz);

                // the great storm: twist the surface around its centre
                float3 eye = normalize(float3(0.73, -0.46, -0.48));
                float3 east = normalize(cross(float3(0, 1, 0), eye));
                float3 north = cross(eye, east);
                float2 e = float2(dot(n, east), dot(n, north));
                float ed = length(e * float2(1.0, 1.75));
                float inEye = smoothstep(0.34, 0.10, ed) * step(0.0, dot(n, eye));
                e = mul(Rot2(inEye * 5.0 - T * 0.12 * inEye), e);
                float3 s = lerp(n, east * e.x + north * e.y + eye * dot(n, eye), inEye);

                float3 q = s * float3(2.2, 7.0, 2.2);
                float w1 = Fbm3(q + float3(0.0, 0.0, T * 0.03)) - 0.47;
                float w2 = Fbm3(q * 2.3 + w1 * 3.5 + float3(T * 0.05, 0.0, 0.0)) - 0.47;
                float lat = n.y + w1 * 0.13 + w2 * 0.055;
                float b = Noise3(float3(lat * 9.0, 4.0, 1.0)) * 0.65 + Noise3(float3(lat * 24.0, 9.0, 1.0)) * 0.35;

                float3 c = lerp(_BandA.rgb, _BandB.rgb, smoothstep(0.25, 0.55, b));
                c = lerp(c, _BandC.rgb, smoothstep(0.55, 0.82, b));
                c *= 0.85 + w2 * 0.9;
                c = lerp(c, float3(0.80, 0.25, 0.12) * (0.8 + w2 * 1.6), smoothstep(0.24, 0.12, ed) * inEye);
                return lerp(c, float3(0.30, 0.42, 0.62), smoothstep(0.72, 0.98, abs(n.y)) * 0.75);
            }

            float3 Moon(float3 p, float3 n, float3 tint)
            {
                float crater = Fbm3(n * 5.0 + tint * 9.0);
                return tint * (0.45 + crater) * (pow(saturate(dot(n, SUN)), 0.8) * 1.5 + 0.015);
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 view = normalize(i.viewDirWS);
                float3 ro = ToPlanet(float3(2.0, 0.6, -_Distance));
                float3 rd = ToPlanet(view);
                float R = _Radius;

                float3 col = Stars(rd, 200.0) * 1.1 + Stars(rd, 80.0) * 0.7;
                float neb = Fbm3(rd * 2.2 + 8.0);
                col += lerp(float3(0.03, 0.05, 0.12), float3(0.22, 0.08, 0.16), neb) * pow(neb, 2.0) * 0.8;
                float sd = saturate(dot(rd, SUN));
                col += _Sun.rgb * (pow(sd, 3000.0) * 20.0 + pow(sd, 60.0) * 0.4);

                float depth = 1e5;
                float b = dot(ro, rd);
                float miss = sqrt(max(dot(ro, ro) - b * b, 0.0));                         // closest approach to the centre
                float3 closest = normalize(ro - rd * b);
                float day = smoothstep(-0.35, 0.5, dot(closest, SUN));
                col += _Air.rgb * exp(-max(miss - R, 0.0) * 7.0) * day * 0.7;             // atmosphere beyond the limb

                float t = Sphere(ro, rd, 0, R);
                if (t > 0.0)
                {
                    depth = t;
                    float3 p = ro + rd * t;
                    float3 n = p / R;
                    float ndl = dot(n, SUN);
                    float light = smoothstep(-0.08, 0.9, ndl) * 1.35;
                    float tr = -p.y / SUN.y;                                              // shadow of the rings
                    if (tr > 0.0) light *= 1.0 - Ring(length((p + SUN * tr).xz)).a * 0.82;
                    col = Clouds(n) * (light * _Sun.rgb * 0.55 + 0.006);
                    float rim = pow(1.0 - saturate(dot(n, -rd)), 3.0);
                    col += _Air.rgb * rim * smoothstep(-0.25, 0.5, ndl) * 0.9;
                    // storms flickering on the night side
                    float3 c = floor(n * 9.0);
                    float hit = step(0.93, Hash13(c + floor(AL_TIME * 2.5) * 3.7)) * exp(-frac(AL_TIME * 2.5) * 5.0);
                    float3 cp = frac(n * 9.0) - 0.5;
                    col += float3(0.6, 0.7, 1.4) * hit * exp(-dot(cp, cp) * 18.0) * smoothstep(0.0, -0.2, ndl) * saturate(dot(n, -rd));
                }

                // two moons
                float a1 = AL_TIME * 0.06 + 3.9, a2 = AL_TIME * 0.035 + 1.9;
                float3 m1 = float3(cos(a1) * 9.5, 0.25, sin(a1) * 9.5), m2 = float3(cos(a2) * 13.0, 1.6, sin(a2) * 13.0);
                float tm = Sphere(ro, rd, m1, 0.30);
                if (tm > 0.0 && tm < depth) { depth = tm; float3 p = ro + rd * tm; col = Moon(p, (p - m1) / 0.30, float3(0.85, 0.80, 0.72)); }
                tm = Sphere(ro, rd, m2, 0.48);
                if (tm > 0.0 && tm < depth) { depth = tm; float3 p = ro + rd * tm; col = Moon(p, (p - m2) / 0.48, float3(0.75, 0.50, 0.35)); }

                // rings, in front of or behind whatever was hit
                float tp = -ro.y / rd.y;
                float3 rp = ro + rd * tp;
                float4 ring = Ring(length(rp.xz));
                if (tp > 0.0 && tp < depth && ring.a > 0.0)
                {
                    float along = dot(rp, SUN);
                    float off = length(rp - SUN * along);
                    float shadow = along < 0.0 ? smoothstep(R * 0.97, R * 1.03, off) : 1.0;
                    float forward = pow(saturate(dot(rd, SUN)), 4.0) * 1.5;               // ice glows when back-lit
                    float3 c = ring.rgb * _Sun.rgb * (0.36 + forward) * (shadow * 0.98 + 0.02);
                    float wave = length(rp.xz) - AL_PULSE_AGE * 5.0 - R;                  // a click ripples outward
                    c += _Air.rgb * exp(-wave * wave * 6.0) * AL_PULSE * 4.0;
                    col = lerp(col, c, ring.a);
                }

                return RealmOut(col * (1.0 + AL_TRIP * 0.25), _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
