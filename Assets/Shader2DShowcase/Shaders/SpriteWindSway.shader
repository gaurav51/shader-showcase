// Wind sway for foliage sprites, done in the fragment so it works on any sprite mesh. The UV
// lookup is sheared sideways by a sway that grows with height squared (roots stay put), made of
// a slow base wave, travelling gusts and a per-column flutter. The pointer pushes leaves away
// from it, and the tips get a sun-lit translucency where they bend.
Shader "Shader2D/Sprite Wind Sway"
{
    Properties
    {
        [HideInInspector] _Pointer ("Pointer (set by Shader2DPanel)", Vector) = (0.5, 0.5, 0, 0)
        [HideInInspector] _Click ("Click (set by Shader2DPanel)", Vector) = (0.5, 0.5, 1000, 0)
        _MainTex ("Sprite", 2D) = "white" {}
        _Strength ("Sway Strength", Range(0, 0.3)) = 0.07
        _Speed ("Wind Speed", Float) = 1.4
        _GustStrength ("Gust Strength", Range(0, 0.3)) = 0.08
        _Flutter ("Leaf Flutter", Range(0, 0.05)) = 0.012
        _RootHeight ("Root Height (UV)", Range(0, 0.5)) = 0.08
        _PushRadius ("Pointer Push Radius", Range(0.05, 0.8)) = 0.25
        _PushStrength ("Pointer Push Strength", Range(0, 0.4)) = 0.14
        [HDR] _TipLight ("Tip Light", Color) = (1.2, 1.3, 0.5, 1)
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
                float _Strength;
                float _Speed;
                float _GustStrength;
                float _Flutter;
                float _RootHeight;
                float _PushRadius;
                float _PushStrength;
                half4 _TipLight;
            CBUFFER_END

            half4 frag(Varyings2D i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _Time.y * _Speed;
                float h = saturate((uv.y - _RootHeight) / (1.0 - _RootHeight));
                float bend = h * h;

                float baseWave = sin(t * 1.3) * 0.6 + sin(t * 0.47 + 1.3) * 0.4;
                float gust = GradientNoise(float2(uv.x * 1.5 - t * 0.9, t * 0.25)) - 0.5;
                float flutter = sin(uv.x * 38.0 + t * 7.0 + uv.y * 9.0) * _Flutter * h;
                float sway = (baseWave * _Strength + gust * 2.0 * _GustStrength) * bend + flutter;

                // Push away from the pointer (in the sheared space, approximately).
                float2 toP = uv - _Pointer.xy;
                float pushFall = exp(-dot(toP, toP) / (_PushRadius * _PushRadius));
                float push = sign(toP.x) * pushFall * _PushStrength * _Pointer.z * bend;
                sway += push * 1.5;

                float2 suv = uv - float2(sway, abs(sway) * 0.25 * h); // tips dip slightly as they bend
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, suv) * i.color;

                // Light the tips as they bend toward the sun (upper right).
                float lit = saturate(sway * 8.0 + 0.3) * h;
                float3 rgb = tex.rgb * (0.85 + 0.25 * h) + _TipLight.rgb * lit * 0.35 * tex.g;
                return half4(rgb * tex.a, tex.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
