#ifndef VERTIGO_PASSES_INCLUDED
#define VERTIGO_PASSES_INCLUDED
// ShadowCaster, DepthOnly and DepthNormals. Include after VertigoCommon.hlsl.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

float3 _LightDirection;

struct PlainIn { float4 posOS : POSITION; float3 normalOS : NORMAL; };
struct PlainOut { float4 posCS : SV_POSITION; float3 normalWS : TEXCOORD0; };

PlainOut PlainVert(PlainIn v)
{
    PlainOut o;
    o.posCS = TransformObjectToHClip(v.posOS.xyz);
    o.normalWS = TransformObjectToWorldNormal(v.normalOS);
    return o;
}

PlainOut ShadowVert(PlainIn v)
{
    PlainOut o;
    o.normalWS = TransformObjectToWorldNormal(v.normalOS);
    o.posCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(v.posOS.xyz), o.normalWS, _LightDirection)));
    return o;
}

float4 DepthFrag(PlainOut i) : SV_Target { return i.posCS.z; }
float4 NormalFrag(PlainOut i) : SV_Target { return float4(NormalizeNormalPerPixel(i.normalWS), 0); }
#endif
