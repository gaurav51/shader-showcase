// A dragon drawn in stars. Every particle's place is computed on the GPU from its index alone:
// a hash decides which part it belongs to (scales, belly, fin, mane, head, horns, whiskers, stardust)
// and where on that part it sits. The body follows a path in time, so the point a fraction s down the
// spine is simply where the head was a moment ago, and the whole animal swims without a skeleton.
Shader "VfxShowcase/BeyondDragon"
{
    Properties
    {
        [HDR] _Head ("Head", Color) = (0.35, 1.5, 2.2, 1)
        [HDR] _Body ("Body", Color) = (0.42, 0.40, 2.4, 1)
        [HDR] _Tail ("Tail", Color) = (2.1, 0.22, 1.3, 1)
        [HDR] _Gold ("Mane And Fin", Color) = (2.6, 1.25, 0.30, 1)
        _Intensity ("Intensity", Float) = 1
        _Speed ("Speed", Float) = 0.42
        _TimeOffset ("Time Offset (s)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment CloudFrag
            #include "BeyondCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Head, _Body, _Tail, _Gold;
                float _Intensity, _Speed, _TimeOffset;
            CBUFFER_END

            #define BODY 3.9     // length of the animal, in path time

            float3 Path(float u)
            {
                return float3(5.6 * sin(u), 1.7 * sin(u * 1.5 + 0.6) + 0.35 * sin(u * 5.0), 3.4 * sin(u * 2.0) * 0.8 + 1.2 * cos(u));
            }

            void Frame(float u, out float3 p, out float3 T, out float3 N, out float3 B)
            {
                p = Path(u);
                T = normalize(Path(u + 0.02) - Path(u - 0.02));
                B = normalize(cross(float3(0, 1, 0), T));
                N = cross(T, B);
            }

            float Girth(float s)
            {
                return 0.50 * (0.62 + 0.38 * smoothstep(0.02, 0.28, s)) * pow(saturate(1.0 - s), 0.75) + 0.012;
            }

            float3 Ball(float2 h)
            {
                float z = h.x * 2.0 - 1.0, a = h.y * TAU;
                return float3(sqrt(1.0 - z * z) * float2(cos(a), sin(a)), z);
            }

            CloudVaryings vert(uint vid : SV_VertexID)
            {
                uint id = vid >> 2;
                float2 corner = CloudCorner(vid);
                float fi = (float)(id & 1023u), fj = (float)(id >> 10);
                float3 h = Hash33(float3(fi, fj, 3.7)), k = Hash33(float3(fj, 9.1, fi));
                float part = Hash31(float3(fi, 71.3, fj));
                float time = _Time.y + _TimeOffset;
                float headU = time * _Speed + 0.9;

                float s = 0, size = 0.016, light = 1;
                float3 P, T, N, B, pos, nrm = 0;
                float3 col = 0;
                float3 camOS = TransformWorldToObject(GetCameraPositionWS());

                if (part < 0.58)                    // scales
                {
                    s = h.x;
                    Frame(headU - s * BODY, P, T, N, B);
                    float a = h.y * TAU;
                    nrm = cos(a) * B + sin(a) * N;
                    pos = P + nrm * Girth(s);
                    // overlapping diamond scales: bright along the lower edge of each
                    float2 g = float2(s * 95.0, h.y * 16.0);
                    float row = floor(g.x);
                    float2 f = float2(frac(g.x), frac(g.y + 0.5 * fmod(row, 2.0)) - 0.5);
                    float rim = abs(f.x - 1.0 + 1.6 * f.y * f.y);
                    light = 0.22 + 1.9 * exp(-rim * rim * 40.0);
                    light *= lerp(1.0, 0.45, saturate(-sin(a)));                       // paler belly
                    light *= 1.0 + 1.6 * pow(0.5 + 0.5 * sin(s * 26.0 + time * 4.0), 8.0); // energy running to the head
                }
                else if (part < 0.72)               // dorsal fin: swept spines joined by a membrane
                {
                    s = 0.05 + 0.93 * h.x;
                    float teeth = s * 46.0, f = frac(teeth);
                    float reach = (0.35 + 0.65 * pow(f, 1.6)) * (0.42 + 0.35 * sin(3.14159 * saturate(s * 1.1))) * pow(1.0 - s, 0.35);
                    float up = pow(h.y, 0.7) * reach;
                    Frame(headU - (s + up * 0.035) * BODY, P, T, N, B);
                    pos = P + N * (Girth(s) + up) + B * (0.10 * up * sin(s * 30.0 - time * 5.0));
                    light = 0.35 + 1.5 * smoothstep(0.80, 1.0, f) + 0.9 * smoothstep(0.90, 1.0, h.y);
                    col = _Gold.rgb;
                }
                else if (part < 0.80)               // mane: strands that stream back and flutter
                {
                    float strand = floor(h.x * 90.0);
                    float3 q = Hash33(float3(strand, 2.0, 5.0));
                    float along = h.y;
                    s = 0.015 + 0.03 * q.x + along * (0.10 + 0.07 * q.y);
                    Frame(headU - s * BODY, P, T, N, B);
                    float a = lerp(-0.35, 3.49, q.z);
                    float lift = Girth(s) + (0.15 + 0.55 * q.x) * sin(along * 2.2) + 0.09 * along * sin(along * 7.0 - time * 6.0 + strand);
                    pos = P + (cos(a) * B + sin(a) * N) * lift + (k - 0.5) * 0.015;
                    light = 0.55 * (1.0 - 0.6 * along);
                    col = lerp(_Gold.rgb, _Head.rgb, along);
                }
                else if (part < 0.93)               // head
                {
                    Frame(headU, P, T, N, B);
                    s = 0;
                    float pick = k.x, open = 0.30 + 0.12 * sin(time * 0.9);
                    float3 e = Ball(h.xy), c, r;
                    float3 q;                       // x = side, y = up, z = forward
                    if (pick < 0.30)      { c = float3(0, 0.06, 0.12); r = float3(0.31, 0.30, 0.46); q = c + e * r; }
                    else if (pick < 0.52) { c = float3(0, 0.05, 0.66); r = float3(0.19, 0.13, 0.46); e.y = e.y < -0.3 ? -0.3 : e.y; q = c + e * r; q.y += 0.09 * smoothstep(0.85, 1.08, q.z); }
                    else if (pick < 0.66) { c = float3(0, -0.13, 0.50); r = float3(0.16, 0.06, 0.46); q = e * r; q.yz = mul(Rot2(-open), q.yz + float2(0, 0.40)); q += c - float3(0, 0, 0.40); }
                    else if (pick < 0.80)           // antlers, each with a branch
                    {
                        float a = h.z, sgn = h.x < 0.5 ? -1.0 : 1.0, br = step(0.68, h.y);
                        q = float3(sgn * (0.15 + 0.26 * a), 0.28 + 0.62 * a - 0.18 * a * a, 0.02 - 0.75 * a);
                        q += br * step(0.35, a) * (a - 0.35) * float3(sgn * 0.25, 0.42, 0.85);
                        q += (k.yzx - 0.5) * 0.05 * (1.1 - a);
                        e = float3(sgn, 1, 0);
                        col = _Gold.rgb;
                    }
                    else if (pick < 0.92)           // whiskers
                    {
                        float a = h.z, sgn = h.x < 0.5 ? -1.0 : 1.0;
                        q = float3(sgn * (0.14 + 0.75 * a - 0.2 * a * a), 0.02 + 0.30 * sin(a * 4.5 - time * 2.6 + sgn) * a, 1.0 - 2.0 * a * a);
                        q += (k.yzx - 0.5) * 0.02;
                        e = float3(sgn, 0, 0);
                        light = 1.3 * (1.0 - 0.8 * a);
                    }
                    else if (pick < 0.94)           // eyes
                    {
                        float sgn = h.x < 0.5 ? -1.0 : 1.0;
                        q = float3(sgn * 0.235, 0.17, 0.40) + Ball(k.yz) * 0.028;
                        e = float3(sgn, 0.3, 0.5);
                        col = float3(5.0, 3.2, 1.0);
                        size = 0.03;
                    }
                    else                            // teeth
                    {
                        float a = floor(h.z * 7.0) / 7.0, sgn = h.x < 0.5 ? -1.0 : 1.0, low = step(0.5, h.y);
                        float len = 0.09 * k.y;
                        q = float3(sgn * (0.15 - 0.09 * a * a) * (1.0 - 0.1 * k.y), 0.0, 0.0);
                        if (low > 0.5) q.yz = mul(Rot2(-open), float2(0.03 + len, 0.45 + 0.38 * a)) + float2(-0.13, 0.10);
                        else q.yz = float2(0.01 - len, 0.55 + 0.48 * a);
                        e = float3(sgn, 0, 0.3);
                        col = float3(1.6, 1.7, 1.9);
                    }
                    q *= 1.55;
                    pos = P + B * q.x + N * q.y + T * (q.z + 0.05);
                    nrm = normalize(B * e.x + N * e.y + T * e.z);
                    light *= pick < 0.66 ? 0.55 + 0.8 * k.z : 1.4;
                    size = max(size, 0.015);
                }
                else if (part < 0.945)              // the pearl it is always chasing
                {
                    P = Path(headU + 0.52);
                    float r = 0.17 * pow(h.z, 0.4);
                    pos = P + Ball(h.xy) * r * (1.0 + 0.1 * sin(time * 5.0)) + normalize(k - 0.5) * 0.55 * step(0.85, h.z) * frac(k.x + time * 0.4);
                    col = lerp(float3(2.6, 2.4, 2.0), _Gold.rgb, h.z);
                    light = 0.8;
                }
                else                                // stardust shed along the way
                {
                    float life = frac(h.z + time * 0.16);
                    s = h.x * 1.15;
                    Frame(headU - s * BODY, P, T, N, B);
                    pos = P + Ball(h.yz) * (Girth(min(s, 1.0)) + 0.9 * life) + float3(0, -0.3 * life, 0);
                    light = 2.2 * sin(3.14159 * life) * pow(0.5 + 0.5 * sin(time * (3.0 + 6.0 * k.x) + k.y * TAU), 4.0);
                    size = 0.02 + 0.03 * k.z * k.z;
                }

                if (dot(col, 1.0) == 0.0)
                    col = lerp(lerp(_Head.rgb, _Body.rgb, smoothstep(0.0, 0.35, s)), _Tail.rgb, smoothstep(0.4, 0.95, s));

                // particles on the far side of the body are dimmed so the form reads as solid
                if (dot(nrm, nrm) > 0.0)
                {
                    float f = dot(nrm, normalize(camOS - pos));
                    light *= f < 0.0 ? 0.07 : 0.55 + 1.5 * pow(1.0 - f, 3.0);
                }
                size *= 0.7 + 0.9 * k.y * k.y;
                light *= 0.75 + 0.5 * sin(time * 3.0 + k.z * 40.0);
                return CloudSprite(pos, size, col * light * _Intensity, corner);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
