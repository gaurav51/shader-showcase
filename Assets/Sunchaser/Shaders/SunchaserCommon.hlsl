#ifndef SUNCHASER_COMMON
#define SUNCHASER_COMMON
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

// Every value here is a global pushed by SunchaserAtmosphere / SunchaserGame.
float4 _ScSunDir, _ScSunCol, _ScZenith, _ScHorizon, _ScGlow, _ScLit, _ScShade, _ScLife;
float4 _ScOrigin;          // xz: detail origin, snapped to 512 m so small-scale patterns keep float precision
float  _ScNight, _ScAurora;
float4 _ScRays[40];        // xyz position, w radius
float4 _ScRayGlow[40];     // x glow intensity
int    _ScRayCount;
float4 _ScPillars[24];     // x, z, top, radius
int    _ScPillarCount;
float4 _ScElder;           // xyz position, w half span (0 = absent)
float4 _ScTrailCenter;     // xz relative to _ScOrigin

TEXTURE2D(_ScDetail);   SAMPLER(sampler_ScDetail);   // rg ripple slope, b fbm, a white noise
TEXTURE2D(_ScTrailTex); SAMPLER(sampler_ScTrailTex); // r groove height, g wake glow

#define SC_TRAIL_SIZE 128.0

float ScHash(float2 p)
{
    float3 q = frac(float3(p.xyx) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

// Must match Dunes.Height in Dunes.cs.
float ScHeightCrest(float2 p, out float crest)
{
    float x = p.x, z = p.y;
    float wx = x + 22.0 * sin(z * 0.0071 + 1.3);
    float a1 = z * 0.0359 + 1.25 * sin(wx * 0.0093 + 0.7) + 0.7 * sin(wx * 0.021 + z * 0.0032);
    a1 -= 0.35 * cos(a1);
    float s1 = sin(a1 * 0.5);
    float r1 = 1.0 - sqrt(s1 * s1 + 0.012);
    float a2 = z * 0.046 + x * 0.034 + 1.1 * sin(x * 0.013 - z * 0.006);
    float s2 = sin(a2 * 0.5);
    float r2 = 1.0 - sqrt(s2 * s2 + 0.02);
    float amp = 21.0 + 8.0 * sin(x * 0.0043 + z * 0.0019);
    float m = 0.5 + 0.5 * sin(x * 0.0083 - z * 0.0051 + 2.0);
    crest = r1;
    return amp * r1 + 9.0 * m * r2 + 16.0 * sin(z * 0.0037 + x * 0.0021) + 9.0 * sin(x * 0.0071 - z * 0.0017);
}

float ScHeight(float2 p) { float c; return ScHeightCrest(p, c); }

// Soft shadow of the dune field itself, marched toward the sun.
float ScDuneShadow(float3 p, float bias)
{
    float s = 1.0, t = 2.5 + bias;
    [loop] for (int i = 0; i < 14; i++)
    {
        float3 q = p + _ScSunDir.xyz * t;
        s = min(s, (q.y + 0.15 + bias * 0.4 - ScHeight(q.xz)) * 20.0 / t);
        if (s < -0.5) break;
        t *= 1.42;
    }
    return smoothstep(-0.5, 1.0, s);
}

float ScPillarShadow(float3 p)
{
    float2 d = normalize(_ScSunDir.xz);
    float slope = _ScSunDir.y / max(length(_ScSunDir.xz), 1e-3);
    float s = 1.0;
    [loop] for (int i = 0; i < _ScPillarCount; i++)
    {
        float2 rel = _ScPillars[i].xy - p.xz;
        float along = dot(rel, d);
        float side = abs(rel.x * d.y - rel.y * d.x);
        float soft = 0.15 + abs(along) * 0.022;
        float inside = 1.0 - smoothstep(_ScPillars[i].w - soft, _ScPillars[i].w + soft, side);
        float under = 1.0 - smoothstep(-soft * 2.0, soft * 2.0, p.y + along * slope - _ScPillars[i].z);
        s *= 1.0 - inside * under * step(-_ScPillars[i].w, along);
    }
    return s;
}

// Horizon-to-zenith gradient plus the glow around the sun. Fog uses this too, so terrain melts into the sky exactly.
float3 ScSkyBase(float3 dir)
{
    float y = saturate(dir.y);
    float mu = saturate(dot(dir, _ScSunDir.xyz) * 0.5 + 0.5);
    float3 c = lerp(_ScHorizon.rgb, _ScZenith.rgb, 1.0 - exp(-y * 4.2));
    c *= lerp(0.62, 1.0, mu * mu);
    c += _ScGlow.rgb * (pow(mu, 14.0) * 0.38 + pow(mu, 110.0) * 0.75) * (1.0 - 0.55 * y);
    return c;
}

// Soft sky light for things that are not sand.
float3 ScFill() { return _ScHorizon.rgb * 0.45 + _ScZenith.rgb * 0.5 + _ScShade.rgb * 0.35; }

float3 ScFog(float3 col, float3 posWS, float strength)
{
    float3 v = posWS - _WorldSpaceCameraPos;
    float d = length(v);
    float3 dir = v / max(d, 1e-3);
    // Height fog pooled in the valleys on top of plain distance haze.
    float dy = v.y / 15.0;
    float k = abs(dy) < 1e-3 ? 1.0 : (1.0 - exp(-clamp(dy, -8.0, 8.0))) / clamp(dy, -8.0, 8.0);
    float valley = exp(-clamp((_WorldSpaceCameraPos.y + 6.0) / 15.0, -2.0, 6.0)) * k;
    float tau = d * (0.00085 + 0.0021 * min(valley, 3.0));
    float f = (1.0 - exp(-tau * strength));
    float3 fogDir = normalize(float3(dir.x, max(dir.y, 0.015), dir.z));
    return lerp(col, ScSkyBase(fogDir), saturate(f));
}

// Light the glowing rays throw on whatever is near them, plus the contact shadow under each.
float3 ScRayLight(float3 p, float3 n, out float contact)
{
    float3 sum = 0;
    contact = 1.0;
    [loop] for (int i = 0; i < _ScRayCount; i++)
    {
        float3 d = _ScRays[i].xyz - p;
        float d2 = dot(d, d);
        if (d2 > 2500.0) continue;
        float r = _ScRays[i].w;
        sum += _ScRayGlow[i].x * saturate(dot(n, d) / sqrt(d2 + 0.01) * 0.6 + 0.4) / (1.0 + d2 * 0.20);
        float h = max(d.y, 0.0);
        float soft = r * (0.75 + h * 0.035);
        contact *= 1.0 - 0.62 * exp(-dot(d.xz, d.xz) / (soft * soft)) * step(-1.0, d.y) / (1.0 + h * 0.03);
    }
    return sum * _ScLife.rgb;
}

float ScElderShade(float3 p)
{
    if (_ScElder.w <= 0.0) return 1.0;
    float2 d = (p.xz - _ScElder.xz) / _ScElder.w;
    float span = abs(d.x);
    float le = 0.55 * (1.0 - pow(span, 1.8)) - 0.35 * pow(span, 1.5);
    float te = -0.55 + 0.175 * sin(3.14159 * min(span, 1.0)) + 0.2 * span;
    float edge = min(min(le - d.y, d.y - te), 1.0 - span);
    return 1.0 - 0.6 * smoothstep(-0.07, 0.07, edge);
}
#endif
