#ifndef FLORA_TREE_DEPTH_INCLUDED
#define FLORA_TREE_DEPTH_INCLUDED

// Shadow, depth and depth-normals passes: the same swaying tree as the lit pass; leaves cut out by the texture.

#if defined(TREE_SHADOW_PASS)
    #define FLORA_SHADOW_PASS
#endif
#include "Packages/com.ilyaplot.flora/Runtime/Common/Shaders/FloraFoliageDepth.hlsl"

struct DepthAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float2 uv : TEXCOORD0;
    float2 limb : TEXCOORD1;
    float2 twig : TEXCOORD2;
    float2 leaf : TEXCOORD3;
    half4 color : COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct DepthVaryings
{
    float4 positionCS : SV_POSITION;
    float3 normalWS : TEXCOORD0;
    float2 uv : TEXCOORD1;
};

float3 BentPosition(DepthAttributes input, out float3 normalWS)
{
    FloraInstance tree = FloraCurrentInstance();
    normalWS = TransformObjectToWorldNormal(input.normalOS);
    TreeWindInput wind;
    wind.positionOS = input.positionOS.xyz;
    wind.limb = input.limb;
    wind.twig = input.twig;
    wind.leaf = input.leaf;
    wind.normalWS = normalWS;
    wind.onGround = input.color.g;
    return BendTree(wind, TransformObjectToWorld(input.positionOS.xyz), tree);
}

DepthVaryings DepthVertex(DepthAttributes input)
{
    DepthVaryings output = (DepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    float3 normalWS;
    output.positionCS = TransformWorldToHClip(BentPosition(input, normalWS));
    output.normalWS = normalWS;
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    return output;
}

#if defined(TREE_SHADOW_PASS)
DepthVaryings ShadowVertex(DepthAttributes input)
{
    DepthVaryings output = (DepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    float3 normalWS;
    output.positionCS = FloraShadowClipPosition(BentPosition(input, normalWS), normalWS);
    output.normalWS = normalWS;
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    return output;
}
#endif

void ClipLeaf(float2 uv)
{
    #if defined(TREE_LEAVES)
        clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a - _Cutoff);
    #endif
}

half DepthFragment(DepthVaryings input) : SV_Target
{
    ClipLeaf(input.uv);
    return input.positionCS.z;
}

half4 NormalsFragment(DepthVaryings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
{
    ClipLeaf(input.uv);
    return FloraFacingNormal(input.normalWS, IS_FRONT_VFACE(face, true, false));
}

#endif
