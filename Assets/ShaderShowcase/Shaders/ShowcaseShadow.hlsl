#ifndef SHOWCASE_SHADOW_INCLUDED
#define SHOWCASE_SHADOW_INCLUDED

// Shared helper for ShadowCaster passes. Include after URP's Lighting.hlsl / Shadows.hlsl.
float3 _LightDirection;
float3 _LightPosition;

float4 ShowcaseShadowPositionCS(float3 positionWS, float3 normalWS)
{
#if _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
#else
    float3 lightDirectionWS = _LightDirection;
#endif
    float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
#if UNITY_REVERSED_Z
    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
#else
    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
#endif
    return positionCS;
}

#endif
