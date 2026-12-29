Shader "Vertigo/Particle"
{
    Properties
    {
        [Enum(Soft, 0, Ring, 1, Shard, 2)] _Shape ("Shape", Float) = 0
        _Add ("Additive", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "VertigoCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Shape, _Add;
            CBUFFER_END
            struct Attributes { float4 posOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 posCS : SV_POSITION; float2 uv : TEXCOORD0; float3 posWS : TEXCOORD1; float3 normalWS : TEXCOORD2; float4 color : COLOR; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.posWS = TransformObjectToWorld(v.posOS.xyz);
                o.posCS = TransformWorldToHClip(o.posWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }
            float4 Frag(Varyings i) : SV_Target
            {
                float r = length(i.uv * 2.0 - 1.0), a = i.color.a;
                float3 c = i.color.rgb;
                if (_Shape < 0.5)
                {
                    float scene = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.posCS)), _ZBufferParams);
                    a *= smoothstep(1.0, 0.0, r) * saturate((scene - i.posCS.w) * 3.0);
                }
                else if (_Shape < 1.5) a *= smoothstep(0.80, 0.94, r) * smoothstep(1.0, 0.95, r) * 0.7;
                else
                {
                    float3 v = normalize(_WorldSpaceCameraPos - i.posWS), n = normalize(i.normalWS);
                    float3 h = reflect(-v, n);
                    c = c * 0.5 + SkyColor(normalize(float3(h.x, abs(h.y), h.z))) * 0.6 + pow(saturate(dot(h, _MainLightPosition.xyz)), 24.0) * 5.0;
                }
                return float4(c * a, a * (1.0 - _Add));
            }
            ENDHLSL
        }
    }
}
