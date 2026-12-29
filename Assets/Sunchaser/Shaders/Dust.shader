Shader "Sunchaser/Dust"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend One OneMinusSrcAlpha
        ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "SunchaserCommon.hlsl"
            struct A { float3 pos : POSITION; float4 col : COLOR; float2 uv : TEXCOORD0; };
            struct V2F { float4 pos : SV_POSITION; float3 ws : TEXCOORD0; float2 uv : TEXCOORD1; float4 col : COLOR; };
            V2F vert(A v)
            {
                V2F o;
                o.ws = TransformObjectToWorld(v.pos);
                o.pos = TransformWorldToHClip(o.ws);
                o.uv = v.uv; o.col = v.col;
                return o;
            }
            // Vertex red picks sand puff (0) or a small light mote (1).
            half4 frag(V2F i) : SV_Target
            {
                float r = length(i.uv - 0.5) * 2.0;
                float n = SAMPLE_TEXTURE2D(_ScDetail, sampler_ScDetail, i.uv * 0.3 + i.col.g * 7.0).b;
                float a = smoothstep(1.0, 0.0, r) * smoothstep(0.15, 0.75, n + 0.35 * (1.0 - r)) * i.col.a;
                float3 dir = normalize(i.ws - _WorldSpaceCameraPos);
                float fwd = pow(saturate(dot(dir, _ScSunDir.xyz)), 5.0);
                float3 puff = lerp(_ScShade.rgb * 1.25, _ScLit.rgb, 0.22) + _ScGlow.rgb * fwd * 0.18;
                float mote = smoothstep(1.0, 0.0, r); mote *= mote * i.col.a;
                float3 col = lerp(puff * a, lerp(_ScSunCol.rgb, _ScLife.rgb, i.col.b) * mote, i.col.r);
                float fade = saturate((distance(i.ws, _WorldSpaceCameraPos) - 1.0) * 0.35);
                return half4(col, a * (1.0 - i.col.r)) * fade;
            }
            ENDHLSL
        }
    }
}
