#ifndef ENTROPY_COMMON_INCLUDED
#define ENTROPY_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

float4 _EntropyGlow;        // xyz, strength: the one moving light (meteor, singularity, blast)
float4 _EntropyGlowColor;
float4 _EntropyShock;       // xz centre, radius, strength

// Backdrop. Symmetric about the horizon, so it doubles as its own reflection in the floor.
float3 Backdrop(float3 dir)
{
    float h = abs(dir.y);
    float3 c = lerp(float3(0.034, 0.040, 0.066), float3(0.004, 0.005, 0.012), saturate(pow(h, 0.55) * 1.25));
    return c + float3(0.05, 0.035, 0.06) * exp(-h * 9.0);
}

// What glossy blocks reflect: the backdrop plus studio softboxes that are never seen directly.
float3 Studio(float3 dir)
{
    float3 c = Backdrop(dir) * (dir.y > 0 ? 2.2 : 0.7);
    float az = atan2(dir.x, dir.z);
    float strip = smoothstep(0.42, 0.18, abs(dir.y - 0.45)) * smoothstep(0.25, 0.75, cos(az * 2.0 - 0.8));
    float top = smoothstep(0.80, 0.97, dir.y);
    return c + strip * float3(0.62, 0.72, 0.95) + top * float3(1.5, 1.4, 1.3);
}

float3 GlowLight(float3 posWS, float3 n, float wrap)
{
    float3 d = _EntropyGlow.xyz - posWS;
    float d2 = dot(d, d);
    float ndl = saturate((dot(n, d) / sqrt(d2 + 1e-4) + wrap) / (1.0 + wrap));
    return _EntropyGlowColor.rgb * (_EntropyGlow.w * ndl / (d2 + 3.0));
}

float Fog(float3 posWS)
{
    float d = length(posWS.xz);
    return saturate(1.0 - exp(-max(d - 24.0, 0.0) * 0.032));
}
#endif
