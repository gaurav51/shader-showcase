#ifndef CIV_COMMON_INCLUDED
#define CIV_COMMON_INCLUDED

// What the kernels of Civ.compute and the drawing both need to know. Lengths are in map cells, the sea is at 0.
#define MAP 512.0
#define TOWNS 48
#define LOTS 96
#define TREES 480

struct Town
{
    float4 a;                // place, radius, how its streets are turned
    float4 b;                // age it has reached, light at night, seed, radius kept free for the landmark
};

// Everything built is made of these: a box with a roof that rises to a ridge
struct Part
{
    float4 a;                // middle of the base; w = yaw
    float4 b;                // size; w = height of the roof
    float4 c;                // material, length of the ridge (0 a point, 1 a gable), seed, how much it burns
};

struct Sprite
{
    float4 a;                // place, size
    float4 b;                // light, how much it covers
};

struct Tree
{
    float4 a;                // foot, size
    float4 b;                // hue, conifer, turn, unused
};

Texture2D<float4> _Ground;   // height, distance to the river bank, fertility, forest
Texture2D<float4> _Normal;   // normal, hollow (0) to ridge (1)
Texture2D<float4> _Noise;    // two clouds, grain, cells; repeats
Texture2D<float4> _Roads;    // distance to the nearest road, when it opened
Texture2D<float4> _Realm;    // town, farmland, light at night, scorched
Texture2D<float> _Owner;     // which town a place belongs to
StructuredBuffer<Town> _Towns;
float4 _Around;
float _Night, _Age;

float4 GroundAt(float2 p) { return _Ground.SampleLevel(sampler_LinearClamp, p / MAP, 0); }
float4 RealmAt(float2 p) { return _Realm.SampleLevel(sampler_LinearClamp, p / MAP, 0); }
float4 NoiseAt(float2 p) { return _Noise.SampleLevel(sampler_LinearRepeat, p, 0); }

// distance to the nearest road that has been walked
float RoadAt(float2 p, float now)
{
    float2 r = _Roads.SampleLevel(sampler_LinearClamp, p / MAP, 0).xy;
    return r.x + saturate((r.y - now) * 6.0) * 20.0;
}

#endif
