// Bullet curtain. A spiral of shots orbits out of a core, and a stream aims itself at the
// pointer, which is the player's hitbox. Click fires a bomb: a ring that erases every bullet
// it passes, the clear used by bullet-hell games.
Shader "Shader2D/Danmaku"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        [HDR] _Pink ("Spiral", Color) = (2.4, 0.35, 0.9, 1)
        [HDR] _Cyan ("Aimed", Color) = (0.35, 1.6, 2.2, 1)
        _Background ("Background", Color) = (0.015, 0.01, 0.04, 1)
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
                half4 _Pink;
                half4 _Cyan;
                half4 _Background;
            CBUFFER_END

            float Bullet(float2 uv, float2 center, float scale)
            {
                float d = length(uv - center);
                return exp(-pow(d * scale, 2.0));
            }

            // 1 while this point has been swallowed by the bomb.
            float Cleared(float2 at)
            {
                if (_Click.w < 0.5 || _Click.z > 0.9) return 0.0;
                float radius = _Click.z * 0.85;
                return step(length(at - _Click.xy), radius);
            }

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _Time.y;
                float3 col = _Background.rgb;
                // Dim core so the source of the pattern reads.
                col += _Pink.rgb * exp(-length(uv - 0.5) * 10.0) * 0.15;

                [unroll] for (int n = 0; n < 18; n++)
                {
                    float fi = n;
                    float arm = fmod(fi, 3.0);
                    float ang = t * (0.55 + arm * 0.08) + fi * 0.55;
                    float rad = frac(t * 0.11 + fi * 0.053) * 0.46;
                    float2 c = 0.5 + float2(cos(ang), sin(ang)) * rad;
                    float alive = 1.0 - Cleared(c);
                    float b = Bullet(uv, c, 78.0) * alive;
                    float3 tint = arm < 0.5 ? _Pink.rgb : (arm < 1.5 ? _Cyan.rgb : lerp(_Pink.rgb, _Cyan.rgb, 0.5));
                    col += tint * b;
                    col += float3(2.2, 2.3, 2.5) * Bullet(uv, c, 160.0) * alive;
                }

                float2 aim = _Pointer.xy - 0.5;
                float aimL = length(aim);
                aim = aimL > 0.02 ? aim / aimL : float2(0.0, 1.0);
                float2 side = float2(-aim.y, aim.x);
                [unroll] for (int k = 0; k < 7; k++)
                {
                    float travel = frac(t * 0.32 + k / 7.0);
                    float spread = (k - 3.0) * 0.045 * travel;
                    float2 c = 0.5 + aim * (0.06 + travel * 0.42) + side * spread;
                    float alive = 1.0 - Cleared(c);
                    col += _Cyan.rgb * Bullet(uv, c, 90.0) * alive;
                    col += float3(2.0, 2.4, 2.6) * Bullet(uv, c, 180.0) * alive * 0.8;
                }

                // Player hitbox. The pointer is where you are; the ring is the graze radius.
                float2 player = lerp(float2(0.5, 0.72), _Pointer.xy, max(_Pointer.z, 0.35));
                float pd = length(uv - player);
                float graze = StrokeAA(pd - 0.035, 0.004);
                float core = exp(-pd * 80.0);
                col += float3(1.6, 0.25, 0.3) * graze * 1.3;
                col += float3(2.4, 2.5, 2.6) * core;

                float bomb = ClickRing(uv, _Click, 0.85, 0.025, 0.9);
                col += float3(2.6, 2.4, 1.6) * bomb * 1.4;
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
