#ifndef FLORA_BUSH_DEPTH_INCLUDED
#define FLORA_BUSH_DEPTH_INCLUDED

// Shadow, depth and depth-normals passes: the same bent leaves as the lit pass, nothing else.

#if defined(BUSH_SHADOW_PASS)
    #define FLORA_SHADOW_PASS
#endif
#include "Packages/com.ilyaplot.flora/Runtime/Common/Shaders/FloraFoliageDepth.hlsl"

struct DepthAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float2 bendUv : TEXCOORD1;
    float4 lod : TEXCOORD2;
    half4 color : COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct DepthVaryings
{
    float4 positionCS : SV_POSITION;
    float3 normalWS : TEXCOORD0;
};

float3 BentPosition(DepthAttributes input, out float3 normalWS)
{
    FloraInstance tuft = FloraCurrentInstance();
    float3 normalOS = input.normalOS;
    float3 thinnedOS = input.positionOS.xyz;
    float kept = ThinLeaf(thinnedOS, input.lod, tuft);
    float3 positionOS = VaryLeaf(thinnedOS, normalOS, input.bendUv.y, tuft);
    float3 positionWS = TransformObjectToWorld(positionOS);
    normalWS = TransformObjectToWorldNormal(normalOS);
    positionWS = BendLeaf(positionOS, positionWS, normalWS, input.bendUv.x, input.bendUv.y, BushIsSpike(input.color.a), tuft);
    return lerp(tuft.position, positionWS, kept);
}

DepthVaryings DepthVertex(DepthAttributes input)
{
    DepthVaryings output = (DepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    float3 normalWS;
    float3 positionWS = BentPosition(input, normalWS);
    output.positionCS = TransformWorldToHClip(positionWS);
    output.normalWS = normalWS;
    return output;
}

#if defined(BUSH_SHADOW_PASS)
DepthVaryings ShadowVertex(DepthAttributes input)
{
    DepthVaryings output = (DepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    float3 normalWS;
    float3 positionWS = BentPosition(input, normalWS);
    output.positionCS = FloraShadowClipPosition(positionWS, normalWS);
    output.normalWS = normalWS;
    return output;
}
#endif

half DepthFragment(DepthVaryings input) : SV_Target
{
    return input.positionCS.z;
}

half4 NormalsFragment(DepthVaryings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
{
    return FloraFacingNormal(input.normalWS, IS_FRONT_VFACE(face, true, false));
}

#endif
