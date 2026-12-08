#ifndef VFX_COMMON_INCLUDED
#define VFX_COMMON_INCLUDED

// Shared helpers for the VFX showcase particle shaders.
//
// Particle renderers in this scene use the vertex streams
//   Position, Color, UV, AgePercent, StableRandom.x
// which Unity packs as POSITION, COLOR, TEXCOORD0.xy (uv), TEXCOORD0.z (age 0..1), TEXCOORD0.w (random 0..1).

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
#include "../../ShaderShowcase/Shaders/ShowcaseNoise.hlsl"

struct ParticleAttributes
{
    float4 positionOS : POSITION;
    half4 color : COLOR;
    float4 uvAgeRand : TEXCOORD0;
};

struct ParticleVaryings
{
    float4 positionCS : SV_POSITION;
    half4 color : COLOR;
    float4 uvAgeRand : TEXCOORD0;
    float3 positionWS : TEXCOORD1;
    float eyeDepth : TEXCOORD2;
    float fogFactor : TEXCOORD3;
};

ParticleVaryings ParticleVert(ParticleAttributes v)
{
    ParticleVaryings o;
    float3 ws = TransformObjectToWorld(v.positionOS.xyz);
    o.positionWS = ws;
    o.positionCS = TransformWorldToHClip(ws);
    o.color = v.color;
    o.uvAgeRand = v.uvAgeRand;
    o.eyeDepth = -TransformWorldToView(ws).z;
    o.fogFactor = ComputeFogFactor(o.positionCS.z);
    return o;
}

// Fades a particle where it intersects opaque geometry (soft particles) and when it gets
// right up against the camera, so big sprites never pop or fill the screen.
float SoftParticleFade(float4 positionCS, float eyeDepth, float softDistance)
{
    float2 uv = positionCS.xy / _ScaledScreenParams.xy;
    float sceneDepth = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
    float soft = saturate((sceneDepth - eyeDepth) / max(softDistance, 1e-3));
    float nearFade = saturate((eyeDepth - _ProjectionParams.y) / 0.6);
    return soft * nearFade;
}

// Black-body-ish fire ramp, t = temperature 0..1. Returns HDR colour.
float3 FireRamp(float t)
{
    t = saturate(t);
    float3 c = lerp(float3(0.35, 0.02, 0.005), float3(1.0, 0.22, 0.03), smoothstep(0.0, 0.3, t));
    c = lerp(c, float3(1.0, 0.55, 0.12), smoothstep(0.25, 0.6, t));
    c = lerp(c, float3(1.0, 0.86, 0.55), smoothstep(0.55, 0.85, t));
    c = lerp(c, float3(1.0, 0.97, 0.9), smoothstep(0.85, 1.0, t));
    return c * (0.12 + t * t * 2.6);
}

// Distance from p to segment ab.
float SegmentDistance(float2 p, float2 a, float2 b)
{
    float2 pa = p - a, ba = b - a;
    float h = saturate(dot(pa, ba) / max(dot(ba, ba), 1e-6));
    return length(pa - ba * h);
}

// Ridged noise: thin bright filaments where value noise crosses 0.5.
float Ridged3D(float3 p, float sharpness)
{
    return pow(saturate(1.0 - abs(ValueNoise3D(p) * 2.0 - 1.0)), sharpness);
}

#endif
