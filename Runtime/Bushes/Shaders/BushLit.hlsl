#ifndef FLORA_BUSH_LIT_INCLUDED
#define FLORA_BUSH_LIT_INCLUDED

// The leaf's own colour, relief and sheen; the light is the one every Flora plant shares.

#include "Packages/com.ilyaplot.flora/Runtime/Common/Shaders/FloraFoliageLighting.hlsl"
#include "BushStripes.hlsl"

#define BUSH_TIP_START 0.2
#define BUSH_MIDRIB_FADE_TO_TIP 0.7
#define BUSH_VEIN_EDGE_START 0.06
#define BUSH_VEIN_EDGE_FULL 0.18
#define BUSH_VEIN_WIDTH 0.35
#define BUSH_TUFT_CENTRE_SHARE 0.35
// The leaf texture is grey around this value; the colour comes from the material.
#define BUSH_DETAIL_MEAN 0.8
#define BUSH_GRAIN_CONTRAST 4.0
// Leaf bases deep in the rosette are in shade up to this share of the leaf.
#define BUSH_BASE_SHADE_END 0.45
// Average base shade over a leaf, for far tufts.
#define BUSH_AVERAGE_SHADE_SHARE 0.25
// In a poor place more leaves have brown tips.
#define BUSH_PLACE_RUST 0.15
#define BUSH_GLOSS_SALT 13.7
// Share of sunlight a far tuft keeps on average after its leaves shade each other.
#define BUSH_FAR_SELF_SHADOW 0.6
// The stalk's colour turns into the blade's over this share of the blade's length below it.
#define BUSH_STALK_BLEND 0.05
// The pearly sheen shows in the highlight and where the leaf turns edge on, sharper with a higher power.
#define BUSH_PEARL_RIM_POWER 3.0
// Imprints: where along the leaf the pressed neighbour's tip lay, how wide its outline line is, how far in a second
// outline runs, how faint it is, and the scallops its teeth left.
#define BUSH_IMPRINT_TIP_LOW 0.55
#define BUSH_IMPRINT_TIP_HIGH 0.9
#define BUSH_IMPRINT_REACH 0.8
#define BUSH_IMPRINT_LINE 0.07
#define BUSH_IMPRINT_INNER 0.6
#define BUSH_IMPRINT_INNER_SHARE 0.5
#define BUSH_IMPRINT_TEETH 14.0
#define BUSH_IMPRINT_SCALLOP 0.05
#define BUSH_IMPRINT_SHAPE_POWER 0.7

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 leafUv : TEXCOORD0;
    float2 bendUv : TEXCOORD1;
    float4 lod : TEXCOORD2;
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
    // x - 1 on a tooth or a spine; y - 1 on a dead leaf lying on the ground; z - metres above the tuft's ground;
    // w - 1 on a flower spike.
    float4 part : TEXCOORD9;
};

Varyings LitVertex(Attributes input)
{
    Varyings output = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    FloraInstance tuft = FloraCurrentInstance();

    float3 normalOS = input.normalOS;
    float3 thinnedOS = input.positionOS.xyz;
    float kept = ThinLeaf(thinnedOS, input.lod, tuft);
    float3 positionOS = VaryLeaf(thinnedOS, normalOS, input.bendUv.y, tuft);
    float3 positionWS = TransformObjectToWorld(positionOS);
    float3 normalWS = TransformObjectToWorldNormal(normalOS);
    positionWS = BendLeaf(positionOS, positionWS, normalWS, input.bendUv.x, input.bendUv.y, BushIsSpike(input.color.a), tuft);
    positionWS = lerp(tuft.position, positionWS, kept);

    output.positionCS = TransformWorldToHClip(positionWS);
    output.positionWS = positionWS;
    output.normalWS = normalWS;
    output.tangentWS = float4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w * GetOddNegativeScale());
    output.leafUv = TRANSFORM_TEX(input.leafUv, _BaseMap);
    output.bladeUv = input.leafUv;
    output.leaf = half4(input.color.r, input.color.g, input.color.b, tuft.tint);
    output.tuftCentreWS = tuft.position + float3(0, _TuftHeight * tuft.scale * tuft.heightScale * BUSH_TUFT_CENTRE_SHARE, 0);
    output.detail = half4(input.bendUv.x, BushDetailFade(tuft.position),
                          FloraPatchNoise(tuft.position.xz, _PatchFrequency), BushPlace(tuft.position));
    output.part = float4(BushIsPart(input.color.a, BUSH_PART_THORN), BushIsPart(input.color.a, BUSH_PART_DEAD),
                         positionWS.y - tuft.position.y, BushIsSpike(input.color.a));
    output.fogFactor = ComputeFogFactor(output.positionCS.z);
    return output;
}

// 1 on the bare stalk below the blade, 0 on the blade; along - along the blade, below 0 on the stalk.
half OnStalk(float along)
{
    return 1.0 - smoothstep(-BUSH_STALK_BLEND, 0.0, along);
}

// Leaf colour; rust - how brown the old tip is here, grain - the texture's own light and dark, 0..1.
// A rosette leaf grows pressed against its neighbours in the bud, and their toothed outlines stay on it as pale
// lines narrowing to where the neighbour's tip lay. 0 with no imprints.
half LeafImprint(float across, float along, half random)
{
    float tipAlong = lerp(BUSH_IMPRINT_TIP_LOW, BUSH_IMPRINT_TIP_HIGH, random);
    float outline = pow(saturate((tipAlong - along) / tipAlong), BUSH_IMPRINT_SHAPE_POWER) * BUSH_IMPRINT_REACH;
    outline += BUSH_IMPRINT_SCALLOP * abs(sin(along * BUSH_IMPRINT_TEETH * PI)) * step(along, tipAlong);
    half outer = 1.0 - smoothstep(0.0, BUSH_IMPRINT_LINE, abs(across - outline));
    half inner = 1.0 - smoothstep(0.0, BUSH_IMPRINT_LINE, abs(across - outline * BUSH_IMPRINT_INNER));
    return saturate(outer + inner * BUSH_IMPRINT_INNER_SHARE) * step(along, tipAlong);
}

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

    if (frontFace) albedo = lerp(albedo, _ImprintColor.rgb * detail / BUSH_DETAIL_MEAN, LeafImprint(across, along, input.leaf.w) * _Imprint * (1.0 - fade));

    // Some grass blades are old and grey all along; far away, where single blades are smaller than a pixel, every
    // blade takes the average, so the tuft does not flicker. Dead leaves lying on the ground are coloured below.
    half old = lerp(input.leaf.x < _DeadShare ? 1.0 : 0.0, _DeadShare, fade) * (1.0 - input.part.w);
    albedo = lerp(albedo, _DeadLeafColor.rgb * detail / BUSH_DETAIL_MEAN, old);

    // The bare stalk has its own colour; the blade's underside may have one too. A flower spike has its own.
    albedo = lerp(albedo, _SpikeColor.rgb * detail / BUSH_DETAIL_MEAN, input.part.w * (1.0 - stalk));
    albedo = lerp(albedo, _StalkColor.rgb * detail / BUSH_DETAIL_MEAN, stalk);
    if (!frontFace) albedo = lerp(albedo, _UndersideColor.rgb * detail / BUSH_DETAIL_MEAN, _Underside * (1.0 - stalk));

    albedo = FloraPatchTint(albedo, input.detail.z, _PatchShade, _DryColor.rgb, _PatchDry);

    // Old outer leaves brown from the tip, more of them where the place is poor.
    half rustAmount = saturate(_RustAmount + saturate(-input.detail.w) * BUSH_PLACE_RUST);
    rust = smoothstep(1.0 - rustAmount, 1.0, along) * input.leaf.z * step(input.leaf.x, rustAmount + input.leaf.z * 0.5);
    albedo = lerp(albedo, _RustColor.rgb, rust);
    // Dead leaves on the ground are dry through, with the leaf texture's grain left on them.
    albedo = lerp(albedo, _DeadLeafColor.rgb * detail / BUSH_DETAIL_MEAN, input.part.y);
    rust = max(rust, input.part.y);
    albedo = FloraGroundDust(albedo, input.part.z, _DustColor.rgb, _DustHeight, _Dust);

    if (!frontFace) albedo *= _BackColor.rgb;
    // Teeth and the tip spine are hard and dark, whatever the leaf around them.
    return lerp(albedo, _ThornColor.rgb, input.part.x);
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
    // A waxy leaf shines in small, uneven spots: gloss changes from leaf to leaf and along the texture's grain.
    half leafGloss = lerp(1.0 - _GlossVariation, 1.0, frac(input.leaf.x * BUSH_GLOSS_SALT));
    half gloss = leafGloss * lerp(1.0 - _GlossVariation, 1.0, grain) * (1.0 - rust) * (1.0 - fade);

    FloraFoliageSurface surface;
    surface.albedo = albedo;
    surface.normalWS = normalWS;
    surface.positionWS = input.positionWS;
    surface.positionCS = input.positionCS;
    surface.skyOpen = input.leaf.y;
    surface.fade = fade;
    surface.gloss = gloss;
    surface.translucency = _TranslucencyColor.rgb * _Translucency;
    FloraFoliageSettings settings;
    settings.wrap = _Wrap;
    settings.shadowSoftness = _ShadowSoftness;
    settings.farSelfShadow = BUSH_FAR_SELF_SHADOW;
    settings.specularPower = _SpecularPower;
    settings.specularStrength = _SpecularStrength;
    FloraFoliageLight light = FloraLightFoliage(surface, settings);

    // A faint mother-of-pearl sheen on the blade's upper face: blue in its highlight, violet where it turns edge on.
    half edgeOn = 1.0 - saturate(dot(normalWS, viewDirectionWS));
    half sheen = _Pearl * gloss * (1.0 - OnStalk(input.bladeUv.y)) * (frontFace ? 1.0 : 0.0);
    half3 pearlColour = lerp(_PearlColor.rgb, _PearlEdgeColor.rgb, edgeOn);
    half3 pearl = pearlColour * sheen * (pow(edgeOn, BUSH_PEARL_RIM_POWER)
                                         * Luminance(light.skyLight + light.sunColor * (light.wrapped * light.shadow))
                                         + light.highlight * Luminance(light.sunColor) * light.sunShadow);

    half3 bounce = FloraGroundBounce(albedo, normalWS, light, _GroundBounceColor.rgb * _GroundBounce);
    half3 color = (light.color + pearl + bounce) * baseShade;
    color = MixFog(color, input.fogFactor);
    return half4(color, 1);
}

#endif
