#ifndef DEEP_COMMON_INCLUDED
#define DEEP_COMMON_INCLUDED

// What the shoal's kernels and the drawing both need to know. Lengths are in cells of the crowd grid.
#define SEA float3(128.0, 48.0, 128.0)
#define SURFACE_Y 46.0
#define BEASTS 6

struct Fish
{
    float4 place;            // position; w = tail beat
    float4 speed;            // velocity; w = shoal + how brightly it glows (0..0.99)
};

struct Beast
{
    float4 place;            // position; w = length
    float4 speed;            // velocity; w = tail beat
    float4 look;             // kind (0 shark, 1 whale), how frightening, unused
};

Texture3D<float4> _Crowd;        // average velocity, fish per cell
Texture2D<float4> _Bed;          // height of the sea floor, how rocky, coral hue, fine grain; covers four times the grid's width
Texture2D<float4> _Ripple;       // sunlight focused by the waves
float3 _Sun;                     // toward the sun, through the water
float _Day;

float3 BedAt(float2 p) { return _Bed.SampleLevel(sampler_LinearRepeat, (p - 64.0) / 512.0 + 0.5, 0).rgb; }

float Crowd(float3 p) { return any(p < 0.0) || any(p > SEA) ? 0.0 : _Crowd.SampleLevel(sampler_LinearClamp, p / SEA, 0).w; }

// sunlight arriving at p: the pattern the waves make, blurred with depth, less what the shoal above blocks
float Sunbeam(float3 p, bool sharp)
{
    float2 q = p.xz + _Sun.xz / _Sun.y * (SURFACE_Y - p.y);
    float down = SURFACE_Y - p.y;
    float a = _Ripple.SampleLevel(sampler_LinearRepeat, q / 34.0, 0).r;
    float b = _Ripple.SampleLevel(sampler_LinearRepeat, q / 91.0 + 0.37, 0).r;
    float light = sharp ? a * 0.6 + b * 0.6 : b * 1.15;
    float block = Crowd(p + _Sun * 2.5) + Crowd(p + _Sun * 6.0) * 1.5 + Crowd(p + _Sun * 12.0) * 2.0;
    return light * exp(-block * 0.08) * exp(-max(down, 0.0) * 0.012);
}

#endif
