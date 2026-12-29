Shader "Aeon/Glow"
{
    // Additive light: motes of time, rain, memory beams, comet and rocket fire. Quads face the camera around their long axis.
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend One One ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Aeon.hlsl"
            struct Spark { float4 a; float4 b; float4 c; };     // start xyz, width | end xyz, softness | colour
            StructuredBuffer<Spark> _Inst;
            struct V { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; float4 c : TEXCOORD1; float soft : TEXCOORD2; };
            V Vert(float3 p : POSITION, uint id : SV_InstanceID)
            {
                Spark s = _Inst[id]; float3 mid = (s.a.xyz + s.b.xyz) * 0.5, axis = s.b.xyz - s.a.xyz; float len = length(axis);
                axis = len < 1e-4 ? UNITY_MATRIX_V[1].xyz : axis / len;
                float3 side = normalize(cross(axis, _WorldSpaceCameraPos / SCALE - mid));
                V o; o.uv = p.xy; o.c = s.c; o.soft = s.b.w;
                o.clip = ToClip(mid + side * p.x * s.a.w + axis * p.y * (len * 0.5 + s.a.w)); return o;
            }
            float4 Frag(V i) : SV_Target
            {
                float2 q = i.uv; float r = i.soft > 0.5 ? exp(-q.x * q.x * 5.0) * smoothstep(1.0, 0.6, abs(q.y)) : exp(-dot(q, q) * 5.0) - 0.007;
                return float4(max(i.c.rgb * r * smoothstep(1.0, 0.8, abs(q.x)), 0.0), 0);
            }
            ENDHLSL
        }
    }
}
