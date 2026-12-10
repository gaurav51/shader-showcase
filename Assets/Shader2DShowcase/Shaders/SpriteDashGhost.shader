// Dash afterimages. The sprite lunges along an aim vector and leaves tinted copies behind it,
// squashed along the dash the way a platformer's dash reads at a glance. The dash loops; hover
// aims it and a click fires a fresh one.
Shader "Shader2D/Sprite Dash Ghost"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        _MainTex ("Sprite", 2D) = "white" {}
        [HDR] _GhostColor ("Ghost", Color) = (2.2, 0.35, 0.85, 1)
        _Distance ("Dash Distance", Range(0, 0.35)) = 0.16
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert2D
            #pragma fragment frag
            #include "Shader2DCommon.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                SHADER2D_POINTER_PROPS
                float4 _MainTex_ST;
                half4 _GhostColor;
                float _Distance;
            CBUFFER_END

            float2 Aim()
            {
                float2 d = _Pointer.xy - 0.5;
                float L = length(d);
                float2 hovered = L > 0.02 ? d / L : float2(1.0, 0.0);
                float2 idle = float2(cos(_Time.y * 0.65), sin(_Time.y * 0.65));
                return normalize(lerp(idle, hovered, _Pointer.z) + 1e-4);
            }

            // 0..1 envelope. A click replaces the looping demo dash.
            float DashAmount(out float age)
            {
                const float period = 2.1;
                float local = _Time.y - floor(_Time.y / period) * period;
                float demo = smoothstep(0.04, 0.1, local) * (1.0 - smoothstep(0.28, 0.7, local));
                age = local;
                if (_Click.w > 0.5 && _Click.z < 0.7)
                {
                    age = _Click.z;
                    return exp(-_Click.z * 3.4);
                }
                return demo;
            }

            float2 Squash(float2 uv, float2 dir, float amt)
            {
                float2 c = uv - 0.5;
                float along = dot(c, dir);
                float2 side = c - dir * along;
                along *= lerp(1.0, 0.7, amt);
                side *= lerp(1.0, 1.18, amt);
                return side + dir * along + 0.5;
            }

            half4 SampleSprite(float2 uv)
            {
                float inside = step(0.0, uv.x) * step(uv.x, 1.0) * step(0.0, uv.y) * step(uv.y, 1.0);
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, saturate(uv)) * inside;
            }

            half4 frag(Varyings2D i) : SV_Target
            {
                float age;
                float dash = DashAmount(age);
                float2 dir = Aim();
                float bob = sin(_Time.y * 3.0) * 0.008 * (1.0 - dash);

                float2 uv = Squash(i.uv - float2(0.0, bob), dir, dash);
                float2 lead = dir * dash * _Distance;
                half4 tex = SampleSprite(uv - lead) * i.color;

                // Ghosts sit back along the dash and are silhouette-tinted.
                float3 ghosts = 0;
                float ghostA = 0;
                [unroll] for (int k = 1; k <= 4; k++)
                {
                    float trail = k / 4.0;
                    float2 guv = uv - lead + dir * trail * _Distance * 1.35;
                    float a = SampleSprite(guv).a * dash * (1.05 - trail);
                    ghosts += _GhostColor.rgb * a * 0.55;
                    ghostA = max(ghostA, a * 0.65);
                }

                // The dasher flares toward the ghost colour at the start of the lunge.
                float3 rgb = lerp(tex.rgb, _GhostColor.rgb, saturate(dash * 0.45));
                float3 col = ghosts + rgb * tex.a;
                return half4(col, saturate(tex.a + ghostA));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
