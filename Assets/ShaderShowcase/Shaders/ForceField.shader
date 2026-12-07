// Energy shield: hex-cell lattice, fresnel rim, depth-based intersection glow where
// it cuts through geometry, twinkling cells and periodic impact ripples.
// Technique family: sci-fi shooter personal/vehicle shields and base domes.
// Needs the URP Depth Texture (enabled on the showcase camera).
Shader "ShaderShowcase/ForceField"
{
    Properties
    {
        [HDR] _Color ("Shield Color", Color) = (0.3, 0.9, 2.5, 1)
        [HDR] _IntersectColor ("Intersection Color", Color) = (2.5, 4, 6, 1)
        _FresnelPower ("Fresnel Power", Range(0.5, 8)) = 3
        _IntersectWidth ("Intersection Width", Range(0.01, 2)) = 0.35
        _HexScale ("Hex Scale", Float) = 14
        _HexLineWidth ("Hex Line Width", Range(0.005, 0.2)) = 0.04
        _PulseSpeed ("Pulse Speed", Float) = 0.4
        _ImpactInterval ("Impact Interval (s)", Float) = 1.6
        _BaseAlpha ("Base Alpha", Range(0, 1)) = 0.04
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForceField"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _IntersectColor;
                float _FresnelPower;
                float _IntersectWidth;
                float _HexScale;
                float _HexLineWidth;
                float _PulseSpeed;
                float _ImpactInterval;
                float _BaseAlpha;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float eyeDepth : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.positionOS = v.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.eyeDepth = -pos.positionVS.z;
                return o;
            }

            float HexDist(float2 p)
            {
                p = abs(p);
                return max(dot(p, normalize(float2(1.0, 1.7320508))), p.x);
            }

            // Returns xy = local cell coords, zw = cell id.
            float4 HexGrid(float2 uv)
            {
                const float2 r = float2(1.0, 1.7320508);
                const float2 h = r * 0.5;
                float2 a = (uv - r * floor(uv / r)) - h;
                float2 b = ((uv - h) - r * floor((uv - h) / r)) - h;
                float2 gv = dot(a, a) < dot(b, b) ? a : b;
                return float4(gv, uv - gv);
            }

            half4 frag(Varyings i, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float fresnel = pow(1.0 - saturate(abs(dot(N, V))), _FresnelPower);

                // Depth intersection.
                float2 screenUV = i.positionCS.xy / _ScaledScreenParams.xy;
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float intersect = 1.0 - saturate((sceneDepth - i.eyeDepth) / _IntersectWidth);
                intersect = pow(intersect, 3.0);

                // Hex lattice in UV space (sphere UVs are 2:1, so stretch u).
                float4 hex = HexGrid(i.uv * float2(2.0, 1.0) * _HexScale);
                float edgeDist = 0.5 - HexDist(hex.xy);
                float hexLine = 1.0 - smoothstep(0.0, _HexLineWidth, edgeDist);
                float cellRand = Hash21(hex.zw);
                float twinkle = pow(saturate(sin(cellRand * 6.2831 + _Time.y * 2.0)), 12.0);

                // Energy pulse travelling up the dome.
                float pulse = smoothstep(0.85, 1.0, frac(i.positionOS.y * 0.8 - _Time.y * _PulseSpeed));

                // Impact ripple from a random point every interval.
                float cycle = _Time.y / _ImpactInterval;
                float cycleId = floor(cycle);
                float cycleT = frac(cycle);
                float3 hitDir = normalize(Hash33(float3(cycleId, cycleId * 1.7, 3.1)) - 0.5 + float3(0, 0.35, 0));
                float angle = acos(clamp(dot(normalize(i.positionOS), hitDir), -1.0, 1.0));
                float ringRadius = cycleT * 1.6;
                float ring = 1.0 - smoothstep(0.0, 0.12, abs(angle - ringRadius));
                ring *= (1.0 - cycleT) * (1.0 - cycleT);
                float hitCore = (1.0 - smoothstep(0.0, 0.25, angle)) * (1.0 - cycleT) * 1.5;

                float pattern = hexLine * (0.25 + pulse * 1.2 + ring * 3.0) + twinkle * 0.35;
                float alpha = _BaseAlpha + fresnel * 0.8 + pattern + ring * 0.6 + hitCore;
                alpha *= isFrontFace ? 1.0 : 0.5;

                half3 color = _Color.rgb * (1.0 + ring * 2.0 + hitCore);
                color = lerp(color, _IntersectColor.rgb, intersect);
                alpha = saturate(alpha + intersect);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
