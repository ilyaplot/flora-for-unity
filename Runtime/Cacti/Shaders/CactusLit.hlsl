#ifndef FLORA_CACTUS_LIT_INCLUDED
#define FLORA_CACTUS_LIT_INCLUDED

// Lit the way Flora grass is lit, so cacti sit in the same scene: soft wrapped sun, soft shadows, sky light and a
// small dull highlight of a waxy skin; no sky reflection. Against the sun the spines light up into a pale halo.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

#define CACTUS_TINT_SALT 0.37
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

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    half4 color : COLOR;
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
    // x - this cactus's tint, y - detail fade, 0 near, 1 far; zw - bark place, metres around and up.
    half4 detail : TEXCOORD5;
    half fogFactor : TEXCOORD6;
};

Varyings LitVertex(Attributes input)
{
    Varyings output = (Varyings)0;
    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    float3 foot = CactusFoot();
    output.positionCS = TransformWorldToHClip(positionWS);
    output.positionWS = positionWS;
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    output.tangentWS = float4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w * GetOddNegativeScale());
    output.skinUv = float2(input.uv.x, input.uv.y / (_AreoleSpacing * _AreolesPerTile));
    output.stem = input.color;
    float distance = length(GetCameraPositionWS() - positionWS);
    output.detail = half4(FloraHash21(foot.xz + CACTUS_TINT_SALT), smoothstep(_DetailFadeStart, _DetailFadeEnd, distance),
                          0, 0);
    output.fogFactor = ComputeFogFactor(output.positionCS.z);
    return output;
}

half3 SkinAlbedo(Varyings input, half4 skin, out half spines)
{
    half groove = input.stem.x;
    half bark = input.stem.y;
    half3 albedo = lerp(_BaseColor.rgb, _TopColor.rgb, smoothstep(1.0 - _TopShare, 1.0, input.stem.w));
    albedo *= 1.0 + (input.detail.x * 2.0 - 1.0) * _TintVariation;
    albedo *= 1.0 + (skin.b - CACTUS_GRAIN_MEAN) * _GrainStrength;
    albedo *= lerp(1.0, _GrooveShade, groove);

    // Old bark: grey-brown, cracked in up-and-down strips.
    float2 barkPlace = float2(input.skinUv.x, input.positionWS.y * CACTUS_CRACK_STRETCH * _BarkCracksPerMeter);
    half crack = smoothstep(CACTUS_CRACK_LOW, CACTUS_CRACK_HIGH, FloraSmoothNoise(barkPlace + input.stem.z * _BarkCracksPerMeter));
    half3 barkColour = lerp(_BarkColor.rgb, _BarkCrackColor.rgb, crack);
    albedo = lerp(albedo, barkColour, bark);

    spines = skin.r * _Spines * lerp(1.0, CACTUS_BARK_SPINES, bark);
    albedo = lerp(albedo, _FeltColor.rgb, skin.g * _Spines * (1.0 - bark));
    albedo = lerp(albedo, _SpineColor.rgb, spines);
    return albedo;
}

half3 SkinNormal(Varyings input)
{
    float3 surface = normalize(input.normalWS);
    float3 bitangent = input.tangentWS.w * cross(surface, input.tangentWS.xyz);
    half2 packed = SAMPLE_TEXTURE2D(_SkinNormal, sampler_SkinNormal, input.skinUv).rg * 2.0 - 1.0;
    half relief = _ReliefStrength * (1.0 - input.detail.y) * (1.0 - input.stem.y);
    half3 normalTS = normalize(half3(packed * relief, 1.0));
    return normalize(TransformTangentToWorld(normalTS, half3x3(input.tangentWS.xyz, bitangent, surface)));
}

half4 LitFragment(Varyings input) : SV_Target
{
    half4 skin = SAMPLE_TEXTURE2D(_SkinMap, sampler_SkinMap, input.skinUv);
    half spines;
    half3 albedo = SkinAlbedo(input, skin, spines);
    half3 normalWS = SkinNormal(input);
    half3 viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

    half directOcclusion = 1.0;
    half indirectOcclusion = 1.0;
    #if defined(_SCREEN_SPACE_OCCLUSION)
        AmbientOcclusionFactor screenOcclusion = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(input.positionCS));
        directOcclusion = screenOcclusion.directAmbientOcclusion;
        indirectOcclusion = screenOcclusion.indirectAmbientOcclusion;
    #endif
    // Deep grooves see less of the sky.
    indirectOcclusion *= lerp(1.0, _GrooveShade, input.stem.x);

    Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
    half shadow = lerp(sun.shadowAttenuation, 1.0, _ShadowSoftness);
    half wrapped = saturate((dot(normalWS, sun.direction) + _Wrap) / (1.0 + _Wrap));
    half3 direct = albedo * sun.color * (wrapped * shadow * directOcclusion);

    half3 halfDirection = normalize(sun.direction + viewDirectionWS);
    half dull = (1.0 - input.stem.y) * (1.0 - spines);
    half highlight = pow(saturate(dot(normalWS, halfDirection)), _SpecularPower) * _SpecularStrength * dull;
    half3 specular = sun.color * (highlight * sun.shadowAttenuation);

    // Spines along the outline catch the sun from behind and glow.
    half against = pow(saturate(dot(viewDirectionWS, -sun.direction)), CACTUS_GLOW_POWER);
    half rim = CACTUS_RIM_BASE + pow(1.0 - saturate(dot(normalize(input.normalWS), viewDirectionWS)), CACTUS_RIM_POWER);
    half3 glow = _SpineColor.rgb * sun.color * (spines * against * rim * _SpineGlow * sun.shadowAttenuation);

    half3 ambient = SampleSH(normalWS) * albedo * indirectOcclusion;
    half3 color = direct + specular + glow + ambient;
    color = MixFog(color, input.fogFactor);
    return half4(color, 1);
}

#endif
