// Additive energy column for cylinder / lathe meshes (uv.x = around, uv.y = up).
// Streaks are 3D noise sampled on a circle (no seam) scrolling upward, optionally twisted
// with height and spun over time so the same shader makes a holy light pillar or a fire
// tornado funnel. Faces turned away from the camera fade out, so the volume reads soft
// and round instead of like a tube, and both ends dissolve with noise.
// Technique family: healing / resurrection beams, loot pillars, tornadoes, teleport columns.
Shader "VfxShowcase/EnergyColumn"
{
    Properties
    {
        [HDR] _ColorA ("Colour (thin)", Color) = (1.5, 1.1, 0.4, 1)
        [HDR] _ColorB ("Colour (dense)", Color) = (4, 3.4, 2, 1)
        _Intensity ("Intensity", Float) = 1
        _StreakScale ("Streak Scale (around, up)", Vector) = (3, 0.6, 0, 0)
        _ScrollSpeed ("Upward Scroll", Float) = 1.2
        _Twist ("Twist With Height", Float) = 0
        _Spin ("Spin Speed", Float) = 0
        _Contrast ("Streak Contrast", Range(0.5, 6)) = 2
        _FacingPower ("Facing Softness", Range(0.1, 4)) = 1.2
        _BottomFade ("Bottom Fade", Range(0.001, 0.5)) = 0.05
        _TopFade ("Top Fade", Range(0.001, 1)) = 0.45
        _UseFireRamp ("Use Fire Ramp", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ColumnForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "VfxCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ColorA;
                half4 _ColorB;
                float _Intensity;
                float4 _StreakScale;
                float _ScrollSpeed;
                float _Twist;
                float _Spin;
                float _Contrast;
                float _FacingPower;
                float _BottomFade;
                float _TopFade;
                float _UseFireRamp;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
                float eyeDepth : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.uv = v.uv;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                o.eyeDepth = -pos.positionVS.z;
                return o;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float h = i.uv.y;
                float t = _Time.y;
                float ang = i.uv.x * 6.2831853 + h * _Twist + t * _Spin;
                float2 circ = float2(cos(ang), sin(ang)) * _StreakScale.x;
                float y = h * _StreakScale.y * 10.0 - t * _ScrollSpeed;

                float n1 = Fbm3D(float3(circ, y));
                float n2 = Fbm3D(float3(circ * 2.1 + 7.0, y * 1.7 - t * _ScrollSpeed * 0.5));
                float streak = pow(saturate(n1 * 0.8 + n2 * 0.5 - 0.05), _Contrast) * 3.0;

                float3 N = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float facing = pow(saturate(abs(dot(N, V))), _FacingPower);

                float ends = smoothstep(0.0, _BottomFade, h) * (1.0 - smoothstep(1.0 - _TopFade, 1.0, h + (n2 - 0.5) * 0.25));
                float dens = saturate(streak);
                float3 col = lerp(_ColorA.rgb, _ColorB.rgb, dens);
                col = lerp(col, FireRamp(dens * 0.9 + 0.1) * _ColorB.rgb, _UseFireRamp);
                col *= streak * facing * ends * _Intensity;
                col *= saturate((i.eyeDepth - _ProjectionParams.y) / 0.8);
                col = MixFogColor(col, float3(0, 0, 0), i.fogFactor);
                return half4(col, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
