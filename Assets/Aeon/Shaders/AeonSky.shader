Shader "Aeon/Sky"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Aeon.hlsl"
            struct V { float4 clip : SV_POSITION; float3 d : TEXCOORD0; };
            V Vert(float3 p : POSITION) { V o; o.clip = TransformObjectToHClip(p); o.d = p; return o; }
            float4 Frag(V i) : SV_Target
            {
                float3 d = normalize(i.d), c = _AeonTop.rgb * 0.40 + _AeonHorizon.rgb * 0.36 * exp(-5.0 * abs(d.y + 0.10)) + float3(0.006, 0.008, 0.022);
                float s = dot(d, _MainLightPosition.xyz), size = _AeonSun.w;
                float disc = smoothstep(cos(size), cos(size * 0.94), s);
                c += _AeonSun.rgb * (disc * (3.0 + 2.0 * Fbm(d.xy * 14.0 + _AeonClock * 0.05)) + 0.35 * pow(saturate(s), 24.0) + 0.10 * pow(saturate(s), 4.0));
                float2 p = float2(atan2(d.z, d.x) * 34.0, asin(d.y) * 58.0); float2 id = floor(p); float h = Hash(id + 17.0);
                float2 f = frac(p) - 0.5 - 0.3 * (float2(Hash(id + 5.0), Hash(id + 8.0)) - 0.5);
                float star = step(0.86, h) * smoothstep(0.10, 0.0, length(f * float2(max(cos(asin(d.y)), 0.2), 1))) * (0.3 + 2.0 * frac(h * 57.0));
                float haze = Fbm(d.xy * 3.0 + d.z * 2.0) * Fbm(d.zy * 5.0 + 4.0);
                c += (0.35 + 0.65 * _AeonStars) * (star * float3(0.85, 0.9, 1.1) + haze * float3(0.10, 0.06, 0.16)) * (1 - disc);
                return float4(c, 1);
            }
            ENDHLSL
        }
    }
}
