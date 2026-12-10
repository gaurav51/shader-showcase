// Melee crescent. A thick arc sweeps through an angle, white at the leading edge and cooling
// to a dark trail, the readable slash used by action games. Hover aims the combo. Click plays
// three swings; otherwise one slow slash keeps the panel moving.
Shader "Shader2D/Crescent Slash"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        [HDR] _EdgeColor ("Edge", Color) = (3.0, 2.6, 1.8, 1)
        [HDR] _TrailColor ("Trail", Color) = (1.5, 0.18, 0.05, 1)
        _Background ("Background", Color) = (0.05, 0.015, 0.02, 1)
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
                half4 _EdgeColor;
                half4 _TrailColor;
                half4 _Background;
            CBUFFER_END

            float AimAngle()
            {
                float2 d = _Pointer.xy - 0.5;
                float hovered = atan2(d.y, d.x);
                float idle = _Time.y * 0.35;
                return lerp(idle, hovered, _Pointer.z);
            }

            // Coverage of one crescent plus how close this pixel is to the leading edge (0 tail, 1 head).
            float Crescent(float2 p, float ang, float radius, float thick, float arc, out float head)
            {
                float r = length(p);
                float a = atan2(p.y, p.x);
                float da = atan2(sin(a - ang), cos(a - ang));
                float radial = abs(r - radius);
                float fw = max(fwidth(radial), 1e-4);
                float across = 1.0 - smoothstep(thick, thick + fw * 2.0, radial);
                float along = 1.0 - smoothstep(arc, arc + 0.08, abs(da));
                head = saturate(1.0 - abs(da) / max(arc, 1e-3));
                head = pow(head, 2.2);
                return across * along * smoothstep(0.02, 0.08, r);
            }

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 p = i.uv - 0.5;
                float aim = AimAngle();
                float clicking = step(0.5, _Click.w) * step(_Click.z, 0.85);
                float clock = clicking > 0.5 ? _Click.z : frac(_Time.y / 1.7) * 1.7;

                float3 col = _Background.rgb;
                col += _TrailColor.rgb * exp(-length(p) * 3.2) * 0.35;

                float swings = clicking > 0.5 ? 3.0 : 1.0;
                [unroll] for (int s = 0; s < 3; s++)
                {
                    float use = step(s + 0.5, swings);
                    float start = s * 0.16;
                    float lt = clock - start;
                    float life = saturate(1.0 - lt / 0.5) * step(0.0, lt) * use;
                    float sweep = saturate(lt / 0.2);
                    float side = (s & 1) == 0 ? 1.0 : -1.0;
                    float ang = aim + lerp(-1.15, 1.15, sweep) * side;
                    float radius = lerp(0.2, 0.34, s / 2.0);
                    float head;
                    float m = Crescent(p, ang, radius, 0.055, 0.85, head) * life;
                    float3 tint = lerp(_TrailColor.rgb, _EdgeColor.rgb, head);
                    col += tint * m * (0.85 + head * 1.4);
                    float2 tip = radius * float2(cos(ang), sin(ang));
                    col += _EdgeColor.rgb * exp(-length(p - tip) * 40.0) * life * head;
                }

                col += _EdgeColor.rgb * ClickRing(i.uv, _Click, 0.7, 0.02, 0.6) * 0.4;
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
