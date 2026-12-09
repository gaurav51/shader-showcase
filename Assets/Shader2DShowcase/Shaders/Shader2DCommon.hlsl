#ifndef SHADER2D_COMMON_INCLUDED
#define SHADER2D_COMMON_INCLUDED

// Shared toolkit for the 2D shader showcase. Every shader is unlit, premultiplied-alpha and
// tagged for the default (SRPDefaultUnlit) pass so it renders with both the Universal and the
// 2D renderer, on a SpriteRenderer or on a plain quad.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

// Pointer interaction, written to each panel's material instance by Shader2DPanel.
// Put SHADER2D_POINTER_PROPS inside the shader's UnityPerMaterial CBUFFER (and the two hidden
// properties in its Properties block) so it works on SpriteRenderers and stays SRP-batcher friendly.
//   _Pointer : xy = pointer position in the panel's 0..1 UV, z = smoothed hover (0..1), w = pointer is down
//   _Click   : xy = UV of the last click, z = seconds since that click (1000 = never), w = click count
#define SHADER2D_POINTER_PROPS float4 _Pointer; float4 _Click;

struct Attributes2D
{
    float4 positionOS : POSITION;
    float2 uv : TEXCOORD0;
    float4 color : COLOR;
};

struct Varyings2D
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    half4 color : COLOR;
};

Varyings2D Vert2D(Attributes2D v)
{
    Varyings2D o;
    o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
    o.uv = v.uv;
    o.color = v.color;
    return o;
}

// ------------------------------------------------------------------ maths

#ifndef TAU
#define TAU 6.28318530718
#endif

float2x2 Rot2(float a)
{
    float s, c;
    sincos(a, s, c);
    return float2x2(c, -s, s, c);
}


// Anti-aliased fill / stroke for a signed distance (negative inside), using screen derivatives.
float FillAA(float sdf)
{
    float w = max(fwidth(sdf), 1e-5);
    return saturate(0.5 - sdf / w);
}

float StrokeAA(float sdf, float halfWidth)
{
    return FillAA(abs(sdf) - halfWidth);
}

float SdCircle(float2 p, float r) { return length(p) - r; }

float SdBox(float2 p, float2 b)
{
    float2 d = abs(p) - b;
    return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0);
}

float SdRoundBox(float2 p, float2 b, float r)
{
    return SdBox(p, b - r) - r;
}

float SdSegment(float2 p, float2 a, float2 b)
{
    float2 pa = p - a, ba = b - a;
    float h = saturate(dot(pa, ba) / dot(ba, ba));
    return length(pa - ba * h);
}

float SmoothMin(float a, float b, float k)
{
    float h = saturate(0.5 + 0.5 * (b - a) / k);
    return lerp(b, a, h) - k * h * (1.0 - h);
}

// ------------------------------------------------------------------ colour

// Inigo Quilez cosine palette.
float3 Palette(float t, float3 a, float3 b, float3 c, float3 d)
{
    return a + b * cos(TAU * (c * t + d));
}

float3 Rainbow(float t)
{
    return Palette(t, 0.5, 0.5, 1.0, float3(0.0, 0.33, 0.67));
}

float3 HsvToRgb(float3 c)
{
    float3 p = abs(frac(c.xxx + float3(1.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0);
    return c.z * lerp(1.0, saturate(p - 1.0), c.y);
}

float Luma(float3 c) { return dot(c, float3(0.299, 0.587, 0.114)); }

// Approximate sRGB transfer, for maths that must happen on display values (palettes, dithering).
float3 LinearToGamma2D(float3 c) { return pow(max(c, 0.0), 1.0 / 2.2); }
float3 GammaToLinear2D(float3 c) { return pow(max(c, 0.0), 2.2); }

// Black-body style fire ramp: t = 0 cold/dark, 1 = white hot.
float3 FireRamp(float t)
{
    t = saturate(t);
    float3 c = float3(1.6, 0.25, 0.03) * smoothstep(0.0, 0.35, t);
    c = lerp(c, float3(2.4, 0.9, 0.12), smoothstep(0.3, 0.65, t));
    c = lerp(c, float3(3.0, 2.6, 1.4), smoothstep(0.65, 1.0, t));
    return c;
}

// ------------------------------------------------------------------ noise

float Hash11(float p)
{
    p = frac(p * 0.1031);
    p *= p + 33.33;
    p *= p + p;
    return frac(p);
}

float Hash21(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

float2 Hash22(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.xx + p3.yz) * p3.zy);
}

float ValueNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = Hash21(i);
    float b = Hash21(i + float2(1, 0));
    float c = Hash21(i + float2(0, 1));
    float d = Hash21(i + float2(1, 1));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

float GradientNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    float2 ga = Hash22(i) * 2.0 - 1.0;
    float2 gb = Hash22(i + float2(1, 0)) * 2.0 - 1.0;
    float2 gc = Hash22(i + float2(0, 1)) * 2.0 - 1.0;
    float2 gd = Hash22(i + float2(1, 1)) * 2.0 - 1.0;
    float va = dot(ga, f);
    float vb = dot(gb, f - float2(1, 0));
    float vc = dot(gc, f - float2(0, 1));
    float vd = dot(gd, f - float2(1, 1));
    return lerp(lerp(va, vb, u.x), lerp(vc, vd, u.x), u.y) * 1.4 + 0.5; // ~0..1
}

float Fbm(float2 p, int octaves)
{
    float sum = 0.0, amp = 0.5;
    [loop] for (int i = 0; i < octaves; i++)
    {
        sum += amp * ValueNoise(p);
        p = mul(Rot2(0.6), p) * 2.03 + 17.1;
        amp *= 0.5;
    }
    return sum;
}

float GFbm(float2 p, int octaves)
{
    float sum = 0.0, amp = 0.5;
    [loop] for (int i = 0; i < octaves; i++)
    {
        sum += amp * GradientNoise(p);
        p = mul(Rot2(0.5), p) * 2.01 + 7.3;
        amp *= 0.5;
    }
    return sum;
}

// Voronoi: x = distance to nearest feature, y = distance to cell border, z = cell id hash.
float3 Voronoi(float2 p, float t)
{
    float2 n = floor(p);
    float2 f = frac(p);
    float md = 8.0;
    float2 mr = 0;
    float2 mg = 0;
    [unroll] for (int j = -1; j <= 1; j++)
    [unroll] for (int i = -1; i <= 1; i++)
    {
        float2 g = float2(i, j);
        float2 o = Hash22(n + g);
        o = 0.5 + 0.45 * sin(t + TAU * o);
        float2 r = g + o - f;
        float d = dot(r, r);
        if (d < md) { md = d; mr = r; mg = g; }
    }
    float border = 8.0;
    [unroll] for (int j2 = -2; j2 <= 2; j2++)
    [unroll] for (int i2 = -2; i2 <= 2; i2++)
    {
        float2 g = mg + float2(i2, j2);
        float2 o = Hash22(n + g);
        o = 0.5 + 0.45 * sin(t + TAU * o);
        float2 r = g + o - f;
        if (dot(mr - r, mr - r) > 0.00001)
            border = min(border, dot(0.5 * (mr + r), normalize(r - mr)));
    }
    return float3(sqrt(md), border, Hash21(n + mg));
}

// 4x4 Bayer matrix threshold in 0..1 for ordered dithering.
float Bayer4(float2 pixel)
{
    uint2 p = (uint2)fmod(pixel, 4.0);
    const float m[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
    return (m[p.y * 4 + p.x] + 0.5) / 16.0;
}

// Expanding ring driven by the last click (pass _Click): returns ring intensity (0..1) at uv.
float ClickRing(float2 uv, float4 click, float speed, float width, float life)
{
    float t = click.z;
    float r = t * speed;
    float d = length(uv - click.xy);
    float fade = saturate(1.0 - t / life) * step(0.5, click.w);
    return exp(-pow((d - r) / width, 2.0)) * fade * fade;
}

#endif
