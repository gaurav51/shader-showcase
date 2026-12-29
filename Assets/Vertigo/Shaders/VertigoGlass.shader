Shader "Vertigo/Glass"
{
    // The dash gate. Bends what is behind it, with a hex lattice that brightens in sweeps so it reads as a barrier.
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "VertigoCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            struct Varyings { float4 posCS : SV_POSITION; float3 posWS : TEXCOORD0; float2 p : TEXCOORD1; float2 uv : TEXCOORD2; float3 normalWS : TEXCOORD3; };
            Varyings Vert(float4 posOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.posWS = TransformObjectToWorld(posOS.xyz);
                o.posCS = TransformWorldToHClip(o.posWS);
                float3 scale = float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21), 1);
                o.p = posOS.xy * scale.xy;
                o.uv = uv;
                o.normalWS = normalize(UNITY_MATRIX_M._m02_m12_m22);
                return o;
            }
            float2 Hex(float2 p, out float2 id)
            {
                const float2 s = float2(1.0, 1.7320508);
                float4 c = floor(float4(p, p - float2(0.5, 1.0)) / s.xyxy) + 0.5;
                float4 h = float4(p - c.xy * s, p - (c.zw + 0.5) * s);
                bool near = dot(h.xy, h.xy) < dot(h.zw, h.zw);
                id = near ? c.xy : c.zw + 0.5;
                return near ? h.xy : h.zw;
            }
            float4 Frag(Varyings i) : SV_Target
            {
                float2 id, h = abs(Hex(i.p * 1.25, id));
                float d = 0.5 - max(h.x, dot(h, float2(0.5, 0.8660254))), w = fwidth(d) + 1e-4;
                float web = saturate(1.0 - (d - 0.012) / w * 0.7);
                float3 n = i.normalWS, v = normalize(_WorldSpaceCameraPos - i.posWS);
                if (dot(n, v) < 0) n = -n;
                float2 suv = GetNormalizedScreenSpaceUV(i.posCS);
                float2 bend = (float2(Hash(id), Hash(id + 9.0)) - 0.5) * 0.012;
                float3 c = SampleSceneColor(suv + bend) * float3(0.70, 0.92, 0.98);

                float sweep = exp(-abs(frac((i.p.x * 0.35 + i.p.y) * 0.14 - _Time.y * 0.35) - 0.5) * 16.0);
                float2 e = 0.5 - abs(i.uv - 0.5);
                float rim = exp(-min(e.x, e.y) * 22.0);
                float fres = pow(1.0 - saturate(dot(n, v)), 3.0);
                float3 tint = float3(0.35, 1.5, 1.7);
                c += tint * (web * (0.20 + 1.4 * sweep) + rim * 1.0 + 0.05 + sweep * 0.12);
                c = lerp(c, SkyColor(reflect(-v, n)), fres * 0.6);
                return float4(c, 1);
            }
            ENDHLSL
        }
    }
}
