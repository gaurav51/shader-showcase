#ifndef AFTERLIFE_COMMON_INCLUDED
#define AFTERLIFE_COMMON_INCLUDED

// Shared toolkit for the Afterlife scene. Every realm is drawn on the inside of a huge sphere
// centred on the camera: the fragment turns its world position into a view ray and ray-marches
// (or iterates) a fractal along it, so looking around just works and nothing else is needed.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

// Written every frame by AfterlifeRig (and posed by the capture tool):
//   x = dream time in seconds (flows faster as the trip deepens)
//   y = trip intensity 0..1 (scroll wheel)
//   z = seconds since the last soul pulse (click)
//   w = pulse envelope, 1 at the click falling to 0
float4 _AfterlifeParams;

#define AL_TIME      (_AfterlifeParams.x)
#define AL_TRIP      (_AfterlifeParams.y)
#define AL_PULSE_AGE (_AfterlifeParams.z)
#define AL_PULSE     (_AfterlifeParams.w)

#ifndef TAU
#define TAU 6.28318530718
#endif

// ------------------------------------------------------------------ realm sphere

struct AttributesRealm
{
    float4 positionOS : POSITION;
};

struct VaryingsRealm
{
    float4 positionCS : SV_POSITION;
    float3 viewDirWS : TEXCOORD0;
};

VaryingsRealm VertRealm(AttributesRealm v)
{
    VaryingsRealm o;
    float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
    o.positionCS = TransformWorldToHClip(posWS);
    o.viewDirWS = posWS - GetCameraPositionWS();
    return o;
}

// ------------------------------------------------------------------ maths

float2x2 Rot2(float a)
{
    float s, c;
    sincos(a, s, c);
    return float2x2(c, -s, s, c);
}

float Mod1(float x, float y) { return x - y * floor(x / y); }
float3 Mod3(float3 x, float3 y) { return x - y * floor(x / y); }

float Hash12(float2 p)
{
    float3 p3 = frac(p.xyx * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

float Hash13(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.zyx + 31.32);
    return frac((p.x + p.y) * p.z);
}

float Noise3(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float n000 = Hash13(i), n100 = Hash13(i + float3(1, 0, 0));
    float n010 = Hash13(i + float3(0, 1, 0)), n110 = Hash13(i + float3(1, 1, 0));
    float n001 = Hash13(i + float3(0, 0, 1)), n101 = Hash13(i + float3(1, 0, 1));
    float n011 = Hash13(i + float3(0, 1, 1)), n111 = Hash13(i + float3(1, 1, 1));
    return lerp(lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y),
                lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y), f.z);
}

float Fbm3(float3 p)
{
    float v = 0.0, a = 0.5;
    [unroll] for (int i = 0; i < 4; i++)
    {
        v += a * Noise3(p);
        p = p * 2.03 + 17.1;
        a *= 0.5;
    }
    return v;
}

// Cosine colour palette: a + b * cos(2pi * (c * t + d)).
float3 Palette(float t, float3 a, float3 b, float3 c, float3 d)
{
    return a + b * cos(TAU * (c * t + d));
}

// Full rainbow that leans pastel, used for most of the iridescence.
float3 Spectrum(float t)
{
    return Palette(t, float3(0.55, 0.5, 0.6), float3(0.45, 0.45, 0.4), float3(1, 1, 1), float3(0.0, 0.33, 0.67));
}

// Twinkling stars fixed on the sky (rd must be normalised).
float3 Stars(float3 rd, float scale)
{
    float3 c = 0;
    [unroll] for (int k = 0; k < 2; k++)
    {
        float3 g = rd * scale * (1.0 + k * 0.73) + k * 11.3;
        float3 cell = floor(g);
        float h = Hash13(cell);
        float3 o = float3(Hash13(cell + 1.7), Hash13(cell + 3.1), Hash13(cell + 5.3)) - 0.5;
        float d = length(frac(g) - 0.5 - o * 0.6);
        float tw = 0.55 + 0.45 * sin(AL_TIME * (2.0 + h * 3.0) + h * 60.0);
        c += step(0.9, h) * exp(-d * d * 260.0) * tw * lerp(float3(0.7, 0.8, 1.3), float3(1.3, 0.9, 0.8), frac(h * 13.7));
    }
    return c;
}

// Ring that races outward from the view axis after a click (rainbow, chromatic edge).
float3 PulseRing(float3 rd, float3 axis)
{
    float ang = acos(clamp(dot(rd, axis), -1.0, 1.0));
    float r = AL_PULSE_AGE * 1.6;
    float x = ang - r;
    float3 split = float3(exp(-pow((x - 0.02) * 14.0, 2)), exp(-pow(x * 14.0, 2)), exp(-pow((x + 0.02) * 14.0, 2)));
    return split * AL_PULSE * 2.5;
}

// Dither to hide banding, then write premultiplied colour scaled by the realm's cross-fade.
half4 RealmOut(float3 col, float fade, float2 pixel)
{
    col += (Hash12(pixel) - 0.5) / 160.0;
    col = max(col, 0.0);
    return half4(col * fade, fade);
}

#endif
