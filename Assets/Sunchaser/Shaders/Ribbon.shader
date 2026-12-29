Shader "Sunchaser/Ribbon"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend One One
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
            struct V2F { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; float near : TEXCOORD1; };
            V2F vert(A v)
            {
                V2F o;
                float3 ws = TransformObjectToWorld(v.pos);
                o.pos = TransformWorldToHClip(ws);
                o.near = smoothstep(4.0, 13.0, distance(ws, _WorldSpaceCameraPos)); // never sweep a beam across the lens
                o.uv = v.uv; o.col = v.col;
                return o;
            }
            half4 frag(V2F i) : SV_Target
            {
                float a = 1.0 - abs(i.uv.y * 2.0 - 1.0);
                float3 c = lerp(_ScLife.rgb, 1.0, a * a * 0.5);
                return half4(c * a * a * i.col.a * i.col.a * lerp(0.75, 1.5, _ScNight) * i.near, 0);
            }
            ENDHLSL
        }
    }
}
