#ifndef VERTIGO_COMMON_INCLUDED
#define VERTIGO_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

#define DECK_TOP -34.0      // world height of the highest cloud tops
#define DECK_DEEP 20.0

float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }

float Noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1.0), f.x), f.y);
}

float Fbm(float2 p, int octaves)
{
    float s = 0.0, a = 0.5;
    for (int i = 0; i < octaves; i++) { s += a * Noise(p); p = mul(float2x2(1.6, 1.2, -1.2, 1.6), p) + 7.3; a *= 0.5; }
    return s;
}

// Late sun over a cloud sea. Everything far away fades to this, so it is shared.
float3 SkyColor(float3 dir)
{
    float3 sun = _MainLightPosition.xyz;
    float h = max(dir.y, 0.0), s = saturate(dot(dir, sun));
    float3 c = lerp(float3(1.00, 0.70, 0.52), float3(0.42, 0.66, 0.80), smoothstep(0.0, 0.22, h));
    c = lerp(c, float3(0.10, 0.27, 0.50), smoothstep(0.12, 0.85, h));
    float2 flat = normalize(dir.xz + 1e-5), sunFlat = normalize(sun.xz + 1e-5);
    float side = dot(flat, sunFlat) * 0.5 + 0.5;
    c = lerp(c, c * float3(0.72, 0.80, 1.02), (1.0 - side) * exp(-h * 5.0) * 0.8);     // cooler opposite the sun
    c += float3(1.0, 0.55, 0.25) * (pow(s, 6.0) * 0.28 + pow(s, 60.0) * 0.5);
    return c;
}

// Aerial perspective: distance, plus mist rising off the deck.
float3 Haze(float3 c, float3 posWS)
{
    float3 v = posWS - _WorldSpaceCameraPos;
    float d = length(v);
    float mist = smoothstep(DECK_TOP + 26.0, DECK_TOP - 6.0, posWS.y);
    float f = 1.0 - exp(-d * 0.0030 - max(d - 20.0, 0.0) * 0.006 * mist);
    v /= d;
    return lerp(c, SkyColor(normalize(float3(v.x, max(v.y, 0.015), v.z))), saturate(max(f, mist * mist * 0.75)));
}

float3 Ambient(float3 n)
{
    float3 c = lerp(float3(0.62, 0.42, 0.36), float3(0.38, 0.52, 0.74), n.y * 0.5 + 0.5);   // warm bounce off the clouds, blue from above
    return c * 0.78;
}

float3 Light3(float3 albedo, float3 n, float3 posWS, float4 posCS, float wrap)
{
    Light sun = GetMainLight(TransformWorldToShadowCoord(posWS), posWS, 1);
    float ndl = saturate((dot(n, sun.direction) + wrap) / (1.0 + wrap));
    float ao = 1.0;
    #if defined(_SCREEN_SPACE_OCCLUSION)
        ao = SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(posCS));
    #endif
    return albedo * (sun.color * (ndl * sun.shadowAttenuation) + Ambient(n) * ao);
}
#endif
