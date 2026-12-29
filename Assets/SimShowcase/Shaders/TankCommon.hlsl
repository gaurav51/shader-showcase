#ifndef TANK_COMMON_INCLUDED
#define TANK_COMMON_INCLUDED

// What the tank's caustics kernel and its ray tracer both need to know. Lengths are in cells of the
// physics grid. The picture is traced through a volume with FINE voxels per cell:
//   r = water (1 at rest), g = jelly, b = jelly * hue, a = foam in water, or dark paint in jelly
#define GRID int3(128, 64, 64)
#define FINE 2
#define FLOOR_Y 2.0
#define SURFACE 0.38
#define IOR 1.33

static const float3 BOX_MIN = float3(2.6, FLOOR_Y, 2.6);
static const float3 BOX_MAX = float3(125.4, 62.0, 61.4);
static const float3 SUN_DIR = float3(-0.4319, 0.8252, -0.3642);      // toward the light

// the patch of floor that receives caustics: the tank and the ground around it
static const float2 PATCH_MIN = float2(-32.0, -32.0);
static const float2 PATCH_SIZE = float2(192.0, 128.0);

Texture3D<float4> _Volume;

float4 Vol(float3 p) { return _Volume.SampleLevel(sampler_LinearClamp, p / float3(GRID), 0); }

bool InBox(float3 p) { return all(p > BOX_MIN) && all(p < BOX_MAX); }

// water and jelly together: where this crosses SURFACE, air ends
float Wet(float3 p)
{
    float4 v = Vol(p);
    return InBox(p) ? v.r + v.g : 0.0;
}

// points out of the wet side. Against the glass the surface is the glass.
float3 WetNormal(float3 p)
{
    float3 lo = p - BOX_MIN, hi = BOX_MAX - p;
    float side = min(min(lo.x, hi.x), min(lo.z, hi.z));
    float3 glass = side == lo.x ? float3(-1, 0, 0) : side == hi.x ? float3(1, 0, 0) : side == lo.z ? float3(0, 0, -1) : float3(0, 0, 1);
    const float e = 0.7;
    float3 g;
    float4 a, b;
    a = Vol(p + float3(e, 0, 0)); b = Vol(p - float3(e, 0, 0)); g.x = a.r + a.g - b.r - b.g;
    a = Vol(p + float3(0, e, 0)); b = Vol(p - float3(0, e, 0)); g.y = a.r + a.g - b.r - b.g;
    a = Vol(p + float3(0, 0, e)); b = Vol(p - float3(0, 0, e)); g.z = a.r + a.g - b.r - b.g;
    return side < 0.12 ? glass : -g / (length(g) + 1e-5);
}

// entry and exit distances, x > y when the ray misses
float2 HitBox(float3 ro, float3 rd)
{
    float3 inv = 1.0 / (abs(rd) < 1e-6 ? 1e-6 : rd);
    float3 a = (BOX_MIN - ro) * inv, b = (BOX_MAX - ro) * inv;
    float3 n = min(a, b), f = max(a, b);
    return float2(max(max(n.x, n.y), n.z), min(min(f.x, f.y), f.z));
}

float3 Hue(float h)
{
    float3 c = saturate(abs(frac(h + float3(0.0, 0.6667, 0.3333)) * 6.0 - 3.0) - 1.0);
    return lerp(1.0, c * c * (3.0 - 2.0 * c), 0.86);
}

#endif
