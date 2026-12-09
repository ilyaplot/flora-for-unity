#ifndef FLORA_TREE_BAKE_INCLUDED
#define FLORA_TREE_BAKE_INCLUDED

// Bake of the far picture: the still tree, no wind, drawn into two pictures at once - colour, and the way each point
// faces in the tree's own space with how open it is to the sky. The far picture is lit later, under the scene's sun.

#include "TreeSurface.hlsl"

#define TREE_BAKE_NEUTRAL_TINT 0.5

struct BakeAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    float2 leaf : TEXCOORD3;
    half4 color : COLOR;
};

struct BakeVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float4 tangentWS : TEXCOORD2;
    float2 uv : TEXCOORD3;
    half4 shade : TEXCOORD4;
};

struct BakeTargets
{
    half4 albedo : SV_Target0;
    half4 normal : SV_Target1;
};

BakeVaryings BakeVertex(BakeAttributes input)
{
    BakeVaryings output = (BakeVaryings)0;
    output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
    output.positionCS = TransformWorldToHClip(output.positionWS);
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    output.tangentWS = float4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w);
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    // Fully far: no single-leaf detail, the crown one round shape; the tint of each tree is added when drawn.
    output.shade = half4(input.color.r, 1.0, TREE_BAKE_NEUTRAL_TINT, input.leaf.y);
    return output;
}

BakeTargets BakeFragment(BakeVaryings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC)
{
    TreeSurfaceInput surfaceInput;
    surfaceInput.uv = input.uv;
    surfaceInput.positionWS = input.positionWS;
    surfaceInput.normalWS = input.normalWS;
    surfaceInput.tangentWS = input.tangentWS;
    surfaceInput.crownCentreWS = float3(0, _TreeHeight * _CrownCentreShare, 0);
    surfaceInput.shade = input.shade;
    surfaceInput.patch = 0;
    surfaceInput.frontFace = IS_FRONT_VFACE(face, true, false);
    TreeSurface surface = TreeSurfaceOf(surfaceInput);

    BakeTargets targets;
    targets.albedo = half4(surface.albedo, 1);
    targets.normal = half4(surface.normalWS * 0.5 + 0.5, surface.openness);
    return targets;
}

#endif
