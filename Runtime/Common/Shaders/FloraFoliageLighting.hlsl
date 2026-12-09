#ifndef FLORA_FOLIAGE_LIGHTING_INCLUDED
#define FLORA_FOLIAGE_LIGHTING_INCLUDED

// Light shared by every Flora plant that is not grass, so all of them sit in one scene with the grass: soft wrapped
// sun, soft shadows, sky light, a small sun highlight and light through thin leaves; no sky reflection, which turns
// a plant into plastic. A plant's shader works out its own surface (colour, normal, gloss) and lights it here.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "FloraNoise.hlsl"

#define FLORA_TRANSLUCENCY_POWER 3.0
#define FLORA_TRANSLUCENCY_SPREAD 0.5
// Patch noise ranges taken from the grass, so every plant darkens and dries in the same places as the grass.
#define FLORA_PATCH_SHADE_LOW 0.25
#define FLORA_PATCH_SHADE_HIGH 0.5
#define FLORA_PATCH_DRY_LOW 0.5
#define FLORA_PATCH_DRY_HIGH 0.75
#define FLORA_MIN_DUST_HEIGHT 0.001

struct FloraFoliageSurface
{
    half3 albedo;
    // Facing the viewer: a shader of two-sided leaves turns it over on the back face before lighting.
    float3 normalWS;
    float3 positionWS;
    // Clip-space position of the pixel, for screen-space occlusion.
    float4 positionCS;
    // 0 deep inside the plant, 1 open to the sky.
    half skyOpen;
    // 0 near the camera, 1 where the plant is drawn as one even shape without small detail.
    half fade;
    // Scales the sun highlight, 0..1.
    half gloss;
    // Colour times strength of the sunlight that comes through a thin leaf; 0 for thick surfaces like bark.
    half3 translucency;
};

struct FloraFoliageSettings
{
    // How far the sunlit side wraps round the shape, 0 - hard, 1 - very soft.
    half wrap;
    // 0 - full shadows, 1 - no shadows.
    half shadowSoftness;
    // Share of sunlight a far plant keeps after its parts shade each other: its small parts are too small for the
    // shadow map, so it takes this average instead.
    half farSelfShadow;
    half specularPower;
    half specularStrength;
};

struct FloraFoliageLight
{
    // Sun, light through, highlight and sky light together.
    half3 color;
    // Parts a plant's shader may use for its own touches, such as a sheen.
    half3 skyLight;
    half3 sunColor;
    half wrapped;
    half shadow;
    half sunShadow;
    half highlight;
};

FloraFoliageLight FloraLightFoliage(FloraFoliageSurface surface, FloraFoliageSettings settings)
{
    half3 viewDirectionWS = GetWorldSpaceNormalizeViewDir(surface.positionWS);
    half directOcclusion = 1.0;
    half indirectOcclusion = surface.skyOpen;
    #if defined(_SCREEN_SPACE_OCCLUSION)
        AmbientOcclusionFactor screenOcclusion = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(surface.positionCS));
        directOcclusion = screenOcclusion.directAmbientOcclusion;
        indirectOcclusion *= screenOcclusion.indirectAmbientOcclusion;
    #endif

    Light sun = GetMainLight(TransformWorldToShadowCoord(surface.positionWS));
    FloraFoliageLight light;
    light.sunColor = sun.color;
    light.sunShadow = sun.shadowAttenuation;
    light.shadow = lerp(sun.shadowAttenuation, 1.0, settings.shadowSoftness) * lerp(1.0, settings.farSelfShadow, surface.fade);
    light.wrapped = saturate((dot(surface.normalWS, sun.direction) + settings.wrap) / (1.0 + settings.wrap));
    half3 direct = surface.albedo * sun.color * (light.wrapped * light.shadow * directOcclusion);

    half through = pow(saturate(dot(viewDirectionWS, -sun.direction)), FLORA_TRANSLUCENCY_POWER)
                   * saturate(dot(-surface.normalWS, sun.direction) + FLORA_TRANSLUCENCY_SPREAD);
    half3 translucent = surface.albedo * surface.translucency * sun.color
                        * (sun.shadowAttenuation * through * surface.skyOpen * (1.0 - surface.fade));

    half3 halfDirection = normalize(sun.direction + viewDirectionWS);
    light.highlight = pow(saturate(dot(surface.normalWS, halfDirection)), settings.specularPower) * settings.specularStrength * surface.gloss;
    half3 specular = sun.color * (light.highlight * sun.shadowAttenuation);

    light.skyLight = SampleSH(surface.normalWS) * indirectOcclusion;
    light.color = direct + translucent + specular + light.skyLight * surface.albedo;
    return light;
}

// Warm light the sunlit ground throws up onto a plant: strongest on faces turned down to the ground, such as the
// undersides of leaves. bounce - the ground's colour times strength; 0 leaves the plant as it was.
half3 FloraGroundBounce(half3 albedo, float3 normalWS, FloraFoliageLight light, half3 bounce)
{
    half3 sunDirection = GetMainLight().direction;
    half facingGround = saturate(0.5 - 0.5 * normalWS.y);
    return albedo * bounce * light.sunColor * (saturate(sunDirection.y) * facingGround);
}

// Dust and sand settled on the low parts of a plant, thinning out up to dustHeight metres above the ground.
// dust - how much, 0 none.
half3 FloraGroundDust(half3 albedo, float heightAboveGround, half3 dustColor, float dustHeight, half dust)
{
    half settled = 1.0 - smoothstep(0.0, max(dustHeight, FLORA_MIN_DUST_HEIGHT), heightAboveGround);
    return lerp(albedo, dustColor, settled * dust);
}

// The grass's colour patches on a plant: darker on one side of the patch noise, dry on the other.
half3 FloraPatchTint(half3 albedo, half patch, half shade, half3 dryColor, half dry)
{
    albedo *= lerp(shade, 1.0, smoothstep(FLORA_PATCH_SHADE_LOW, FLORA_PATCH_SHADE_HIGH, patch));
    return lerp(albedo, dryColor, smoothstep(FLORA_PATCH_DRY_LOW, FLORA_PATCH_DRY_HIGH, patch) * dry);
}

#endif
