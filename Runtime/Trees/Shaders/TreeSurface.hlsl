#ifndef FLORA_TREE_SURFACE_INCLUDED
#define FLORA_TREE_SURFACE_INCLUDED

// What a point of bark or leaf is before light falls on it: its colour, which way it faces, how open to the sky it
// is; leaves are cut out of their card here. Shared by the lit pass and the bake of the far picture.

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

#define TREE_PATCH_DRY_LOW 0.5
#define TREE_PATCH_DRY_HIGH 0.75
#define TREE_DRY_LIGHTNESS 2.0

struct TreeSurfaceInput
{
    float2 uv;
    float3 positionWS;
    float3 normalWS;
    float4 tangentWS;
    float3 crownCentreWS;
    // x - open to the sky, y - detail fade, z - tree tint, w - leaf random
    half4 shade;
    half patch;
    bool frontFace;
};

struct TreeSurface
{
    half3 albedo;
    half3 normalWS;
    half openness;
};

// Cuts a leaf out of its card. Far away a card covers few pixels and its alpha mips go soft; lifting alpha with the
// mip keeps the crown full.
void ClipLeafCard(half alpha, float2 uv)
{
    #if defined(TREE_LEAVES)
        float2 texels = uv * _BaseMap_TexelSize.zw;
        float2 dx = ddx(texels);
        float2 dy = ddy(texels);
        half mip = max(0.0, 0.5 * log2(max(dot(dx, dx), dot(dy, dy))));
        clip(alpha * (1.0 + mip * _MipAlphaBoost) - _Cutoff);
    #endif
}

TreeSurface TreeSurfaceOf(TreeSurfaceInput input)
{
    TreeSurface surface;
    half fade = input.shade.y;
    half4 texel = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
    ClipLeafCard(texel.a, input.uv);

    half3 albedo = texel.rgb * _BaseColor.rgb;
    albedo *= 1.0 + (input.shade.z * 2.0 - 1.0) * _TintVariation;
    #if defined(TREE_LEAVES)
        albedo *= 1.0 + (input.shade.w * 2.0 - 1.0) * _LeafLightness * (1.0 - fade);
        if (!input.frontFace) albedo *= _BackColor.rgb;
        albedo = lerp(albedo, _DryColor.rgb * Luminance(albedo) * TREE_DRY_LIGHTNESS,
                      smoothstep(TREE_PATCH_DRY_LOW, TREE_PATCH_DRY_HIGH, input.patch) * _PatchDry);
    #endif
    // Deep inside the crown less sky reaches.
    surface.openness = input.shade.x;
    surface.albedo = albedo * lerp(_ShadeColor.rgb, 1.0, lerp(surface.openness, 1.0, 1.0 - _InnerShade));

    float3 faceNormal = normalize(input.normalWS);
    float3 bitangent = input.tangentWS.w * cross(faceNormal, input.tangentWS.xyz);
    half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale * (1.0 - fade));
    float3 normalWS = normalize(TransformTangentToWorld(normalTS, half3x3(input.tangentWS.xyz, bitangent, faceNormal)));
    #if defined(TREE_LEAVES)
        // A thin leaf seen from behind shows the same relief turned inside out; far away the crown is one round shape.
        normalWS *= input.frontFace ? 1.0 : -1.0;
        float3 roundNormal = normalize(input.positionWS - input.crownCentreWS);
        normalWS = normalize(lerp(normalWS, roundNormal, lerp(_NormalSoftening, 1.0, fade)));
    #endif
    surface.normalWS = normalWS;
    return surface;
}

#endif
