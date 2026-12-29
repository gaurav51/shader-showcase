#ifndef SIM_COMMON_INCLUDED
#define SIM_COMMON_INCLUDED

// Shared by every simulation kernel. SimStage feeds these once per step.
float _Dt;          // seconds, clamped so a hitch cannot blow a simulation up
float _T;           // seconds since the simulation started
float4 _Pointer;    // xy = pointer in 0..1 of the simulation, zw = how far it moved this step
float _Hold;        // 1 while the button is down
float _Burst;       // 1 on the single step where it was let go

#define TAU 6.28318530718

uint Pcg(uint v)
{
    uint s = v * 747796405u + 2891336453u;
    uint w = ((s >> ((s >> 28u) + 4u)) ^ s) * 277803737u;
    return (w >> 22u) ^ w;
}

float4 Hash4(uint id)
{
    uint a = Pcg(id), b = Pcg(a), c = Pcg(b), d = Pcg(c);
    return float4(a, b, c, d) * 2.3283064e-10;
}

float2 Gauss(float2 h)
{
    return sqrt(-2.0 * log(max(h.x, 1e-6))) * float2(cos(TAU * h.y), sin(TAU * h.y));
}

#endif
