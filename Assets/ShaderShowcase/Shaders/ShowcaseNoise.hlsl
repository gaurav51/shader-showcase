#ifndef SHOWCASE_NOISE_INCLUDED
#define SHOWCASE_NOISE_INCLUDED

// Small, dependency-free noise toolkit shared by every showcase shader.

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

float Hash31(float3 p3)
{
    p3 = frac(p3 * 0.1031);
    p3 += dot(p3, p3.zyx + 31.32);
    return frac((p3.x + p3.y) * p3.z);
}

float3 Hash33(float3 p3)
{
    p3 = frac(p3 * float3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yxz + 33.33);
    return frac((p3.xxy + p3.yxx) * p3.zyx);
}

float ValueNoise2D(float2 p)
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

float ValueNoise3D(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    float3 u = f * f * (3.0 - 2.0 * f);

    float n000 = Hash31(i);
    float n100 = Hash31(i + float3(1, 0, 0));
    float n010 = Hash31(i + float3(0, 1, 0));
    float n110 = Hash31(i + float3(1, 1, 0));
    float n001 = Hash31(i + float3(0, 0, 1));
    float n101 = Hash31(i + float3(1, 0, 1));
    float n011 = Hash31(i + float3(0, 1, 1));
    float n111 = Hash31(i + float3(1, 1, 1));

    float x00 = lerp(n000, n100, u.x);
    float x10 = lerp(n010, n110, u.x);
    float x01 = lerp(n001, n101, u.x);
    float x11 = lerp(n011, n111, u.x);
    return lerp(lerp(x00, x10, u.y), lerp(x01, x11, u.y), u.z);
}

float Fbm2D(float2 p)
{
    float sum = 0.0;
    float amp = 0.5;
    [unroll] for (int i = 0; i < 5; i++)
    {
        sum += ValueNoise2D(p) * amp;
        p = p * 2.03 + 17.1;
        amp *= 0.5;
    }
    return sum;
}

float Fbm3D(float3 p)
{
    float sum = 0.0;
    float amp = 0.5;
    [unroll] for (int i = 0; i < 5; i++)
    {
        sum += ValueNoise3D(p) * amp;
        p = p * 2.03 + 11.7;
        amp *= 0.5;
    }
    return sum;
}

// Returns (F1, F2): distance to nearest and second-nearest cell point.
float2 Voronoi3D(float3 p, float jitterTime)
{
    float3 cell = floor(p);
    float3 f = frac(p);
    float f1 = 8.0;
    float f2 = 8.0;
    [unroll] for (int z = -1; z <= 1; z++)
    [unroll] for (int y = -1; y <= 1; y++)
    [unroll] for (int x = -1; x <= 1; x++)
    {
        float3 o = float3(x, y, z);
        float3 h = Hash33(cell + o);
        h = 0.5 + 0.45 * sin(jitterTime + 6.2831 * h);
        float d = length(o + h - f);
        if (d < f1) { f2 = f1; f1 = d; }
        else if (d < f2) { f2 = d; }
    }
    return float2(f1, f2);
}

#endif
