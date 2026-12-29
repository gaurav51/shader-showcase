#ifndef BEYOND_COMMON_INCLUDED
#define BEYOND_COMMON_INCLUDED

// Shared helpers for the "Beyond" set. Volumetric effects are drawn on a sphere mesh of radius 0.5:
// the back faces are rasterised (so the camera may fly inside) and the ray is rebuilt in a space
// where that sphere has radius 1. Scale the object uniformly to resize the effect.

#include "VfxCommon.hlsl"

#ifndef TAU
#define TAU 6.28318530718
#endif

struct OrbVaryings
{
    float4 positionCS : SV_POSITION;
    float3 ro : TEXCOORD0;
    float3 toFrag : TEXCOORD1;
};

OrbVaryings OrbVert(float4 positionOS : POSITION)
{
    OrbVaryings o;
    o.positionCS = TransformObjectToHClip(positionOS.xyz);
    o.ro = TransformWorldToObject(GetCameraPositionWS()) * 2.0;
    o.toFrag = positionOS.xyz * 2.0 - o.ro;
    return o;
}

// Entry and exit of the unit sphere, shortened where opaque geometry is in the way.
bool OrbSpan(float3 ro, float3 rd, float4 positionCS, out float t0, out float t1)
{
    float b = dot(ro, rd);
    float h = b * b - dot(ro, ro) + 1.0;
    float s = sqrt(max(h, 0.0));
    t0 = max(-b - s, 0.0);
    t1 = -b + s;
    float2 uv = positionCS.xy / _ScaledScreenParams.xy;
    float3 sceneWS = ComputeWorldSpacePosition(uv, SampleSceneDepth(uv), UNITY_MATRIX_I_VP);
    t1 = min(t1, dot(TransformWorldToObject(sceneWS) * 2.0 - ro, rd));
    return h > 0.0 && t1 > t0;
}

float Dither(float2 pixel) { return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715)))); }

float3 Spectrum(float t) { return 0.5 + 0.5 * cos(TAU * (t + float3(0.0, 0.33, 0.67))); }

float2x2 Rot2(float a)
{
    float s, c;
    sincos(a, s, c);
    return float2x2(c, -s, s, c);
}

float3 SkyStars(float3 d, float scale, float density)
{
    float3 p = d * scale;
    float3 h = Hash33(floor(p));
    float dist = length(frac(p) - 0.5 - (h - 0.5) * 0.6);
    float size = 0.03 + 0.06 * h.y;
    return step(h.x, density) * exp(-dist * dist / (size * size) * 2.0) * lerp(float3(1.0, 0.7, 0.5), float3(0.6, 0.8, 1.3), h.z);
}

// Another universe: two-tone nebula, stars, a sun and a ringed planet. ro gives it parallax, detail scales the gas.
float3 AlienWorld(float3 ro, float3 rd, float3 gasA, float3 gasB, float detail, float time)
{
    float3 sunDir = normalize(float3(0.75, 0.38, -0.30));
    float3 q = rd * detail;
    float warp = Fbm3D(q + 4.0);
    float gas = Fbm3D(q * 1.7 + warp * 2.4 + time * 0.015);
    float dust = smoothstep(0.42, 0.72, Fbm3D(q * 3.1 - warp * 2.0 + 9.0));
    float3 col = lerp(gasA, gasB, smoothstep(0.3, 0.62, gas + (warp - 0.5) * 0.7));
    col *= smoothstep(0.18, 0.85, gas) * (1.0 - 0.8 * dust) * 1.5 + 0.04;
    col += (SkyStars(rd, 70.0, 0.10) * 2.5 + SkyStars(rd, 150.0, 0.25) * 1.5) * (1.0 - 0.7 * dust);

    float mu = saturate(dot(rd, sunDir));
    col += float3(1.0, 0.78, 0.5) * (6.0 * smoothstep(0.9985, 0.9992, mu) + 0.8 * pow(mu, 180.0) + 0.25 * pow(mu, 14.0));

    // planet and its ring
    float3 c = float3(-1.5, -0.35, -6.0);
    float R = 1.35;
    float3 oc = ro - c;
    float b = dot(oc, rd);
    float h = b * b - dot(oc, oc) + R * R;
    float tp = 1e5;
    if (h > 0.0 && -b > 0.0)
    {
        tp = -b - sqrt(h);
        float3 n = (oc + rd * tp) / R;
        float lat = n.y + 0.25 * n.x;
        float band = Fbm3D(float3(n.x * 1.2 + time * 0.03, lat * 7.0, n.z * 1.2));
        float3 ground = lerp(gasB * 0.8 + 0.12, gasA * 0.7 + 0.25, smoothstep(0.3, 0.7, band));
        float lit = smoothstep(-0.12, 0.9, dot(n, sunDir));
        float rim = pow(1.0 - saturate(dot(n, -rd)), 3.0);
        col = ground * lit * 1.4 + gasB * rim * (0.15 + lit) * 2.0;
    }
    else
    {
        col += gasB * 0.35 * exp(-(sqrt(max(dot(oc, oc) - b * b, 0.0)) - R) * 7.0) * step(0.0, -b);
    }
    float3 rn = normalize(float3(0.28, 1.0, 0.32));
    float tr = -dot(oc, rn) / dot(rd, rn);
    if (tr > 0.0 && tr < tp)
    {
        float rr = length(oc + rd * tr) / R;
        float ring = smoothstep(1.35, 1.42, rr) * smoothstep(2.4, 2.2, rr) * (0.25 + 0.75 * ValueNoise2D(float2(rr * 34.0, 1.0)));
        col = lerp(col, (gasA + gasB) * 0.45 + 0.35, ring * 0.8);
    }
    return col;
}

// ---- Clouds of camera-facing quads, positions computed from SV_VertexID (see VfxQuadCloud.cs) ----

struct CloudVaryings
{
    float4 positionCS : SV_POSITION;
    half3 color : COLOR;
    float2 uv : TEXCOORD0;
};

float2 CloudCorner(uint vid)
{
    uint c = vid & 3u;
    return float2(c == 1u || c == 2u ? 1.0 : -1.0, c >= 2u ? 1.0 : -1.0);
}

// Round sprite at a point (object space). A sprite smaller than a pixel is widened to one and dimmed.
CloudVaryings CloudSprite(float3 posOS, float size, float3 color, float2 corner)
{
    CloudVaryings o;
    float4 cs = TransformObjectToHClip(posOS);
    float pixel = 1.2 * cs.w / (_ScaledScreenParams.y * abs(UNITY_MATRIX_P._m11)) * 2.0;
    float s = max(size, pixel);
    cs.xy += corner * s * float2(UNITY_MATRIX_P._m00, UNITY_MATRIX_P._m11);
    o.positionCS = cs;
    o.color = color * (size * size) / (s * s);
    o.uv = corner;
    return o;
}

half4 CloudFrag(CloudVaryings i) : SV_Target
{
    float r2 = dot(i.uv, i.uv);
    float g = exp(-r2 * 4.0) - 0.018;
    return half4(i.color * max(g, 0.0), 0.0);
}

#endif
