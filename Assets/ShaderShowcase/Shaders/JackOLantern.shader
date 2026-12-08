// Jack-o'-lantern. The pumpkin is a thin shell: the carved face is a signed-distance
// pattern in (angle, height) space, and front faces inside it are clipped away. With
// culling off, what you see through the holes are the back faces of the far wall,
// which are shaded as the candle-lit interior (flickering, brighter at the bottom).
// Around each cut the skin glows like thin, backlit flesh, and the outside gets a
// waxy wrap-lit orange with darker grooves.
// Technique family: seasonal props, carved and cut-out lanterns, holiday events.
Shader "ShaderShowcase/JackOLantern"
{
    Properties
    {
        _SkinColor ("Skin Color", Color) = (1.0, 0.45, 0.08, 1)
        _GrooveColor ("Groove Color", Color) = (0.55, 0.16, 0.04, 1)
        [HDR] _CandleColor ("Candle Color", Color) = (4.0, 1.9, 0.45, 1)
        _Ribs ("Rib Count", Float) = 10
        _Radius ("Radius", Float) = 0.5
        _HalfHeight ("Half Height", Float) = 0.38
        _Seed ("Flicker Seed", Float) = 0
        _Expression ("Expression (0 grin, 1 spooky)", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "LanternForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _SkinColor;
                half4 _GrooveColor;
                half4 _CandleColor;
                float _Ribs;
                float _Radius;
                float _HalfHeight;
                float _Seed;
                float _Expression;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionOS = v.positionOS.xyz;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            // Signed distance to a triangle (negative inside).
            float SdTri(float2 p, float2 a, float2 b, float2 c)
            {
                float2 e0 = b - a, e1 = c - b, e2 = a - c;
                float2 v0 = p - a, v1 = p - b, v2 = p - c;
                float2 pq0 = v0 - e0 * saturate(dot(v0, e0) / dot(e0, e0));
                float2 pq1 = v1 - e1 * saturate(dot(v1, e1) / dot(e1, e1));
                float2 pq2 = v2 - e2 * saturate(dot(v2, e2) / dot(e2, e2));
                float s = sign(e0.x * e2.y - e0.y * e2.x);
                float2 d = min(min(float2(dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                                   float2(dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
                                   float2(dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
                return -sqrt(d.x) * sign(d.y);
            }

            float SdEllipse(float2 p, float2 c, float2 r) { return (length((p - c) / r) - 1.0) * min(r.x, r.y); }
            float SdBox(float2 p, float2 c, float2 h) { float2 d = abs(p - c) - h; return length(max(d, 0)) + min(max(d.x, d.y), 0); }

            // Carved face in (angle around the front, height) space.
            float Face(float3 p)
            {
                float u = atan2(p.x, -p.z);                 // 0 at the front (-Z)
                float v = p.y / _HalfHeight;
                float2 q = float2(abs(u), v);               // mirror eyes
                float slant = lerp(0.0, 0.12, _Expression);
                float eye = SdTri(q, float2(0.18, 0.12 + slant), float2(0.6, 0.12 - slant), float2(0.38, 0.48));
                float nose = SdTri(float2(u, v), float2(-0.1, -0.06), float2(0.1, -0.06), float2(0.0, 0.14));
                float2 mp = float2(u, v);
                float mouth = max(SdEllipse(mp, float2(0, -0.2), float2(0.72, 0.36)), -SdEllipse(mp, float2(0, -0.02), float2(0.8, 0.3)));
                mouth = max(mouth, -SdBox(mp, float2(-0.22, -0.42), float2(0.06, 0.08)));
                mouth = max(mouth, -SdBox(mp, float2( 0.22, -0.30), float2(0.06, 0.08)));
                float d = min(min(eye, nose), mouth);
                return abs(u) < 1.5 ? d : 1.0;
            }

            half4 frag(Varyings i, bool frontFace : SV_IsFrontFace) : SV_Target
            {
                float t = _Time.y + _Seed * 17.0;
                float flick = 0.75 + 0.25 * (ValueNoise2D(float2(t * 7.0, _Seed)) * 0.7 + ValueNoise2D(float2(t * 17.0, _Seed + 3.0)) * 0.3);
                float3 p = i.positionOS;
                float d = Face(p);

                if (!frontFace)
                {
                    // Inside of the shell, lit by the candle.
                    float h = saturate(1.0 - (p.y + _HalfHeight) / (2.0 * _HalfHeight));
                    half3 inside = _CandleColor.rgb * flick * (0.35 + 0.65 * h * h);
                    return half4(MixFog(inside, i.fogFactor), 1);
                }
                clip(d);

                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));

                // Grooves between ribs.
                float ang = atan2(p.x, p.z);
                float groove = pow(abs(cos(ang * _Ribs * 0.5)), 6.0);
                half3 skin = lerp(_SkinColor.rgb, _GrooveColor.rgb, groove * 0.7);
                skin *= 0.85 + 0.3 * ValueNoise2D(float2(ang * 20.0, p.y * 30.0));

                float wrap = saturate(dot(N, light.direction) * 0.6 + 0.4);
                half3 color = skin * (wrap * light.color * lerp(0.4, 1.0, light.shadowAttenuation) + SampleSH(N));
                float3 H = normalize(light.direction + V);
                color += pow(saturate(dot(N, H)), 40.0) * 0.25 * light.color * light.shadowAttenuation;

                // Thin flesh glows around the cuts.
                float rim = 1.0 - smoothstep(0.0, 0.09, d);
                color += _CandleColor.rgb * flick * rim * rim * 0.55;

                return half4(MixFog(color, i.fogFactor), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
