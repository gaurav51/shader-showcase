#ifndef KARDASHEV_COMMON_INCLUDED
#define KARDASHEV_COMMON_INCLUDED

// Three spaces, each a speck inside the next. Home: a planet of radius 1, its star at the origin.
// Galaxy: a disc of radius 1. Universe: a ball of radius 1. The camera has a place in all of them.
#define STAR_R 14.0
#define STARS 393216
#define SIDE 72
#define GALAXIES 373248          // SIDE cubed
#define PANELS 196608
#define GRID 64

float3 _Planet, _Moon, _Forge;   // the forge is the small planet that is taken apart to build the swarm
float _Swarm;                    // how much of the swarm has been ordered, 0..1

// where a collector flies: the first ones share one ring, then three crossed ones, then every direction
void Orbit(uint id, float t, out float3 place, out float3 along)
{
    float4 h = Hash4(id * 3u + 11u), g = Hash4(id * 3u + 12u);
    float part = id / float(PANELS);
    float3 axis;
    float r;
    if (part < 0.12) { axis = normalize(float3(0.10, 1.0, 0.05) + (h.xyz - 0.5) * 0.16); r = 33.0 + 1.5 * h.w; }
    else if (part < 0.36)
    {
        float k = floor((part - 0.12) / 0.08);
        axis = normalize(float3(cos(k * 2.0944 + 0.4) * 1.5, 0.55, sin(k * 2.0944 + 0.4) * 1.5) + (h.xyz - 0.5) * 0.18);
        r = 35.5 + k * 1.4 + h.w;
    }
    else
    {
        float y = h.x * 2.0 - 1.0, a = h.y * TAU, q = sqrt(1.0 - y * y);
        axis = float3(q * cos(a), y, q * sin(a));
        r = 40.5 + 6.0 * h.w;
    }
    float3 u = normalize(cross(axis, abs(axis.x) < 0.8 ? float3(1, 0, 0) : float3(0, 0, 1))), v = cross(axis, u);
    float s, c;
    sincos(g.x * TAU + t * 7.0 / pow(r, 1.35), s, c);
    place = (u * c + v * s) * r;
    along = v * c - u * s;
}

#endif
