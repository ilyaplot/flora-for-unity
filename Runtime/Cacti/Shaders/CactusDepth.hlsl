#ifndef FLORA_CACTUS_DEPTH_INCLUDED
#define FLORA_CACTUS_DEPTH_INCLUDED

// Shadow, depth and depth-normals passes: the cactus as it stands, through Flora's shared depth helpers.

#include "Packages/com.ilyaplot.flora/Runtime/Common/Shaders/FloraFoliageDepth.hlsl"

struct DepthAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
};

struct DepthVaryings
{
    float4 positionCS : SV_POSITION;
    float3 normalWS : TEXCOORD0;
};

DepthVaryings DepthVertex(DepthAttributes input)
{
    DepthVaryings output = (DepthVaryings)0;
    output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    return output;
}

#if defined(FLORA_SHADOW_PASS)
DepthVaryings ShadowVertex(DepthAttributes input)
{
    DepthVaryings output = (DepthVaryings)0;
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    output.positionCS = FloraShadowClipPosition(TransformObjectToWorld(input.positionOS.xyz), output.normalWS);
    return output;
}
#endif

half DepthFragment(DepthVaryings input) : SV_Target
{
    CactusCrossFade(input.positionCS);
    return input.positionCS.z;
}

half4 NormalsFragment(DepthVaryings input) : SV_Target
{
    CactusCrossFade(input.positionCS);
    return FloraFacingNormal(input.normalWS, true);
}

#endif
