#ifndef FLORA_TREE_LIT_INCLUDED
#define FLORA_TREE_LIT_INCLUDED

// Bark and leaves of a tree: their own colour, relief and cut-out; the light is the one every Flora plant shares.

#include "TreeSurface.hlsl"

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    float2 limb : TEXCOORD1;
    float2 twig : TEXCOORD2;
    float2 leaf : TEXCOORD3;
    half4 color : COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float4 tangentWS : TEXCOORD2;
    float2 uv : TEXCOORD3;
    // x - open to the sky, y - detail fade, z - tree tint, w - leaf random
    half4 shade : TEXCOORD4;
    float3 crownCentreWS : TEXCOORD5;
    half fogFactor : TEXCOORD6;
    half patch : TEXCOORD7;
    half onGround : TEXCOORD8;
    // metres above the tree's foot
    half footHeight : TEXCOORD9;
};

Varyings LitVertex(Attributes input)
{
    Varyings output = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    FloraInstance tree = FloraCurrentInstance();

    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
    TreeWindInput wind;
    wind.positionOS = input.positionOS.xyz;
    wind.limb = input.limb;
    wind.twig = input.twig;
    wind.leaf = input.leaf;
    wind.normalWS = normalWS;
    wind.onGround = input.color.g;
    positionWS = BendTree(wind, positionWS, tree);

    output.positionCS = TransformWorldToHClip(positionWS);
    output.positionWS = positionWS;
    output.normalWS = normalWS;
    output.tangentWS = float4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w * GetOddNegativeScale());
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    output.shade = half4(input.color.r, TreeDetailFade(tree.position), tree.tint, input.leaf.y);
    output.crownCentreWS = TreeCrownCentre(tree);
    output.patch = FloraPatchNoise(tree.position.xz, _PatchFrequency);
    output.onGround = input.color.g;
    output.footHeight = positionWS.y - tree.position.y;
    output.fogFactor = ComputeFogFactor(output.positionCS.z);
    return output;
}

// Light on a point of the tree; fade - 0 near, 1 where single leaves are no longer drawn apart.
half3 LightTreeSurface(TreeSurface surface, float3 positionWS, float4 positionCS, half fade)
{
    FloraFoliageSurface foliage;
    foliage.albedo = surface.albedo;
    foliage.normalWS = surface.normalWS;
    foliage.positionWS = positionWS;
    foliage.positionCS = positionCS;
    foliage.skyOpen = surface.openness;
    foliage.fade = fade;
    FloraFoliageSettings settings;
    settings.wrap = _Wrap;
    settings.shadowSoftness = _ShadowSoftness;
    settings.specularPower = _SpecularPower;
    settings.specularStrength = _SpecularStrength;
    #if defined(TREE_LEAVES)
        foliage.gloss = 1.0 - fade;
        foliage.translucency = _TranslucencyColor.rgb * _Translucency * (1.0 - surface.onGround);
        settings.farSelfShadow = _FarSelfShadow;
    #else
        // Bark is thick and dull, and a far stem is too thin to shade itself.
        foliage.gloss = 0;
        foliage.translucency = 0;
        settings.farSelfShadow = 1;
    #endif
    return FloraLightFoliage(foliage, settings).color;
}

half4 LitFragment(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
{
    TreeSurfaceInput surfaceInput;
    surfaceInput.uv = input.uv;
    surfaceInput.positionWS = input.positionWS;
    surfaceInput.normalWS = input.normalWS;
    surfaceInput.tangentWS = input.tangentWS;
    surfaceInput.crownCentreWS = input.crownCentreWS;
    surfaceInput.shade = input.shade;
    surfaceInput.patch = input.patch;
    surfaceInput.onGround = input.onGround;
    surfaceInput.footHeight = input.footHeight;
    surfaceInput.frontFace = IS_FRONT_VFACE(face, true, false);
    TreeSurface surface = TreeSurfaceOf(surfaceInput);
    half3 color = LightTreeSurface(surface, input.positionWS, input.positionCS, input.shade.y);
    return half4(MixFog(color, input.fogFactor), 1);
}

#endif
