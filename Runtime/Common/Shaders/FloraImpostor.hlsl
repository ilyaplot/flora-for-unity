#ifndef FLORA_IMPOSTOR_INCLUDED
#define FLORA_IMPOSTOR_INCLUDED

// The far picture of a plant: one card standing on the plant's base and turned to the camera, showing the picture
// baked from the side the camera looks from. Its colour and facing come from the bake, the light from the scene's
// sun now, so far plants darken and brighten with the near ones.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "FloraInstancing.hlsl"
#include "FloraFoliageLighting.hlsl"
#include "FloraFoliageDepth.hlsl"
#include "FloraImpostorBake.hlsl"

#define FLORA_IMPOSTOR_TWO_PI 6.28318530718

TEXTURE2D(_ImpostorAlbedo);
SAMPLER(sampler_ImpostorAlbedo);
TEXTURE2D(_ImpostorNormal);
SAMPLER(sampler_ImpostorNormal);

CBUFFER_START(UnityPerMaterial)
    float4 _ImpostorAlbedo_TexelSize;
    // x - pictures around the plant, y - variants (rows of the atlas)
    float4 _ImpostorLayout;
    half _Cutoff;
    half _MipAlphaBoost;
    half _TintVariation;
    half _Wrap;
    half _ShadowSoftness;
    half _FarSelfShadow;
CBUFFER_END

struct ImpostorAttributes
{
    // x - across the card, y - up, metres at plant scale 1
    float4 positionOS : POSITION;
    float2 uv : TEXCOORD0;
    // x - this variant's row in the atlas
    float2 row : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct ImpostorVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float2 uv : TEXCOORD1;
    // x, y - cosine and sine of the plant's turn, z - plant tint
    half3 turn : TEXCOORD2;
    half fogFactor : TEXCOORD3;
};

// Called by UNITY_SETUP_INSTANCE_ID; the card places itself in ImpostorVertex.
void setup()
{
}

ImpostorVaryings ImpostorVertex(ImpostorAttributes input)
{
    ImpostorVaryings output = (ImpostorVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    FloraInstance plant = FloraCurrentInstance();
    float scale = FloraShrunkScale(plant);

    float2 toCamera = _WorldSpaceCameraPos.xz - plant.position.xz;
    float2 view = toCamera / max(length(toCamera), FLORA_MIN_SCALE);
    float3 right = float3(-view.y, 0, view.x);
    float3 positionWS = plant.position + right * (input.positionOS.x * scale)
                        + float3(0, input.positionOS.y * scale * plant.heightScale, 0);

    // The side of the plant the camera sees, in the plant's own space, picks the picture.
    float cosine = cos(plant.yaw);
    float sine = sin(plant.yaw);
    float2 objectView = float2(cosine * view.x - sine * view.y, sine * view.x + cosine * view.y);
    float frames = _ImpostorLayout.x;
    float frame = fmod(round(atan2(objectView.x, objectView.y) / FLORA_IMPOSTOR_TWO_PI * frames) + frames, frames);

    output.positionWS = positionWS;
    output.positionCS = TransformWorldToHClip(positionWS);
    output.uv = float2((frame + input.uv.x) / frames, (input.row.x + input.uv.y) / _ImpostorLayout.y);
    output.turn = half3(cosine, sine, plant.tint);
    output.fogFactor = ComputeFogFactor(output.positionCS.z);
    return output;
}

// Cuts the plant out of its card. Far mips of a cut-out go soft and thin it; lifting alpha with the mip keeps it full.
half4 ImpostorAlbedo(float2 uv)
{
    half4 albedo = SAMPLE_TEXTURE2D(_ImpostorAlbedo, sampler_ImpostorAlbedo, uv);
    float2 texels = uv * _ImpostorAlbedo_TexelSize.zw;
    float2 dx = ddx(texels);
    float2 dy = ddy(texels);
    half mip = max(0.0, 0.5 * log2(max(dot(dx, dx), dot(dy, dy))));
    clip(albedo.a * (1.0 + mip * _MipAlphaBoost) - _Cutoff);
    return albedo;
}

// The baked facing turned with the plant into the world, and how open the point is to the sky.
float3 ImpostorNormal(ImpostorVaryings input, out half skyOpen)
{
    half4 packed = SAMPLE_TEXTURE2D(_ImpostorNormal, sampler_ImpostorNormal, input.uv);
    float3 normalOS = FloraImpostorNormal(packed);
    skyOpen = packed.a;
    half cosine = input.turn.x;
    half sine = input.turn.y;
    return float3(cosine * normalOS.x + sine * normalOS.z, normalOS.y, -sine * normalOS.x + cosine * normalOS.z);
}

half4 ImpostorFragment(ImpostorVaryings input) : SV_Target
{
    half4 albedo = ImpostorAlbedo(input.uv);
    FloraFoliageSurface surface;
    surface.normalWS = ImpostorNormal(input, surface.skyOpen);
    surface.albedo = albedo.rgb * (1.0 + (input.turn.z * 2.0 - 1.0) * _TintVariation);
    surface.positionWS = input.positionWS;
    surface.positionCS = input.positionCS;
    surface.fade = 1;
    surface.gloss = 0;
    surface.translucency = 0;
    FloraFoliageSettings settings;
    settings.wrap = _Wrap;
    settings.shadowSoftness = _ShadowSoftness;
    settings.farSelfShadow = _FarSelfShadow;
    settings.specularPower = 1;
    settings.specularStrength = 0;
    FloraFoliageLight light = FloraLightFoliage(surface, settings);
    return half4(MixFog(light.color, input.fogFactor), 1);
}

half ImpostorDepthFragment(ImpostorVaryings input) : SV_Target
{
    ImpostorAlbedo(input.uv);
    return input.positionCS.z;
}

half4 ImpostorNormalsFragment(ImpostorVaryings input) : SV_Target
{
    ImpostorAlbedo(input.uv);
    half skyOpen;
    return FloraFacingNormal(ImpostorNormal(input, skyOpen), true);
}

#endif
