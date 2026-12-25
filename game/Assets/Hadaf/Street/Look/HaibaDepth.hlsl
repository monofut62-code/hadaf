#ifndef HAIBA_DEPTH
#define HAIBA_DEPTH
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
float3 _LightDirection;
float4 HaibaShadowVert(HaibaIn i) : SV_POSITION
{
    UNITY_SETUP_INSTANCE_ID(i); float3 ws = TransformObjectToWorld(i.positionOS.xyz); return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, TransformObjectToWorldNormal(i.normalOS), _LightDirection)));
}
float4 HaibaDepthVert(HaibaIn i) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(i); return TransformObjectToHClip(i.positionOS.xyz); }
half4 HaibaNothing() : SV_Target { return 0; }
#endif
