// Stylised waterfall. Two modes share one shader:
//  Sheet (mode 0): uv.y runs down the fall. Two layers of stretched noise scroll
//    downward at different speeds to make streaks, which get brighter and whiter as
//    the water speeds up; foam boils at the lip and at the bottom, the sides break
//    into ragged, transparent edges, and the vertex shader adds a slight ripple.
//  Foam pool (mode 1): radial uv. Rings of foam are pushed outward from the impact
//    point and break up and fade with distance.
// Technique family: stylised adventure and platformer waterfalls.
Shader "ShaderShowcase/Waterfall"
{
    Properties
    {
        [Enum(Sheet,0,FoamPool,1)] _Mode ("Mode", Float) = 0
        _DeepColor ("Deep Color", Color) = (0.05, 0.35, 0.5, 1)
        _LightColor ("Light Color", Color) = (0.35, 0.8, 0.9, 1)
        _FoamColor ("Foam Color", Color) = (0.95, 1, 1, 1)
        _Speed ("Flow Speed", Float) = 1.2
        _StreakScale ("Streak Scale", Float) = 9
        _Radius ("Foam Pool Radius", Float) = 2.4
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "WaterfallForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Mode;
                half4 _DeepColor;
                half4 _LightColor;
                half4 _FoamColor;
                float _Speed;
                float _StreakScale;
                float _Radius;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float3 positionOS : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = v.positionOS.xyz;
                if (_Mode < 0.5)
                {
                    // Gentle ripple across the sheet, growing toward the bottom.
                    float t = _Time.y;
                    p += v.normalOS * sin(v.uv.y * 18.0 - t * 6.0 + v.uv.x * 7.0) * 0.03 * v.uv.y;
                }
                VertexPositionInputs pos = GetVertexPositionInputs(p);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.positionOS = v.positionOS.xyz;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half3 Shade(half3 albedo, float3 N, float3 positionWS, float foam)
            {
                Light light = GetMainLight(TransformWorldToShadowCoord(positionWS));
                float3 V = normalize(GetWorldSpaceViewDir(positionWS));
                float wrap = saturate(dot(N, light.direction) * 0.5 + 0.5);
                float sh = lerp(0.55, 1.0, light.shadowAttenuation);
                half3 c = albedo * (wrap * light.color * sh * 0.8 + SampleSH(N) * 0.9);
                float fres = pow(1.0 - saturate(abs(dot(N, V))), 4.0);
                c += (1.0 - foam) * fres * SampleSH(reflect(-V, N)) * 0.6;
                return c;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float t = _Time.y;
                float3 N = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                half3 albedo;
                float alpha, foam;

                if (_Mode < 0.5)
                {
                    float2 uv = i.uv;
                    // Water accelerates as it falls: streaks stretch and speed up.
                    float fall = uv.y * uv.y * 2.0 + uv.y;
                    float2 p1 = float2(uv.x * _StreakScale, fall * 1.4 - t * _Speed * 1.6);
                    float2 p2 = float2(uv.x * _StreakScale * 2.3 + 3.1, fall * 2.6 - t * _Speed * 2.7);
                    float n1 = ValueNoise2D(p1 * float2(1.0, 0.35));
                    float n2 = ValueNoise2D(p2 * float2(1.0, 0.3));
                    float n = n1 * 0.6 + n2 * 0.4;

                    float streak = smoothstep(0.52 - uv.y * 0.12, 0.72, n);
                    float lip = smoothstep(0.1, 0.0, uv.y) * (0.6 + 0.4 * n2);
                    float bottomNoise = ValueNoise2D(float2(uv.x * 14.0, uv.y * 10.0 - t * 4.0));
                    float bottom = smoothstep(0.72, 1.0, uv.y + bottomNoise * 0.18);
                    foam = saturate(max(streak * (0.4 + uv.y * 0.6), max(lip, bottom)));

                    albedo = lerp(_DeepColor.rgb, _LightColor.rgb, saturate(n * 1.3 - 0.15 + uv.y * 0.2));
                    albedo = lerp(albedo, _FoamColor.rgb, foam);

                    // Ragged, thinning side edges.
                    float side = min(uv.x, 1.0 - uv.x);
                    float edgeNoise = ValueNoise2D(float2(uv.x * 30.0, fall * 3.0 - t * _Speed * 2.0));
                    float edge = smoothstep(0.0, 0.07, side - edgeNoise * 0.05 * (0.3 + uv.y));
                    alpha = edge * lerp(0.72, 1.0, foam);
                }
                else
                {
                    // Foam pool: radial rings flowing out from the impact.
                    float2 q = i.positionOS.xz / _Radius;
                    float r = length(q);
                    float ang = atan2(q.y, q.x);
                    float rings = ValueNoise2D(float2(ang * 5.0, r * 7.0 - t * _Speed * 1.3));
                    float rings2 = ValueNoise2D(float2(ang * 11.0 + 4.0, r * 15.0 - t * _Speed * 2.1));
                    float n = rings * 0.6 + rings2 * 0.4;
                    float threshold = lerp(0.25, 0.75, saturate(r));
                    foam = smoothstep(threshold, threshold + 0.08, n);
                    float core = smoothstep(0.35, 0.0, r);
                    foam = saturate(foam + core);
                    albedo = lerp(_LightColor.rgb, _FoamColor.rgb, foam);
                    alpha = foam * smoothstep(1.0, 0.75, r) * 0.95;
                    N = float3(0, 1, 0);
                }

                half3 color = Shade(albedo, N, i.positionWS, foam);
                color = MixFog(color, i.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
