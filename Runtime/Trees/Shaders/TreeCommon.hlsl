#ifndef FLORA_TREE_COMMON_INCLUDED
#define FLORA_TREE_COMMON_INCLUDED

// Shared by every pass of the bark and leaf shaders: where the tree stands and how the scene's wind and pushes move
// it. The stem sways slowly and little, limbs swing faster, twigs faster still, leaves tremble. Every vertex carries
// how far along its limb and twig it is (UV1, UV2), so the whole limb with its twigs and leaves swings together.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.ilyaplot.flora/Runtime/Wind/Shaders/FloraWind.hlsl"
#include "Packages/com.ilyaplot.flora/Runtime/Common/Shaders/FloraNoise.hlsl"
#include "Packages/com.ilyaplot.flora/Runtime/Common/Shaders/FloraDetailFade.hlsl"
#include "Packages/com.ilyaplot.flora/Runtime/Common/Shaders/FloraInstancing.hlsl"

TEXTURE2D(_BaseMap);
SAMPLER(sampler_BaseMap);
TEXTURE2D(_BumpMap);
SAMPLER(sampler_BumpMap);
// The terrain under the trees, so litter lies on it; FloraTrees sets it.
TEXTURE2D(_GroundHeightmap);
SAMPLER(sampler_GroundHeightmap);

CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    float4 _BaseMap_TexelSize;
    half4 _BaseColor;
    half4 _ShadeColor;
    half4 _BackColor;
    half4 _TranslucencyColor;
    half4 _DryColor;
    half _BumpScale;
    half _Cutoff;
    half _MipAlphaBoost;
    half _TintVariation;
    half _LeafLightness;
    half _InnerShade;
    half _Wrap;
    half _ShadowSoftness;
    half _Translucency;
    half _NormalSoftening;
    half _SpecularStrength;
    half _SpecularPower;
    float _PatchFrequency;
    float _PatchDry;
    half _PatchShade;
    half _FarSelfShadow;
    float _CrownCentreShare;
    float _DetailFadeStart;
    float _DetailFadeEnd;
    float _TreeHeight;
    float _TrunkLean;
    float _TrunkSway;
    float _TrunkSwaySpeed;
    float _LimbLength;
    float _LimbLean;
    float _LimbSway;
    float _LimbSwaySpeed;
    float _TwigLength;
    float _TwigSway;
    float _TwigSwaySpeed;
    float _FlutterAmount;
    float _FlutterSpeed;
    float _PushResponse;
    float _PushTrunk;
    float _PushHeight;
    half4 _LitterColor;
    half4 _DustColor;
    half _DustHeight;
    half _DustAmount;
    float4 _GroundHeightmap_TexelSize;
    // xyz - the terrain's corner, w - 1 when there is a terrain
    float4 _GroundOrigin;
    // the terrain's size, metres
    float4 _GroundSize;
CBUFFER_END

// Unity stores terrain heights in half the range of the heightmap texture.
#define TREE_TERRAIN_MAX_HEIGHT (32766.0 / 65535.0)

#define TREE_TWO_PI 6.28318530718
#define TREE_CALM_SHARE 0.35
#define TREE_LIMB_LIFT 0.35
#define TREE_LIMB_SECOND_RATE 1.37
#define TREE_TWIG_SIDE 0.6
#define TREE_FLUTTER_LEAF_PHASE 37.0
#define TREE_FLUTTER_ALONG_PHASE 2.5

struct TreeWindInput
{
    float3 positionOS;
    float2 limb;      // metres along the limb, limb phase
    float2 twig;      // metres along the twig, twig phase
    float2 leaf;      // along the leaf 0..1, leaf random; zero on bark
    float3 normalWS;
    // 1 on litter lying on the ground, 0 on the tree
    float onGround;
};

// 0 near the camera, 1 where the crown is shaded as one shape without single-leaf detail.
float TreeDetailFade(float3 treePosition)
{
    return FloraDetailFade(treePosition, _DetailFadeStart, _DetailFadeEnd);
}

float3 TreeCrownCentre(FloraInstance tree)
{
    return tree.position + float3(0, _TreeHeight * tree.scale * tree.heightScale * _CrownCentreShare, 0);
}

// Called by UNITY_SETUP_INSTANCE_ID: places this copy of the mesh on its tree and shrinks far trees away.
void setup()
{
    #if defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
        FloraInstance tree = FloraCurrentInstance();
        float scale = FloraShrunkScale(tree);
        FloraPlaceInstance(tree, scale, scale * tree.heightScale);
    #endif
}

// Moves a vertex of the tree with the wind and the pushes, in world space.
// Height of the terrain under a point, world Y.
float GroundHeight(float2 positionXZ)
{
    float2 share = saturate((positionXZ - _GroundOrigin.xz) / _GroundSize.xz);
    float2 uv = (share * (_GroundHeightmap_TexelSize.zw - 1.0) + 0.5) * _GroundHeightmap_TexelSize.xy;
    float height = SAMPLE_TEXTURE2D_LOD(_GroundHeightmap, sampler_GroundHeightmap, uv, 0).r;
    return _GroundOrigin.y + height / TREE_TERRAIN_MAX_HEIGHT * _GroundSize.y;
}

// Litter lies on the terrain where it is, as high above it as it was built above the tree's foot.
float3 LayOnGround(float3 positionWS, float3 positionOS, FloraInstance tree)
{
    if (_GroundOrigin.w < 0.5) return positionWS;
    return float3(positionWS.x, GroundHeight(positionWS.xz) + positionOS.y * tree.scale, positionWS.z);
}

float3 BendTree(TreeWindInput input, float3 positionWS, FloraInstance tree)
{
    // Litter on the ground lies still.
    if (input.onGround > 0.5) return LayOnGround(positionWS, input.positionOS, tree);
    float time = _Time.y;
    float2 wind = FloraWindDirection();
    float2 side = float2(-wind.y, wind.x);
    float height = max(_TreeHeight * tree.scale * tree.heightScale, FLORA_MIN_SCALE);
    float heightShare = saturate(input.positionOS.y / max(_TreeHeight, FLORA_MIN_SCALE));
    float treeGust = FloraGust(tree.position);
    // Gusts run through the crown: each limb catches the gust where it is.
    float gust = FloraGust(positionWS);

    // The stem: slow and small, bending more towards the top.
    float trunkBend = heightShare * heightShare;
    float trunkSway = sin(time * _TrunkSwaySpeed + tree.tint * TREE_TWO_PI) * _TrunkSway * (TREE_CALM_SHARE + treeGust);
    float2 offset = wind * (treeGust * _TrunkLean + trunkSway) * trunkBend * tree.scale;

    // A limb swings about where it leaves the stem, faster; a little up and down too.
    float limbShare = saturate(input.limb.x / max(_LimbLength, FLORA_MIN_SCALE));
    float limbBend = limbShare * limbShare;
    float limbPhase = input.limb.y * TREE_TWO_PI;
    float limbSwing = sin(time * _LimbSwaySpeed + limbPhase) * _LimbSway * (TREE_CALM_SHARE + gust);
    float limbLift = sin(time * _LimbSwaySpeed * TREE_LIMB_SECOND_RATE + limbPhase) * _LimbSway * TREE_LIMB_LIFT * (TREE_CALM_SHARE + gust);
    offset += (wind * (gust * _LimbLean + limbSwing)) * limbBend * tree.scale;
    float lift = limbLift * limbBend * tree.scale;

    // Twigs flick on their own, faster still, partly across the wind.
    float twigShare = saturate(input.twig.x / max(_TwigLength, FLORA_MIN_SCALE));
    float twigSwing = sin(time * _TwigSwaySpeed + input.twig.y * TREE_TWO_PI) * _TwigSway * (TREE_CALM_SHARE + gust) * twigShare;
    offset += (wind + side * TREE_TWIG_SIDE) * twigSwing * tree.scale;

    // A push bends limbs, twigs and leaves; the stem hardly. Only what is within reach of someone walking under the tree
    // feels it: the crown above their head moves with the wind alone.
    float aboveGround = positionWS.y - tree.position.y;
    float pushReach = saturate(1.0 - aboveGround / max(_PushHeight, FLORA_MIN_SCALE));
    float2 push = FloraPush(positionWS) * _PushResponse * pushReach;
    offset += push * saturate(trunkBend * _PushTrunk + limbBend + twigShare);

    // Branches keep their length: what moves sideways drops a little.
    float drop = dot(offset, offset) / (2.0 * height);
    float3 bent = positionWS + float3(offset.x, lift - drop, offset.y);

    // Leaves tremble across their face; the tip more than the stalk end.
    float flutterAmount = _FlutterAmount * (TREE_CALM_SHARE + gust + length(push));
    float flutter = sin(time * _FlutterSpeed + input.leaf.y * TREE_FLUTTER_LEAF_PHASE + input.leaf.x * TREE_FLUTTER_ALONG_PHASE)
                    * flutterAmount * (0.5 + input.leaf.x * 0.5) * step(FLORA_MIN_SCALE, input.leaf.y)
                    * (1.0 - TreeDetailFade(tree.position));
    return bent + input.normalWS * flutter * tree.scale;
}

#endif
