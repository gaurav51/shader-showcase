// CRT monitor. The screen UV is barrel-distorted, the picture (any texture, scrolling here) is
// sampled per channel with a small convergence error, then multiplied by scanlines and an
// RGB aperture-grille mask. A rolling refresh bar, line wobble, vignette and phosphor bloom
// sell the tube; the plastic bezel and glass glare are drawn around it. Click = change channel
// (static burst and vertical roll).
Shader "Shader2D/CRT Monitor"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        _MainTex ("Picture", 2D) = "white" {}
        _Curvature ("Curvature", Range(0, 0.5)) = 0.22
        _ScanlineCount ("Scanlines", Float) = 220
        _MaskStrength ("Aperture Mask", Range(0, 1)) = 0.45
        _Convergence ("Convergence Error", Range(0, 0.01)) = 0.0025
        _ScrollSpeed ("Picture Scroll Speed", Float) = 0.03
        _Brightness ("Brightness", Float) = 1.5
        _BezelColor ("Bezel Colour", Color) = (0.022, 0.02, 0.019, 1)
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

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                SHADER2D_POINTER_PROPS
                float4 _MainTex_ST;
                float _Curvature;
                float _ScanlineCount;
                float _MaskStrength;
                float _Convergence;
                float _ScrollSpeed;
                float _Brightness;
                half4 _BezelColor;
            CBUFFER_END

            static const float2 kScreenHalf = float2(0.45, 0.4);
            static const float2 kScreenCenter = float2(0.5, 0.55);

            float3 Picture(float2 suv, float t, float roll)
            {
                float2 p = suv * float2(0.6, 0.92);  // show a slice of the (horizontally tiling) picture
                p.y = frac(p.y + roll);
                p.x += sin(p.y * 90.0 + t * 7.0) * 0.0007 + (Hash11(floor(p.y * 240.0) + floor(t * 20.0)) - 0.5) * 0.0006;
                p.x += t * _ScrollSpeed;
                float r = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, p + float2(_Convergence, 0)).r;
                float g = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, p).g;
                float b = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, p - float2(_Convergence, 0)).b;
                return float3(r, g, b);
            }

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _Time.y;

                // Screen space -> curved tube space.
                float2 sp = (uv - kScreenCenter) / kScreenHalf;       // -1..1 over the screen
                float2 cp = sp * (1.0 + _Curvature * dot(sp, sp) * float2(0.9, 1.1)) ;
                float2 suv = cp * 0.5 + 0.5;
                float tube = SdRoundBox(cp, float2(1.0, 1.0), 0.12);
                float onScreen = FillAA(tube * 0.25);

                // Channel change after a click.
                float clicked = step(0.5, _Click.w);
                float ch = _Click.z;
                float staticAmt = clicked * (1.0 - smoothstep(0.15, 0.55, ch));
                float roll = clicked * (1.0 - smoothstep(0.0, 0.7, ch)) * ch * 2.5;

                float3 pic = Picture(suv, t, roll);
                pic = pow(abs(pic), 1.1) * _Brightness;

                // Scanlines + aperture grille.
                float scan = 0.55 + 0.45 * pow(abs(sin(suv.y * _ScanlineCount * PI)), 1.5);
                float col3 = frac(uv.x * _ScanlineCount * 1.6);
                float3 mask = col3 < 0.333 ? float3(1, 0.35, 0.35) : (col3 < 0.666 ? float3(0.35, 1, 0.35) : float3(0.35, 0.35, 1));
                pic *= scan * lerp(1.0, mask * 1.6, _MaskStrength);

                // Rolling refresh bar and flicker.
                float bar = frac(suv.y - t * 0.15);
                pic *= 0.92 + 0.12 * smoothstep(0.0, 0.08, bar) * (1.0 - smoothstep(0.08, 0.2, bar));
                pic *= 0.97 + 0.03 * sin(t * 120.0);

                // Static noise.
                float noise = Hash21(floor(uv * 260.0) + floor(t * 50.0) * 13.1);
                pic = lerp(pic, noise.xxx * 1.2, staticAmt);
                pic += noise * 0.03;

                // Vignette inside the tube.
                float vig = saturate(1.0 - dot(cp * float2(0.6, 0.7), cp * float2(0.6, 0.7)));
                pic *= 0.3 + 0.7 * vig;
                pic *= 1.0 + _Pointer.z * 0.15;

                // Bezel: moulded plastic with a bevel and a power LED.
                float body = SdRoundBox(uv - float2(0.5, 0.5), float2(0.48, 0.47), 0.06);
                float bodyMask = FillAA(body);
                float bevel = smoothstep(-0.05, 0.0, tube * 0.25) * (1.0 - onScreen);
                float3 bezel = _BezelColor.rgb * (0.8 + 0.5 * uv.y) + bevel * 0.03;
                bezel += 0.012 * GFbm(uv * 90.0, 2);
                float led = FillAA(length(uv - float2(0.86, 0.07)) - 0.012);
                bezel = lerp(bezel, float3(0.2, 2.2, 0.6), led);
                float grill = step(0.5, frac(uv.x * 40.0)) * FillAA(SdBox(uv - float2(0.35, 0.07), float2(0.22, 0.014)));
                bezel *= 1.0 - grill * 0.4;

                float3 col = lerp(bezel, pic, onScreen);
                // Glass glare.
                float glare = exp(-pow((cp.x + cp.y * 0.6 + 0.9) / 0.25, 2.0)) * 0.12 + exp(-dot(cp - float2(-0.5, 0.6), cp - float2(-0.5, 0.6)) * 6.0) * 0.08;
                col += glare * onScreen;
                // Phosphor glow spilling onto the bezel lip.
                col += pic * 0.15 * saturate(1.0 - tube * 8.0) * (1.0 - onScreen);

                float3 bg = float3(0.02, 0.02, 0.03);
                col = lerp(bg, col, bodyMask);
                return half4(col * i.color.rgb, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
