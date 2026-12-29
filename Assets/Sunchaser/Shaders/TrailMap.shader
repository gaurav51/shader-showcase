Shader "Hidden/Sunchaser/TrailMap"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "SunchaserCommon.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _Stamps[40];     // xy from, zw to (relative to _ScOrigin)
            float4 _StampShape[40]; // x radius, y strength
            int _StampCount;
            float4 _PrevCenter;
            float _Dt;
            struct V2F { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V2F vert(float3 v : POSITION, float2 uv : TEXCOORD0) { V2F o; o.pos = TransformObjectToHClip(v); o.uv = uv; return o; }

            float4 frag(V2F i) : SV_Target
            {
                // The map wraps: each texel stands for its nearest world position to the player.
                float2 c = _ScTrailCenter.xz;
                float2 p = c + (frac(i.uv - c / SC_TRAIL_SIZE + 0.5) - 0.5) * SC_TRAIL_SIZE;
                float2 was = abs(p - _PrevCenter.xz);
                float2 v = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, i.uv, 0).rg;
                v *= step(max(was.x, was.y), SC_TRAIL_SIZE * 0.5);
                v.r *= exp(-_Dt * 0.09);
                v.g *= exp(-_Dt * 0.85);
                [loop] for (int k = 0; k < _StampCount; k++)
                {
                    float2 a = _Stamps[k].xy, ab = _Stamps[k].zw - a;
                    float t = saturate(dot(p - a, ab) / max(dot(ab, ab), 1e-5));
                    float d = length(p - a - ab * t) / _StampShape[k].x;
                    if (d > 3.0) continue;
                    float s = _StampShape[k].y;
                    float groove = -exp(-d * d) + 0.5 * exp(-(d - 1.45) * (d - 1.45) * 7.0);
                    float w = saturate(exp(-d * d * 0.35) * 1.5 * s);
                    v.r = lerp(v.r, groove, w);
                    v.g = max(v.g, exp(-d * d * 2.2) * s);
                }
                return float4(v, 0, 0);
            }
            ENDHLSL
        }
    }
}
