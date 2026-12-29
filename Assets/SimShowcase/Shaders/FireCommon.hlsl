#ifndef FIRE_COMMON_INCLUDED
#define FIRE_COMMON_INCLUDED

// What the gas kernels and their ray tracer both need to know. Lengths are in cells; the floor is y = 0.
#define ROOM float3(144.0, 192.0, 144.0)

Texture3D<float4> _Gas;          // heat, fuel, smoke, smoke * hue
Texture3D<float4> _Shade;        // how much of the key light gets here
Texture3D<float4> _Glow;         // firelight, spread through the room
float4 _Ball;                    // the chrome sphere
float3 _Key;                     // toward the lamp

float4 Gas(float3 p) { return _Gas.SampleLevel(sampler_LinearClamp, p / ROOM, 0); }

// what gas this hot gives off: dull red, orange, then yellow-white
float3 Fire(float heat)
{
    float t = saturate((heat - 0.10) / 1.75);
    float3 c = lerp(float3(1.0, 0.07, 0.004), float3(1.0, 0.27, 0.025), smoothstep(0.05, 0.40, t));
    c = lerp(c, float3(1.0, 0.62, 0.22), smoothstep(0.45, 1.0, t));
    return c * t * t * 4.6;
}

// distance along the ray to the sphere, or a negative number
float HitBall(float3 ro, float3 rd)
{
    float3 q = ro - _Ball.xyz;
    float b = dot(q, rd), d = b * b - dot(q, q) + _Ball.w * _Ball.w;
    return d < 0.0 ? -1.0 : -b - sqrt(d);
}

#endif
