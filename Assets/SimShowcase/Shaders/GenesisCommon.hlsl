#ifndef GENESIS_COMMON_INCLUDED
#define GENESIS_COMMON_INCLUDED

// What the world's kernels and its ray tracer both need to know. All lengths are in cells of the
// land grid, heights included; the slab is N cells square and starts at the origin.
#define N 1024
#define SPAN 1024.0
#define BASE_Y (-88.0)
#define CLOUD_LO 215.0
#define CLOUD_HI 300.0
#define LOT 9                    // a building plot

Texture2D<float4> _Relief;       // top of the solid, top of the water, key light that arrives, open sky
Texture2D<float4> _Slope;        // gradient of the solid (xy) and of the water (zw)
Texture2D<float4> _Matter;       // plants (above 0.5: trees), lava, snow, town
Texture2D<float4> _Sky;          // cloud cover, ash, steam, how high the smoke has climbed
Texture2D<float4> _Glow;         // light given off by lava and towns, spread around
Texture3D<float4> _Noise;        // billows coarse, middling, fine; plain noise

float3 _Light, _LightCol, _Ambient;   // sun or moon, whichever is up
float _Night, _Sea;
float2 _Drift;                   // how far the wind has carried the clouds

float Cover(float2 c) { return _Sky.SampleLevel(sampler_LinearClamp, c / SPAN, 0).r; }

// height of the building on this cell; town is how built-up the middle of its plot is
float House(int2 c, float town, out float4 h)
{
    int2 lot = int2(uint2(c) / uint(LOT));
    h = Hash4(uint(lot.x) + uint(lot.y) * 1021u + 77u);
    float2 l = abs(float2(c - lot * LOT - LOT / 2));
    float grown = smoothstep(h.x * 0.8 + 0.08, h.x * 0.8 + 0.2, town);
    float2 size = 2.0 + step(0.5, h.yz);
    float tower = town > 0.86 && h.w > 0.72 ? 13.0 * h.w : 0.0;
    return all(l <= size) ? (3.0 + 4.0 * h.w + tower) * grown : 0.0;
}

#endif
