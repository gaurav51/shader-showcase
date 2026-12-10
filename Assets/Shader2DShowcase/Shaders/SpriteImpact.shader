// Hit flash for any sprite. The sword strikes on its own every few seconds, and a click
// strikes again from that spot: the whole sprite slams to white, the channels split, cracks
// run out from the hit and a shock ring crosses the panel. Hover lights an outline.
Shader "Shader2D/Sprite Impact"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        _MainTex ("Sprite", 2D) = "white" {}
        _Split ("Chromatic Split", Range(0, 0.08)) = 0.028
        _CrackScale ("Crack Scale", Float) = 5
        [HDR] _FlashColor ("Flash", Color) = (3.2, 3.3, 3.6, 1)
        [HDR] _CrackColor ("Cracks", Color) = (1.6, 2.0, 2.8, 1)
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
                float _Split;
                float _CrackScale;
                half4 _FlashColor;
                half4 _CrackColor;
            CBUFFER_END

            float SampleA(float2 uv)
            {
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, saturate(uv)).a;
            }

            // A click replaces the demo strike until it finishes. Otherwise the blade is hit on a loop
            // so the panel is never a still image.
            float4 HitEvent()
            {
                const float period = 2.5;
                float phase = floor(_Time.y / period);
                float local = _Time.y - phase * period;
                float2 autoUV = float2(0.5, lerp(0.38, 0.78, Hash11(phase)));
                if (_Click.w > 0.5 && _Click.z < 1.7)
                    return _Click;
                return float4(autoUV, local, 1.0);
            }

            float Cracks(float2 uv, float2 origin)
            {
                float2 d = uv - origin;
                float r = length(d);
                float ang = atan2(d.y, d.x);
                float n = GFbm(float2(ang * 1.3 + origin.x * 9.0, log(r + 0.02) * 1.6 + _CrackScale), 4);
                float ridges = abs(frac(n * 5.0) - 0.5);
                float fw = max(fwidth(ridges), 1e-4);
                float ridge = smoothstep(0.16 + fw, 0.02, ridges);
                float branch = smoothstep(0.28, 0.6, Fbm(float2(ang * 2.2, r * 8.0), 3));
                float mask = smoothstep(0.0, 0.02, r) * smoothstep(0.85, 0.25, r);
                return ridge * branch * mask;
            }

            // Spokes always cross the sprite, so a thin blade still shows a fracture.
            float Spokes(float2 uv, float2 origin)
            {
                float2 d = uv - origin;
                float r = length(d);
                float ang = atan2(d.y, d.x);
                float f = abs(frac(ang * 6.0 / TAU) - 0.5);
                float fw = max(fwidth(f), 1e-4);
                float spoke = 1.0 - smoothstep(0.045, 0.045 + fw * 3.0, f);
                float mask = smoothstep(0.0, 0.025, r) * smoothstep(0.7, 0.2, r);
                return spoke * mask;
            }

            float Outline(float2 uv, float radius)
            {
                float a = SampleA(uv);
                float o = a;
                [unroll] for (int k = 0; k < 8; k++)
                {
                    float ang = (k + 0.5) * TAU / 8.0;
                    o = max(o, SampleA(uv + float2(cos(ang), sin(ang)) * radius));
                }
                return saturate(o - a);
            }

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 uv = i.uv;
                float4 hit = HitEvent();
                float punch = exp(-max(hit.z, 0.0) * 4.2) * step(0.5, hit.w);
                float2 from = uv - hit.xy;
                float dist = length(from);
                float2 dir = dist > 1e-4 ? from / dist : float2(1.0, 0.0);
                float split = _Split * punch * 1.6;

                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv) * i.color;
                half4 texR = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + dir * split);
                half4 texB = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv - dir * split);
                float alpha = tex.a;
                float3 rgb = float3(texR.r, tex.g, texB.b);

                // The whole sprite goes white, not just a speck at the click.
                rgb = lerp(rgb, _FlashColor.rgb, saturate(punch * lerp(0.55, 1.0, exp(-dist * 2.5))));

                float age = saturate(1.0 - hit.z / 1.6) * step(0.5, hit.w);
                float cracks = max(Cracks(uv, hit.xy), Spokes(uv, hit.xy)) * age;
                float ring = ClickRing(uv, hit, 0.75, 0.04, 1.15);

                float hover = _Pointer.z;
                float outline = Outline(uv, lerp(0.008, 0.016, hover));

                // A shine that walks the blade, stronger under the pointer.
                float glide = frac(uv.y * 0.85 - _Time.y * 0.22);
                float glint = exp(-pow((glide - 0.12) * 16.0, 2.0)) * exp(-abs(uv.x - 0.5) * 10.0);

                float3 col = rgb * alpha;
                col += _CrackColor.rgb * cracks * max(alpha, outline) * 1.6;
                col += _FlashColor.rgb * ring;
                col += lerp(_CrackColor.rgb, _FlashColor.rgb, hover) * outline * (0.55 + hover * 1.4 + punch);
                col += float3(1.6, 1.8, 2.2) * glint * alpha * (0.45 + hover);
                return half4(col, saturate(alpha + outline + ring));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
