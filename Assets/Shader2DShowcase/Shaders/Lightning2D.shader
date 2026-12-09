// Procedural 2D lightning. Each strike picks a target (the pointer while hovering, else a random
// spot on the ground) and draws a bolt as a distance field to a centre line displaced by
// jagged multi-octave 1D noise that is pinned at both ends. Three branches fork off the main
// channel. The strike envelope flashes, re-strikes and decays, lighting the clouds and the
// ground. Click to strike exactly where you clicked.
Shader "Shader2D/Lightning 2D"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        [HDR] _BoltColor ("Bolt Colour", Color) = (1.1, 1.4, 3.2, 1)
        _StrikeRate ("Strikes / s", Float) = 0.7
        _Jaggedness ("Jaggedness", Range(0, 0.3)) = 0.12
        _CoreWidth ("Core Width", Range(0.001, 0.02)) = 0.004
        _GlowWidth ("Glow Width", Range(0.01, 0.2)) = 0.05
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert2D
            #pragma fragment frag
            #include "Shader2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                SHADER2D_POINTER_PROPS
                half4 _BoltColor;
                float _StrikeRate;
                float _Jaggedness;
                float _CoreWidth;
                float _GlowWidth;
            CBUFFER_END

            // Piecewise-linear noise: sharp kinks like a real discharge path.
            float Jag(float x, float seed)
            {
                float i = floor(x);
                float f = frac(x);
                return lerp(Hash21(float2(i, seed)), Hash21(float2(i + 1.0, seed)), f) * 2.0 - 1.0;
            }

            float JagFbm(float x, float seed)
            {
                return Jag(x * 6.0, seed) * 0.55 + Jag(x * 15.0, seed + 3.1) * 0.28 + Jag(x * 38.0, seed + 7.7) * 0.14 + Jag(x * 90.0, seed + 1.3) * 0.06;
            }

            // Distance to a jagged bolt from a to b. Returns x = distance, y = progress along it.
            float2 Bolt(float2 p, float2 a, float2 b, float seed, float amp)
            {
                float2 ab = b - a;
                float len = length(ab);
                float2 dir = ab / len;
                float2 nrm = float2(-dir.y, dir.x);
                float2 ap = p - a;
                float s = dot(ap, dir) / len;
                float sc = saturate(s);
                float off = JagFbm(sc, seed) * amp * len * sin(sc * PI);
                float perp = dot(ap, nrm) - off;
                float along = (s - sc) * len;           // distance past the ends
                return float2(sqrt(perp * perp + along * along), sc);
            }

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _Time.y;

                // Strike timing: auto strikes, or the last click when it is recent.
                float clicked = step(0.5, _Click.w) * step(_Click.z, 1.2);
                float idx = floor(t * _StrikeRate);
                float phase = frac(t * _StrikeRate) / _StrikeRate; // seconds into this strike
                float seed = idx * 1.618;
                float2 target = float2(0.15 + 0.7 * Hash11(seed + 2.0), 0.12);
                target = lerp(target, float2(_Pointer.x, max(_Pointer.y, 0.05)), _Pointer.z);
                if (clicked > 0.5)
                {
                    phase = _Click.z;
                    seed = _Click.w * 3.7;
                    target = _Click.xy;
                }
                // While hovering, keep it crackling continuously toward the pointer.
                float hoverCrackle = _Pointer.z * (1.0 - clicked);
                seed += hoverCrackle * floor(t * 14.0);

                float env = exp(-phase * 7.0) + 0.7 * exp(-abs(phase - 0.13) * 45.0) + 0.5 * exp(-abs(phase - 0.27) * 50.0);
                env = max(env, hoverCrackle * (0.55 + 0.45 * Hash11(floor(t * 24.0))));
                env = saturate(env);

                float2 src = float2(0.5 + (Hash11(seed + 9.0) - 0.5) * 0.3, 0.97);

                // Sky: storm gradient + clouds lit by the flash.
                float3 col = lerp(float3(0.05, 0.06, 0.1), float3(0.01, 0.01, 0.03), uv.y);
                float clouds = GFbm(float2(uv.x * 3.0 + t * 0.03, uv.y * 5.0), 5);
                float cloudMask = smoothstep(0.62, 1.0, uv.y + clouds * 0.25);
                float3 cloudCol = lerp(float3(0.08, 0.08, 0.12), float3(0.75, 0.8, 1.1), env * (0.6 + 0.4 * clouds));
                col = lerp(col, cloudCol, cloudMask);
                col += _BoltColor.rgb * env * 0.06;

                // Ground silhouette.
                float groundH = 0.1 + (Fbm(float2(uv.x * 4.0, 1.0), 3) - 0.5) * 0.06;
                float ground = FillAA(uv.y - groundH);
                float3 groundCol = float3(0.02, 0.02, 0.03) + float3(0.3, 0.35, 0.6) * env * exp(-length(uv - target) * 6.0);
                col = lerp(col, groundCol, ground);

                // Main bolt and branches.
                float glow = 0.0, core = 0.0;
                float2 m = Bolt(uv, src, target, seed, _Jaggedness);
                core += exp(-m.x / _CoreWidth);
                glow += exp(-m.x / _GlowWidth);
                [unroll] for (int k = 0; k < 3; k++)
                {
                    float bs = 0.25 + 0.2 * k + Hash11(seed + k) * 0.1;
                    // Point on the main bolt at param bs.
                    float2 ab = target - src;
                    float2 nrm = normalize(float2(-ab.y, ab.x));
                    float2 bp = src + ab * bs + nrm * JagFbm(bs, seed) * _Jaggedness * length(ab) * sin(bs * PI);
                    float side = Hash11(seed + k * 5.0) > 0.5 ? 1.0 : -1.0;
                    float2 bend = mul(Rot2(side * (0.5 + Hash11(seed + k * 2.0) * 0.5)), ab * (0.25 + 0.15 * Hash11(seed + k * 11.0)));
                    float2 bm = Bolt(uv, bp, bp + bend, seed + 17.0 + k, _Jaggedness * 1.4);
                    float fade = 1.0 - bm.y;
                    core += exp(-bm.x / (_CoreWidth * 0.6)) * fade;
                    glow += exp(-bm.x / (_GlowWidth * 0.6)) * fade * 0.6;
                }
                col += (_BoltColor.rgb * glow * 0.5 + float3(2.5, 2.6, 3.0) * core) * env;
                // Impact flare on the ground.
                col += _BoltColor.rgb * exp(-length((uv - target) * float2(1.0, 2.5)) * 18.0) * env * 1.5;

                return half4(col * i.color.rgb, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
