// Chaos made visible: strange attractors drawn by streaks of light that ride their real trajectories.
// VfxAttractorField integrates each system once into a texture (one long orbit per attractor). A
// particle is just an index into that orbit which advances with time, so it moves exactly along the
// flow, and its streak is the short piece of orbit ahead of it. Every few seconds the whole swarm
// lets go of one attractor and re-forms as the next.
Shader "VfxShowcase/BeyondAttractor"
{
    Properties
    {
        [HDR] _Slow ("Slow", Color) = (0.10, 0.22, 1.6, 1)
        [HDR] _Mid ("Medium", Color) = (1.7, 0.18, 1.1, 1)
        [HDR] _Fast ("Fast", Color) = (2.6, 1.5, 0.45, 1)
        _Width ("Streak Width", Float) = 0.0035
        _Length ("Streak Length (samples)", Float) = 3
        _Speed ("Flow Speed (samples/s)", Float) = 22
        _Hold ("Seconds Per Attractor", Float) = 8
        _Intensity ("Intensity", Float) = 0.07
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
                half4 _Slow, _Mid, _Fast;
                float _Width, _Length, _Speed, _Hold, _Intensity, _TimeOffset;
            CBUFFER_END

            Texture2D<float4> _Orbits;
            // Must match VfxAttractorField: texture width, rows per attractor, attractors.
            #define ORBIT_W 2048u
            #define ORBIT_ROWS 64u
            #define ORBIT_N (ORBIT_W * ORBIT_ROWS)
            #define ATTRACTORS 4u

            float4 Fetch(uint which, uint k)
            {
                k %= ORBIT_N;
                return _Orbits.Load(int3(k % ORBIT_W, which * ORBIT_ROWS + k / ORBIT_W, 0));
            }

            float4 Orbit(uint which, uint k, float f) { return lerp(Fetch(which, k), Fetch(which, k + 1u), f); }

            CloudVaryings vert(uint vid : SV_VertexID)
            {
                uint id = vid >> 2;
                float2 corner = CloudCorner(vid);
                float rnd = Hash31(float3(id & 1023u, id >> 10, 4.2));
                float time = _Time.y + _TimeOffset;

                // where on the orbit the streak's two ends are
                float adv = time * _Speed + rnd;
                uint start = (id * 7919u) % ORBIT_N + (uint)adv;
                float f = frac(adv);
                uint ahead = (uint)max(_Length, 1.0);

                float phase = time / _Hold;
                uint a = (uint)phase % ATTRACTORS, b = (a + 1u) % ATTRACTORS;
                float m = smoothstep(0.0, 1.0, saturate((frac(phase) - 0.66 - 0.16 * rnd) / 0.18));
                float4 s0 = lerp(Orbit(a, start, f), Orbit(b, start, f), m);   // w = speed, 0..1 within its attractor
                float3 p0 = s0.xyz;
                float3 p1 = lerp(Orbit(a, start + ahead, f), Orbit(b, start + ahead, f), m).xyz;

                // in between, the swarm billows out and twists
                float loose = 4.0 * m * (1.0 - m);
                float3 puff = (Hash33(float3(id & 1023u, id >> 10, 8.8)) - 0.5) * loose * 0.45;
                p0 += puff; p1 += puff;
                float2x2 twist = Rot2(loose * 1.2 * (0.6 + length(p0.xz)));
                p0.xz = mul(twist, p0.xz);
                p1.xz = mul(twist, p1.xz);
                p0 *= 0.5; p1 *= 0.5;                       // same half-unit convention as the orb effects

                float len = length(p1 - p0);
                float speed = s0.w;
                float3 col = speed < 0.5 ? lerp(_Slow.rgb, _Mid.rgb, speed * 2.0) : lerp(_Mid.rgb, _Fast.rgb, speed * 2.0 - 1.0);
                float spark = rnd > 0.985 ? 14.0 : 1.0;      // a few bright travellers show the flow
                float scale = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));

                // a camera-facing ribbon from p0 to p1
                float3 w0 = TransformObjectToWorld(p0), w1 = TransformObjectToWorld(p1);
                float3 mid = 0.5 * (w0 + w1), view = GetCameraPositionWS() - mid;
                float3 axis = w1 - w0 + 1e-5;
                float3 side = normalize(cross(axis, view));
                float width = _Width * scale * 0.5 * (spark > 1.0 ? 1.8 : 1.0);
                float pixel = 1.4 * length(view) / (_ScaledScreenParams.y * abs(UNITY_MATRIX_P._m11));
                float w = max(width, pixel);
                float3 pos = mid + axis * (0.5 * corner.x) + normalize(axis) * corner.x * w + side * corner.y * w;

                CloudVaryings o;
                o.positionCS = TransformWorldToHClip(pos);
                if (len > 0.35) o.positionCS = 0;           // the seam where the stored orbit wraps round
                o.color = col * spark * _Intensity * (1.0 - 0.5 * loose) * width / w;
                o.uv = corner;
                return o;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
