Shader "Hidden/Ana/View"
{
    Properties { _MainTex ("", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_TexelSize; float _Pull, _Shade; float4 _Fade;
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(float4 v : POSITION)
            {
                V o; o.pos = float4(v.xy, UNITY_NEAR_CLIP_VALUE, 1.0);
                o.uv = v.xy * 0.5 + 0.5;
                if (_ProjectionParams.x < 0) o.uv.y = 1.0 - o.uv.y;
                return o;
            }
            float4 frag(V i) : SV_Target
            {
                // moving along ana pulls the edges of vision outward
                float2 c = i.uv - 0.5; float r = dot(c, c), k = _Pull * r * 0.045;
                float2 e = _MainTex_TexelSize.xy;
                float3 a = 0, w = 0;
                for (int n = 0; n < 5; n++) { float f = n / 4.0; float3 q = float3(1 - f, 1 - abs(f * 2 - 1), f) + 0.35; a += q * tex2D(_MainTex, i.uv + c * k * (f * 2 - 1)).rgb; w += q; }
                a /= w;
                float3 b = tex2D(_MainTex, i.uv + e * float2(0.7, 0.7)).rgb + tex2D(_MainTex, i.uv + e * float2(-0.7, 0.7)).rgb + tex2D(_MainTex, i.uv + e * float2(0.7, -0.7)).rgb + tex2D(_MainTex, i.uv - e * 0.7).rgb;
                float3 sharp = clamp(a + (a - b * 0.25) * 0.55, a * 0.6, a * 1.5);
                sharp *= 1.0 - _Shade * smoothstep(0.30, 0.06, i.uv.y);     // keeps the hint readable on snow
                return float4(lerp(sharp, _Fade.rgb, _Fade.a), 1.0);
            }
            ENDHLSL
        }
    }
}
