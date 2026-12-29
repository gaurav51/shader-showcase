// Shared by every Aeon shader. Each point of the island has its own time, 0 (molten) to 12 (the end of the sun).
#ifndef AEON_INCLUDED
#define AEON_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

#define ISLAND 20.0
#define EXTENT 21.0
TEXTURE2D(_AeonTime);      // r: local time, g: how fast it is moving
TEXTURE2D(_AeonLand);      // heights: molten, young, old; a: town mask
float _AeonWater[13]; float4 _AeonLow[13], _AeonHigh[13];
float4 _AeonBrush, _AeonBrushTint, _AeonTown, _AeonTop, _AeonHorizon, _AeonSun, _AeonShock;
float _AeonClock, _AeonStars;
float3 _LightDirection;

// Drawn at this scale so the whole island fits inside the project's 50 unit shadow range. Same as AeonGame.Scale.
#define SCALE 0.6
float4 ToClip(float3 p) { return TransformWorldToHClip(p * SCALE); }
float3 ToEye(float3 p) { return normalize(GetWorldSpaceViewDir(p * SCALE)); }

float2 MapUV(float2 xz) { return xz / (2.0 * EXTENT) + 0.5; }
// Where the end of time touches the beginning the ages must not blend, or every age between them shows up in the gap.
float2 TimeAt(float2 xz)
{
    float2 uv = MapUV(xz); float4 near = _AeonTime.GatherRed(sampler_LinearClamp, uv);
    bool torn = max(max(near.x, near.y), max(near.z, near.w)) - min(min(near.x, near.y), min(near.z, near.w)) > 6.0;
    return torn ? SAMPLE_TEXTURE2D_LOD(_AeonTime, sampler_PointClamp, uv, 0).rg : SAMPLE_TEXTURE2D_LOD(_AeonTime, sampler_LinearClamp, uv, 0).rg;
}
float4 LandAt(float2 xz) { return SAMPLE_TEXTURE2D_LOD(_AeonLand, sampler_LinearClamp, MapUV(xz), 0); }

// mirrored by AeonWorld.Height
float HeightOf(float4 h, float2 xz, float t)
{
    float y = lerp(lerp(h.x, h.y, smoothstep(0.6, 1.8, t)), h.z, smoothstep(2.8, 6.0, t));
    float sand = smoothstep(10.7, 11.6, t);
    return y * (1.0 - 0.28 * sand) + sand * 0.12 * sin(xz.x * 1.7 + 1.3 * sin(xz.y * 0.8)) * saturate(y * 2.0);
}
float HeightAt(float2 xz) { return HeightOf(LandAt(xz), xz, TimeAt(xz).r); }
float WaterOf(float t) { t = clamp(t, 0.0, 11.999); int i = (int)t; return lerp(_AeonWater[i], _AeonWater[i + 1], smoothstep(0.0, 1.0, t - i)); }

float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float Value(float2 p)
{
    float2 i = floor(p), f = p - i; f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1.0), f.x), f.y);
}
float Fbm(float2 p) { return Value(p) * 0.55 + Value(p * 2.13 + 7.1) * 0.29 + Value(p * 4.7 + 3.3) * 0.16; }

float Window(float a, float b, float c, float d, float t) { return smoothstep(a, b, t) * (1.0 - smoothstep(c, d, t)); }

float3 Lava(float2 p)
{
    float2 q = p * 0.62 + _AeonClock * float2(0.03, 0.02); q += 0.9 * Fbm(p * 1.1 - _AeonClock * 0.03);
    float a = abs(Fbm(q) - 0.5), b = abs(Fbm(q * 2.7 + 5.0) - 0.5), pool = smoothstep(0.56, 0.74, Fbm(p * 0.33 + 20.0 + _AeonClock * 0.01));
    float crack = smoothstep(0.055, 0.0, a) + 0.4 * smoothstep(0.04, 0.0, b);
    return (float3(3.4, 0.62, 0.07) * crack * (0.35 + 0.65 * pool) + float3(1.5, 0.20, 0.02) * pool * (0.35 + 0.65 * Value(p * 3.1))) + float3(0.07, 0.008, 0.002);
}

float3 SkyColor(float3 d)
{
    float up = d.y;
    float3 c = lerp(_AeonHorizon.rgb, _AeonTop.rgb, 1.0 - exp(-max(up, 0.0) * 4.2));
    return lerp(c, _AeonTop.rgb * 0.25 + _AeonHorizon.rgb * 0.05, 1.0 - exp(min(up, 0.0) * 3.2));
}

float3 Light3(float3 albedo, float3 n, float3 p, float4 clip, float gloss, float through)
{
    Light l = GetMainLight(TransformWorldToShadowCoord(p * SCALE));
    float occ = 1.0;
    #if defined(_SCREEN_SPACE_OCCLUSION)
        occ = SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(clip));
    #endif
    float nl = dot(n, l.direction), shade = l.shadowAttenuation;
    float3 v = ToEye(p);
    float3 amb = lerp(_AeonHorizon.rgb * 0.34 + _AeonTop.rgb * 0.10, _AeonTop.rgb * 0.75 + _AeonHorizon.rgb * 0.45, 0.5 + 0.5 * n.y) * occ;
    float3 c = albedo * (l.color * saturate(nl) * shade + amb);
    c += albedo * l.color * through * (0.25 + 0.75 * shade) * (0.35 * saturate(-nl) + 0.9 * pow(saturate(dot(-v, l.direction)), 4.0));
    float3 h = normalize(v + l.direction);
    c += l.color * gloss * pow(saturate(dot(n, h)), 70.0) * shade * 1.5;
    c += _AeonHorizon.rgb * 0.16 * pow(1.0 - saturate(dot(n, v)), 4.0) * occ;
    float ring = (length(p.xz - _AeonShock.xy) - _AeonShock.z) / 0.5;
    return c + _AeonShock.w * exp(-ring * ring) * float3(2.4, 1.3, 0.5);
}

float4 ShadowClip(float3 p, float3 n)
{
    float4 c = TransformWorldToHClip(ApplyShadowBias(p * SCALE, n, _LightDirection));
    #if UNITY_REVERSED_Z
        c.z = min(c.z, UNITY_NEAR_CLIP_VALUE);
    #else
        c.z = max(c.z, UNITY_NEAR_CLIP_VALUE);
    #endif
    return c;
}
#endif
