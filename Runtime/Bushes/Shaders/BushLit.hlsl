#ifndef FLORA_BUSH_LIT_INCLUDED
#define FLORA_BUSH_LIT_INCLUDED

// Lit the way Flora grass is lit, so tufts and grass sit in one scene: soft wrapped sun, soft shadows, sky light,
// a small sun highlight and light through the leaf; no sky reflection, which turns a leaf into plastic.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "BushStripes.hlsl"

#define BUSH_TIP_START 0.2
#define BUSH_MIDRIB_FADE_TO_TIP 0.7
#define BUSH_VEIN_EDGE_START 0.06
#define BUSH_VEIN_EDGE_FULL 0.18
#define BUSH_VEIN_WIDTH 0.35
#define BUSH_TUFT_CENTRE_SHARE 0.35
#define BUSH_TRANSLUCENCY_POWER 3.0
#define BUSH_TRANSLUCENCY_SPREAD 0.5
// The leaf texture is grey around this value; the colour comes from the material.
#define BUSH_DETAIL_MEAN 0.8
#define BUSH_GRAIN_CONTRAST 4.0
// Leaf bases deep in the rosette are in shade up to this share of the leaf.
#define BUSH_BASE_SHADE_END 0.45
// Average base shade over a leaf, for far tufts.
#define BUSH_AVERAGE_SHADE_SHARE 0.25
// Patch noise ranges taken from the grass, so both darken and dry in the same places.
#define BUSH_PATCH_SHADE_LOW 0.25
#define BUSH_PATCH_SHADE_HIGH 0.5
#define BUSH_PATCH_DRY_LOW 0.5
#define BUSH_PATCH_DRY_HIGH 0.75
// In a poor place more leaves have brown tips.
#define BUSH_PLACE_RUST 0.15
#define BUSH_GLOSS_SALT 13.7
// Share of sunlight a tuft keeps on average after its leaves shade each other. Far tufts cast no shadow on
// themselves (their leaves are too small for the shadow map), so they take this average instead.
#define BUSH_FAR_SELF_SHADOW 0.6
// The stalk's colour turns into the blade's over this share of the blade's length below it.
#define BUSH_STALK_BLEND 0.05
// The pearly sheen shows in the highlight and where the leaf turns edge on, sharper with a higher power.
#define BUSH_PEARL_RIM_POWER 3.0

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 leafUv : TEXCOORD0;
    float2 bendUv : TEXCOORD1;
    half4 color : COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float2 leafUv : TEXCOORD2;
    // x - leaf random, y - open to the sky, z - leaf age, w - tuft tint
    half4 leaf : TEXCOORD3;
    float3 tuftCentreWS : TEXCOORD4;
    half fogFactor : TEXCOORD5;
    float4 tangentWS : TEXCOORD6;
    // x - 0 at the leaf base, 1 at its tip (leafUv repeats the texture along the leaf and cannot say that);
    // y - detail fade, 0 near, 1 far; z - colour patch noise; w - place, -1 poor, 1 lush.
    half4 detail : TEXCOORD7;
    // x - across the leaf; y - along the blade, 0 at its base, 1 at its tip, below 0 on the stalk.
    float2 bladeUv : TEXCOORD8;
    // 1 on a flower spike, 0 on a leaf.
    half spike : TEXCOORD9;
};

Varyings LitVertex(Attributes input)
{
    Varyings output = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    BushInstance tuft = CurrentBush();

    float3 normalOS = input.normalOS;
    float3 positionOS = VaryLeaf(input.positionOS.xyz, normalOS, input.bendUv.y, tuft);
    float3 positionWS = TransformObjectToWorld(positionOS);
    float3 normalWS = TransformObjectToWorldNormal(normalOS);
    positionWS = BendLeaf(positionOS, positionWS, normalWS, input.bendUv.x, input.bendUv.y, 1.0 - input.color.a, tuft);

    output.positionCS = TransformWorldToHClip(positionWS);
    output.positionWS = positionWS;
    output.normalWS = normalWS;
    output.tangentWS = float4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w * GetOddNegativeScale());
    output.leafUv = TRANSFORM_TEX(input.leafUv, _BaseMap);
    output.bladeUv = input.leafUv;
    output.spike = 1.0 - input.color.a;
    output.leaf = half4(input.color.r, input.color.g, input.color.b, tuft.tint);
    output.tuftCentreWS = tuft.position + float3(0, _TuftHeight * tuft.scale * tuft.heightScale * BUSH_TUFT_CENTRE_SHARE, 0);
    output.detail = half4(input.bendUv.x, BushDetailFade(tuft.position),
                          FloraPatchNoise(tuft.position.xz, _PatchFrequency), BushPlace(tuft.position));
    output.fogFactor = ComputeFogFactor(output.positionCS.z);
    return output;
}

// 1 on the bare stalk below the blade, 0 on the blade; along - along the blade, below 0 on the stalk.
half OnStalk(float along)
{
    return 1.0 - smoothstep(-BUSH_STALK_BLEND, 0.0, along);
}

// Leaf colour; rust - how brown the old tip is here, grain - the texture's own light and dark, 0..1.
half3 LeafAlbedo(Varyings input, bool frontFace, out half rust, out half grain)
{
    float across = abs(input.bladeUv.x - 0.5) * 2.0;
    half stalk = OnStalk(input.bladeUv.y);
    float along = saturate(input.bladeUv.y);
    half fade = input.detail.y;
    half3 texel = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.leafUv).rgb;
    grain = saturate((Luminance(texel) - BUSH_DETAIL_MEAN) * BUSH_GRAIN_CONTRAST + 0.5);
    half3 detail = lerp(texel, BUSH_DETAIL_MEAN, fade);
    half3 albedo = detail;

    albedo *= lerp(_BaseColor.rgb, _TipColor.rgb, smoothstep(BUSH_TIP_START, 1.0, along));
    albedo *= 1.0 + (input.leaf.w * 2.0 - 1.0) * _TintVariation;
    albedo *= 1.0 + (input.leaf.x * 2.0 - 1.0) * _LeafLightness * (1.0 - fade);

    float midrib = (1.0 - smoothstep(_MidribWidth * 0.5, _MidribWidth, across)) * (1.0 - along * BUSH_MIDRIB_FADE_TO_TIP);
    albedo = lerp(albedo, _MidribColor.rgb, midrib * _MidribStrength * (1.0 - fade));

    // Fine side veins run from the midrib to the edge, slanting towards the tip.
    float veinLine = frac(along * _VeinDensity - across * _VeinSlant);
    float vein = saturate(1.0 - abs(veinLine - 0.5) * 2.0 / BUSH_VEIN_WIDTH);
    albedo *= 1.0 - vein * _VeinStrength * smoothstep(BUSH_VEIN_EDGE_START, BUSH_VEIN_EDGE_FULL, across) * (1.0 - fade);

    // Pale lines in bunches, pink on young leaves and white on old ones.
    half stripes = LeafStripes(across, along, input.leaf.x, fade) * _Stripes;
    albedo = lerp(albedo, StripeColour(input.leaf.z) * detail / BUSH_DETAIL_MEAN, stripes);

    // Some grass blades are old and grey all along; far away, where single blades are smaller than a pixel, every
    // blade takes the average, so the tuft does not flicker.
    half dead = lerp(input.leaf.x < _DeadShare ? 1.0 : 0.0, _DeadShare, fade) * (1.0 - input.spike);
    albedo = lerp(albedo, _DeadColor.rgb * detail / BUSH_DETAIL_MEAN, dead);

    // The bare stalk has its own colour; the blade's underside may have one too. A flower spike has its own.
    albedo = lerp(albedo, _SpikeColor.rgb * detail / BUSH_DETAIL_MEAN, input.spike * (1.0 - stalk));
    albedo = lerp(albedo, _StalkColor.rgb * detail / BUSH_DETAIL_MEAN, stalk);
    if (!frontFace) albedo = lerp(albedo, _UndersideColor.rgb * detail / BUSH_DETAIL_MEAN, _Underside * (1.0 - stalk));

    // The grass's colour patches: darker on one side of the noise, dry on the other.
    half patch = input.detail.z;
    albedo *= lerp(_PatchShade, 1.0, smoothstep(BUSH_PATCH_SHADE_LOW, BUSH_PATCH_SHADE_HIGH, patch));
    albedo = lerp(albedo, _DryColor.rgb, smoothstep(BUSH_PATCH_DRY_LOW, BUSH_PATCH_DRY_HIGH, patch) * _PatchDry);

    // Old outer leaves brown from the tip, more of them where the place is poor.
    half rustAmount = saturate(_RustAmount + saturate(-input.detail.w) * BUSH_PLACE_RUST);
    rust = smoothstep(1.0 - rustAmount, 1.0, along) * input.leaf.z * step(input.leaf.x, rustAmount + input.leaf.z * 0.5);
    albedo = lerp(albedo, _RustColor.rgb, rust);

    if (!frontFace) albedo *= _BackColor.rgb;
    return albedo;
}

half3 LeafNormal(Varyings input, bool frontFace, half fade)
{
    // Relief of the veins; seen from behind a thin leaf shows the same relief turned inside out.
    float3 faceNormal = normalize(input.normalWS);
    float3 bitangent = input.tangentWS.w * cross(faceNormal, input.tangentWS.xyz);
    half relief = _BumpScale * (1.0 - fade) * (1.0 - OnStalk(input.bladeUv.y));
    half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.leafUv), relief);
    float3 normalWS = normalize(TransformTangentToWorld(normalTS, half3x3(input.tangentWS.xyz, bitangent, faceNormal)));
    normalWS *= frontFace ? 1.0 : -1.0;
    // Far away a tuft is shaded as one round shape: single leaves there are smaller than a pixel and would flicker.
    float3 roundNormal = normalize(input.positionWS - input.tuftCentreWS);
    return normalize(lerp(normalWS, roundNormal, lerp(_NormalSoftening, 1.0, fade)));
}

half4 LitFragment(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
{
    bool frontFace = IS_FRONT_VFACE(face, true, false);
    half fade = input.detail.y;
    half rust;
    half grain;
    half3 albedo = LeafAlbedo(input, frontFace, rust, grain);
    half3 normalWS = LeafNormal(input, frontFace, fade);
    half3 viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

    // Leaf bases deep in the rosette are dark; a far tuft takes the average.
    half baseShade = lerp(_BaseShade, 1.0, smoothstep(0.0, BUSH_BASE_SHADE_END, input.detail.x));
    baseShade = lerp(baseShade, lerp(_BaseShade, 1.0, 1.0 - BUSH_AVERAGE_SHADE_SHARE), fade);
    half skyOpen = input.leaf.y;
    half directOcclusion = 1.0;
    half indirectOcclusion = skyOpen;
    #if defined(_SCREEN_SPACE_OCCLUSION)
        AmbientOcclusionFactor screenOcclusion = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(input.positionCS));
        directOcclusion = screenOcclusion.directAmbientOcclusion;
        indirectOcclusion *= screenOcclusion.indirectAmbientOcclusion;
    #endif

    Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
    half shadow = lerp(sun.shadowAttenuation, 1.0, _ShadowSoftness) * lerp(1.0, BUSH_FAR_SELF_SHADOW, fade);
    half wrapped = saturate((dot(normalWS, sun.direction) + _Wrap) / (1.0 + _Wrap));
    half3 direct = albedo * sun.color * (wrapped * shadow * directOcclusion);

    half through = pow(saturate(dot(viewDirectionWS, -sun.direction)), BUSH_TRANSLUCENCY_POWER)
                   * saturate(dot(-normalWS, sun.direction) + BUSH_TRANSLUCENCY_SPREAD);
    half3 translucent = albedo * _TranslucencyColor.rgb * sun.color
                        * (sun.shadowAttenuation * through * _Translucency * skyOpen * (1.0 - fade));

    // A waxy leaf shines in small, uneven spots: gloss changes from leaf to leaf and along the texture's grain.
    half leafGloss = lerp(1.0 - _GlossVariation, 1.0, frac(input.leaf.x * BUSH_GLOSS_SALT));
    half gloss = leafGloss * lerp(1.0 - _GlossVariation, 1.0, grain) * (1.0 - rust) * (1.0 - fade);
    half3 halfDirection = normalize(sun.direction + viewDirectionWS);
    half highlight = pow(saturate(dot(normalWS, halfDirection)), _SpecularPower) * _SpecularStrength * gloss;
    half3 specular = sun.color * (highlight * sun.shadowAttenuation);

    half3 skyLight = SampleSH(normalWS) * indirectOcclusion;
    half3 ambient = skyLight * albedo;

    // A faint mother-of-pearl sheen on the blade's upper face: blue in its highlight, violet where it turns edge on.
    half edgeOn = 1.0 - saturate(dot(normalWS, viewDirectionWS));
    half sheen = _Pearl * gloss * (1.0 - OnStalk(input.bladeUv.y)) * (frontFace ? 1.0 : 0.0);
    half3 pearlColour = lerp(_PearlColor.rgb, _PearlEdgeColor.rgb, edgeOn);
    half3 pearl = pearlColour * sheen * (pow(edgeOn, BUSH_PEARL_RIM_POWER)
                                         * Luminance(skyLight + sun.color * (wrapped * shadow))
                                         + highlight * Luminance(sun.color) * sun.shadowAttenuation);

    half3 color = (direct + translucent + specular + ambient + pearl) * baseShade;
    color = MixFog(color, input.fogFactor);
    return half4(color, 1);
}

#endif
