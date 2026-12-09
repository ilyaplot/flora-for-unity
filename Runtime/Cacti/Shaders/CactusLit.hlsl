#ifndef FLORA_CACTUS_LIT_INCLUDED
#define FLORA_CACTUS_LIT_INCLUDED

// The cactus skin: colour, grooves, bark, felt and spines from the skin texture, its relief. Light comes from
// Flora's shared foliage light; the cactus adds only its spines glowing against the sun.

#include "Packages/com.ilyaplot.flora/Runtime/Common/Shaders/FloraFoliageLighting.hlsl"

#define CACTUS_GLOW_POWER 4.0
#define CACTUS_RIM_POWER 2.0
#define CACTUS_RIM_BASE 0.35
// Bark cracks run up and down in strips, broken along their length.
#define CACTUS_CRACK_STRETCH 0.25
#define CACTUS_CRACK_LOW 0.55
#define CACTUS_CRACK_HIGH 0.75
// Bark keeps this share of the spines: old bases lose most of theirs.
#define CACTUS_BARK_SPINES 0.15
#define CACTUS_GRAIN_MEAN 0.5
// Mean groove of the rib profile: far away, where a rib is thinner than a pixel, the skin takes this even tone and
// the plain tube's normal, so the ribs do not flicker into stripes.
#define CACTUS_GROOVE_MEAN 0.55
// Dust lies in ragged tongues up the grooves, not in a level band.
#define CACTUS_DUST_RAGGED 0.6
#define CACTUS_DUST_NOISE_PER_METER 2.0
// The last few centimetres above the sand take the sand's own colour, so stem and ground meet without a seam.
#define CACTUS_SAND_HEIGHT 0.12
// Scars: corky blotches a couple of ribs wide and a span tall, healed over old wounds.
#define CACTUS_SCAR_ACROSS 0.45
#define CACTUS_SCAR_PER_METER 1.6
#define CACTUS_SCAR_EDGE 0.08
#define CACTUS_SCAR_SALT 17.0
#define CACTUS_CONTACT_HEIGHT 0.5

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    half4 color : COLOR;
    float3 tubeOS : TEXCOORD1;
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float4 tangentWS : TEXCOORD2;
    // x - ribs around, y - tiles of skin along the stem.
    float2 skinUv : TEXCOORD3;
    // x - groove, y - bark, z - stem random, w - 0 at the stem's base, 1 at its top.
    half4 stem : TEXCOORD4;
    // x - this cactus's tint, y - detail fade, 0 near, 1 far, z - metres above the ground at the cactus's foot.
    half3 detail : TEXCOORD5;
    half fogFactor : TEXCOORD6;
    float3 tubeWS : TEXCOORD7;
};

Varyings LitVertex(Attributes input)
{
    Varyings output = (Varyings)0;
    float3 foot = CactusFoot();
    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    output.positionCS = TransformWorldToHClip(positionWS);
    output.positionWS = positionWS;
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    output.tubeWS = TransformObjectToWorldNormal(input.tubeOS);
    output.tangentWS = float4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w * GetOddNegativeScale());
    output.skinUv = float2(input.uv.x, input.uv.y / (_AreoleSpacing * _AreolesPerTile));
    output.stem = input.color;
    output.detail = half3(FloraHash21(foot.xz), FloraDetailFade(foot, _DetailFadeStart, _DetailFadeEnd), positionWS.y - foot.y);
    output.fogFactor = ComputeFogFactor(output.positionCS.z);
    return output;
}

// Groove depth as the skin shows it: the real one near, the mean one far away.
half SeenGroove(Varyings input)
{
    return lerp(input.stem.x, CACTUS_GROOVE_MEAN, input.detail.y);
}

half3 SkinAlbedo(Varyings input, half4 skin, out half spines)
{
    half groove = SeenGroove(input);
    half bark = input.stem.y;
    half3 albedo = lerp(_BaseColor.rgb, _TopColor.rgb, smoothstep(1.0 - _TopShare, 1.0, input.stem.w));
    albedo *= 1.0 + (input.detail.x * 2.0 - 1.0) * _TintVariation;
    albedo *= 1.0 + (skin.b - CACTUS_GRAIN_MEAN) * _GrainStrength;
    albedo *= lerp(1.0, _GrooveShade, groove);

    // Old bark: grey-brown, cracked in up-and-down strips.
    float2 barkPlace = float2(input.skinUv.x, input.positionWS.y * CACTUS_CRACK_STRETCH * _BarkCracksPerMeter);
    half crack = smoothstep(CACTUS_CRACK_LOW, CACTUS_CRACK_HIGH, FloraSmoothNoise(barkPlace + input.stem.z * _BarkCracksPerMeter));
    albedo = lerp(albedo, lerp(_BarkColor.rgb, _BarkCrackColor.rgb, crack), bark);

    // Healed scars: grey-brown corky blotches.
    float2 scarPlace = float2(input.skinUv.x * CACTUS_SCAR_ACROSS, input.positionWS.y * CACTUS_SCAR_PER_METER + input.stem.z * CACTUS_SCAR_SALT);
    half scarLevel = 1.0 - _Scars;
    half scar = smoothstep(scarLevel, scarLevel + CACTUS_SCAR_EDGE, FloraSmoothNoise(scarPlace));
    albedo = lerp(albedo, _ScarColor.rgb * (1.0 + (skin.b - CACTUS_GRAIN_MEAN) * _GrainStrength), scar * (1.0 - bark));

    spines = skin.r * _Spines * lerp(1.0, CACTUS_BARK_SPINES, bark);
    albedo = lerp(albedo, _FeltColor.rgb, skin.g * _Spines * (1.0 - bark));
    albedo = lerp(albedo, _SpineColor.rgb, spines);

    // Sand and dust thrown up by the wind settle on the lowest part and fill the grooves first.
    half ragged = FloraSmoothNoise(float2(input.skinUv.x, input.detail.z * CACTUS_DUST_NOISE_PER_METER) + input.stem.z * CACTUS_SCAR_SALT);
    half reach = _DustHeight * (1.0 + (ragged - CACTUS_GRAIN_MEAN) * CACTUS_DUST_RAGGED) * (1.0 + groove);
    half dust = (1.0 - smoothstep(0.0, reach, input.detail.z)) * _DustStrength;
    dust = max(dust, 1.0 - smoothstep(0.0, CACTUS_SAND_HEIGHT, input.detail.z));
    spines *= 1.0 - dust;
    return lerp(albedo, _DustColor.rgb, dust);
}

// Stem and ground hide each other's light near the foot.
half ContactShade(Varyings input)
{
    return lerp(1.0 - _ContactShade, 1.0, smoothstep(0.0, CACTUS_CONTACT_HEIGHT, input.detail.z));
}

float3 SkinNormal(Varyings input)
{
    float3 surface = normalize(lerp(input.normalWS, input.tubeWS, input.detail.y));
    float3 bitangent = input.tangentWS.w * cross(surface, input.tangentWS.xyz);
    half2 packed = SAMPLE_TEXTURE2D(_SkinNormal, sampler_SkinNormal, input.skinUv).rg * 2.0 - 1.0;
    half relief = _ReliefStrength * (1.0 - input.detail.y) * (1.0 - input.stem.y);
    half3 normalTS = normalize(half3(packed * relief, 1.0));
    return normalize(TransformTangentToWorld(normalTS, half3x3(input.tangentWS.xyz, bitangent, surface)));
}

half4 LitFragment(Varyings input) : SV_Target
{
    CactusCrossFade(input.positionCS);
    half4 skin = SAMPLE_TEXTURE2D(_SkinMap, sampler_SkinMap, input.skinUv);
    half spines;

    FloraFoliageSurface surface;
    surface.albedo = SkinAlbedo(input, skin, spines);
    surface.normalWS = SkinNormal(input);
    surface.positionWS = input.positionWS;
    surface.positionCS = input.positionCS;
    // Deep grooves see less of the sky.
    surface.skyOpen = lerp(1.0, _GrooveShade, SeenGroove(input)) * ContactShade(input);
    surface.fade = input.detail.y;
    // A waxy skin shines a little; bark and spines do not.
    surface.gloss = (1.0 - input.stem.y) * (1.0 - spines);
    surface.translucency = 0;

    FloraFoliageSettings settings;
    settings.wrap = _Wrap;
    settings.shadowSoftness = _ShadowSoftness;
    settings.farSelfShadow = _FarSelfShadow;
    settings.specularPower = _SpecularPower;
    settings.specularStrength = _SpecularStrength;
    FloraFoliageLight light = FloraLightFoliage(surface, settings);

    // Spines along the outline catch the sun from behind and glow.
    half3 viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
    // URP keeps the main light's direction here; the light itself comes from the shared module above.
    half against = pow(saturate(dot(viewDirectionWS, -_MainLightPosition.xyz)), CACTUS_GLOW_POWER);
    half rim = CACTUS_RIM_BASE + pow(1.0 - saturate(dot(normalize(input.normalWS), viewDirectionWS)), CACTUS_RIM_POWER);
    half3 glow = _SpineColor.rgb * light.sunColor * (spines * against * rim * _SpineGlow * light.sunShadow);

    return half4(MixFog(light.color + glow, input.fogFactor), 1);
}

#endif
