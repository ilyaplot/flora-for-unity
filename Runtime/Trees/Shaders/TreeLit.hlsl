#ifndef FLORA_TREE_LIT_INCLUDED
#define FLORA_TREE_LIT_INCLUDED

// Bark and leaves lit the way Flora grass and bushes are lit, so a tree sits in the same scene: soft wrapped sun,
// soft shadows, sky light darkened inside the crown, light through the leaves, a small highlight and no sky
// reflection. Far away the crown is shaded as one round shape, so single leaves do not flicker.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "TreeSurface.hlsl"

#define TREE_TRANSLUCENCY_POWER 3.0
#define TREE_TRANSLUCENCY_SPREAD 0.5
#define TREE_FAR_SELF_SHADOW 0.65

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
};

Varyings LitVertex(Attributes input)
{
    Varyings output = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    BushInstance tree = CurrentTree();

    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
    TreeWindInput wind;
    wind.positionOS = input.positionOS.xyz;
    wind.limb = input.limb;
    wind.twig = input.twig;
    wind.leaf = input.leaf;
    wind.normalWS = normalWS;
    positionWS = BendTree(wind, positionWS, tree);

    output.positionCS = TransformWorldToHClip(positionWS);
    output.positionWS = positionWS;
    output.normalWS = normalWS;
    output.tangentWS = float4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w * GetOddNegativeScale());
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    output.shade = half4(input.color.r, TreeDetailFade(tree.position), tree.tint, input.leaf.y);
    output.crownCentreWS = TreeCrownCentre(tree);
    output.patch = FloraPatchNoise(tree.position.xz, _PatchFrequency);
    output.fogFactor = ComputeFogFactor(output.positionCS.z);
    return output;
}

// Light on a point of the tree; fade - 0 near, 1 where single leaves are no longer drawn apart.
half3 LightTreeSurface(TreeSurface surface, float3 positionWS, float4 positionCS, half fade)
{
    half3 albedo = surface.albedo;
    half3 normalWS = surface.normalWS;
    half3 viewDirectionWS = GetWorldSpaceNormalizeViewDir(positionWS);
    half directOcclusion = 1.0;
    half indirectOcclusion = surface.openness;
    #if defined(_SCREEN_SPACE_OCCLUSION)
        AmbientOcclusionFactor screenOcclusion = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(positionCS));
        directOcclusion = screenOcclusion.directAmbientOcclusion;
        indirectOcclusion *= screenOcclusion.indirectAmbientOcclusion;
    #endif

    Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS));
    half shadow = lerp(sun.shadowAttenuation, 1.0, _ShadowSoftness);
    #if defined(TREE_LEAVES)
        shadow *= lerp(1.0, TREE_FAR_SELF_SHADOW, fade);
    #endif
    half wrapped = saturate((dot(normalWS, sun.direction) + _Wrap) / (1.0 + _Wrap));
    half3 color = albedo * sun.color * (wrapped * shadow * directOcclusion);

    #if defined(TREE_LEAVES)
        half through = pow(saturate(dot(viewDirectionWS, -sun.direction)), TREE_TRANSLUCENCY_POWER)
                       * saturate(dot(-normalWS, sun.direction) + TREE_TRANSLUCENCY_SPREAD);
        color += albedo * _TranslucencyColor.rgb * sun.color * (sun.shadowAttenuation * through * _Translucency * surface.openness);
        half3 halfDirection = normalize(sun.direction + viewDirectionWS);
        half highlight = pow(saturate(dot(normalWS, halfDirection)), _SpecularPower) * _SpecularStrength * (1.0 - fade);
        color += sun.color * (highlight * sun.shadowAttenuation);
    #endif

    return color + SampleSH(normalWS) * indirectOcclusion * albedo;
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
    surfaceInput.frontFace = IS_FRONT_VFACE(face, true, false);
    TreeSurface surface = TreeSurfaceOf(surfaceInput);
    half3 color = LightTreeSurface(surface, input.positionWS, input.positionCS, input.shade.y);
    return half4(MixFog(color, input.fogFactor), 1);
}

#endif
