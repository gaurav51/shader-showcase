// Additive plasma tube for solar prominences, coronal loops and energy conduits.
// Mesh contract: a tube where uv.y counts path points 0.._Segments and uv.x runs around the tube.
// Plasma streams along the loop as stretched noise with knots that drain down both legs; the tube
// fades where its surface turns from the camera so it reads as a glowing volume, and both
// footpoints fade into the surface it rises from. An optional per-object phase lets several loops
// erupt and collapse out of step.
// Technique family: prominences, magic conduits, tesla loops, energy tethers.
Shader "VfxShowcase/PlasmaArc"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (4, 1.3, 0.25, 1)
        [HDR] _CoreColor ("Core Colour", Color) = (6, 4, 1.6, 1)
        _Segments ("Path Segments", Float) = 48
        _FlowSpeed ("Flow Speed", Float) = 0.6
        _NoiseScale ("Noise Scale", Float) = 5
        _FacingPower ("Facing Softness", Range(0.2, 4)) = 1.4
        _FootFade ("Footpoint Fade", Range(0.01, 0.4)) = 0.08
        _Breathe ("Breathing", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "PlasmaArcForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../ShaderShowcase/Shaders/ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _CoreColor;
                float _Segments;
                float _FlowSpeed;
                float _NoiseScale;
                float _FacingPower;
                float _FootFade;
                float _Breathe;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float fogFactor : TEXCOORD3;
                float phase : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                float3 pivot = TransformObjectToWorld(float3(0, 0, 0));
                o.phase = Hash31(floor(pivot * 13.7)) * 6.2831;
                return o;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float s = i.uv.y / _Segments;                   // 0..1 along the loop
                float t = _Time.y;

                float3 N = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float facing = pow(saturate(abs(dot(N, V))), _FacingPower);

                // Plasma drains from the apex down both legs.
                float leg = abs(s - 0.5) * 2.0;                 // 0 apex .. 1 footpoints
                float flow = leg * _NoiseScale * 2.0 - t * _FlowSpeed * 3.0;
                float strands = ValueNoise2D(float2(i.uv.x * 6.0, flow * 1.3));
                strands = strands * 0.6 + Fbm2D(float2(i.uv.x * 3.0 + 7.0, flow * 0.6)) * 0.7;
                float knots = smoothstep(0.55, 0.9, ValueNoise2D(float2(flow * 0.5, i.phase)));

                float breathe = 1.0 - _Breathe * 0.5 * (1.0 + sin(t * 0.7 + i.phase));
                float foot = smoothstep(0.0, _FootFade, s) * smoothstep(1.0, 1.0 - _FootFade, s);

                float density = facing * (0.35 + strands) * foot * breathe;
                float3 col = _Color.rgb * density + _CoreColor.rgb * pow(facing, 3.0) * knots * foot * breathe * 0.8;
                col = MixFogColor(col, float3(0, 0, 0), i.fogFactor);
                return half4(col, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
