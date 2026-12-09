#ifndef FLORA_BUSH_COMMON_INCLUDED
#define FLORA_BUSH_COMMON_INCLUDED

// Shared by every pass of the bush shader: where the tuft stands, how wind and pushes bend its leaves.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.ilyaplot.flora/Runtime/Wind/Shaders/FloraWind.hlsl"
#include "Packages/com.ilyaplot.flora/Runtime/Common/Shaders/FloraNoise.hlsl"
#include "Packages/com.ilyaplot.flora/Runtime/Common/Shaders/FloraDetailFade.hlsl"
#include "Packages/com.ilyaplot.flora/Runtime/Common/Shaders/FloraLod.hlsl"
#include "Packages/com.ilyaplot.flora/Runtime/Common/Shaders/FloraInstancing.hlsl"

TEXTURE2D(_BaseMap);
SAMPLER(sampler_BaseMap);
TEXTURE2D(_BumpMap);
SAMPLER(sampler_BumpMap);

CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor;
    half4 _TipColor;
    half4 _BackColor;
    half4 _MidribColor;
    half4 _RustColor;
    half4 _DryColor;
    half4 _TranslucencyColor;
    half4 _StalkColor;
    half4 _UndersideColor;
    half4 _StripeColor;
    half4 _StripeYoungColor;
    half4 _PearlColor;
    half4 _PearlEdgeColor;
    half4 _SpikeColor;
    half _DeadShare;
    float _SpikeSway;
    float _LeafCount;
    float _LodFullDetailEnd;
    float _LodLeastDetailStart;
    float _LodLeastShare;
    half4 _ThornColor;
    half4 _DeadLeafColor;
    half4 _ImprintColor;
    half _Imprint;
    half4 _GroundBounceColor;
    half4 _DustColor;
    half _GroundBounce;
    half _Dust;
    float _DustHeight;
    half _Underside;
    half _Stripes;
    half _StripeWidth;
    half _StripeReach;
    half _PaleLeaves;
    half _Pearl;
    float _StripeBunches;
    float _StripeSlant;
    half _TintVariation;
    half _LeafLightness;
    half _BaseShade;
    half _MidribWidth;
    half _MidribStrength;
    half _VeinDensity;
    half _VeinSlant;
    half _VeinStrength;
    half _RustAmount;
    half _SpecularStrength;
    half _SpecularPower;
    half _GlossVariation;
    half _Wrap;
    half _ShadowSoftness;
    half _Translucency;
    half _NormalSoftening;
    half _BumpScale;
    float _PatchFrequency;
    float _PatchDry;
    float _PatchShade;
    float _DetailFadeStart;
    float _DetailFadeEnd;
    float _LeafVariation;
    float _PlaceVariation;
    float _PlaceFrequency;
    float _TuftHeight;
    float _TuftLean;
    float _TuftLobes;
    float _TuftFlatTop;
    float _LodgedShare;
    float _WindLean;
    float _SwayAmount;
    float _SwaySpeed;
    float _FlutterAmount;
    float _FlutterSpeed;
    float _PushResponse;
    float _PushFlutter;
CBUFFER_END

#define BUSH_TWO_PI 6.28318530718
#define BUSH_SWAY_CALM_SHARE 0.4
#define BUSH_FLUTTER_CALM_SHARE 0.3
#define BUSH_FLUTTER_LEAF_PHASE 37.0
#define BUSH_FLUTTER_ALONG_PHASE 4.0
// Each leaf of each tuft: turn about the tuft's axis (radians), length and lean, at full Leaf Variation.
#define BUSH_LEAF_TURN 0.6
#define BUSH_LEAF_LENGTH 0.45
#define BUSH_LEAF_LEAN 0.5
// A leaf that leans out also drops, so its length stays about the same.
#define BUSH_LEAN_DROP_SHARE 0.6
#define BUSH_LEAF_SEED_SCALE 97.31
#define BUSH_TUFT_SEED_SCALE 13.17
#define BUSH_TURN_SALT 1.0
#define BUSH_LENGTH_SALT 2.0
#define BUSH_LEAN_SALT 3.0
// Each tuft's own shape (ShapeTuft): seeded by where it grows, so no two tufts side by side are alike.
#define BUSH_TUFT_PLACE_SCALE 0.731
#define BUSH_TUFT_LEAN_DIRECTION_SALT 11.0
#define BUSH_TUFT_LEAN_AMOUNT_SALT 12.0
#define BUSH_TUFT_LOBE_COUNT_SALT 13.0
#define BUSH_TUFT_LOBE_PHASE_SALT 14.0
#define BUSH_TUFT_FLAT_SALT 15.0
#define BUSH_LODGED_SALT 16.0
// A tuft leans at least this share of the most it may.
#define BUSH_TUFT_LEAST_LEAN 0.3
// A leaning tuft is lower by this share of its lean.
#define BUSH_TUFT_LEAN_DROP 0.35
// One to three lobes around the tuft, higher and wider than the hollows between them.
#define BUSH_TUFT_MOST_LOBES 3.0
#define BUSH_TUFT_LOBE_HEIGHT 0.35
#define BUSH_TUFT_LOBE_REACH 0.22
// A flat top starts this far down the tuft's height at most, and keeps this share of what rises above it.
#define BUSH_TUFT_FLAT_DEPTH 0.4
#define BUSH_TUFT_FLAT_KEEP 0.35
// A lodged leaf lies low, no further out than the others.
#define BUSH_LODGED_HEIGHT 0.55
// Places: the noise sits mostly between these values; they are stretched to -1..1.
#define BUSH_PLACE_LOW 0.25
#define BUSH_PLACE_HIGH 0.75
#define BUSH_PLACE_OFFSET float2(41.7, -17.3)
// In a lush place tufts are taller and stand straighter; in a poor one they are lower and spread.
#define BUSH_PLACE_HEIGHT 0.3
#define BUSH_PLACE_LEAN 0.25
// A push is read once per leaf, this share of the tuft's height out from its centre along the leaf.
#define BUSH_PUSH_ANCHOR_SHARE 0.5

// -1 where tufts grow poor (low, spread, more old leaves), 1 where they grow lush, at full Place Variation.
float BushPlace(float3 tuftPosition)
{
    float noise = FloraPatchNoise(tuftPosition.xz + BUSH_PLACE_OFFSET, _PlaceFrequency);
    return (smoothstep(BUSH_PLACE_LOW, BUSH_PLACE_HIGH, noise) * 2.0 - 1.0) * _PlaceVariation;
}

// 0 near the camera, 1 where a tuft is drawn as one even shape without the detail of single leaves.
float BushDetailFade(float3 tuftPosition)
{
    return FloraDetailFade(tuftPosition, _DetailFadeStart, _DetailFadeEnd);
}

// Called by UNITY_SETUP_INSTANCE_ID: places this copy of the mesh on its tuft and shrinks far tufts away.
void setup()
{
    #if defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
        FloraInstance tuft = FloraCurrentInstance();
        float scale = FloraShrunkScale(tuft);
        float height = scale * tuft.heightScale * (1.0 + BushPlace(tuft.position) * BUSH_PLACE_HEIGHT);
        FloraPlaceInstance(tuft, scale, height);
    #endif
}

// Every tuft is built from a few meshes; this makes each of its leaves its own: a little turned about the tuft's axis,
// longer or shorter, leaning out or standing up. Works in the tuft's own space, before it is placed.
// Each tuft's own irregular shape, so tufts are not alike geometric balls: its leaves lean one way, more at the top;
// one to three lobes rise around it with hollows between; its top may be flattened; a few leaves lie lodged on the
// ground. All of it is off at 0, and the depth passes shape the tuft the same way, so its shadow matches.
float3 ShapeTuft(float3 positionOS, float leafRandom, FloraInstance tuft)
{
    float tuftSeed = FloraHash21(tuft.position.xz * BUSH_TUFT_PLACE_SCALE);
    float height = max(_TuftHeight, FLORA_MIN_SCALE);

    float lodged = FloraHash21(float2(leafRandom * BUSH_LEAF_SEED_SCALE, tuftSeed + BUSH_LODGED_SALT)) < _LodgedShare ? 1.0 : 0.0;
    positionOS.y *= lerp(1.0, BUSH_LODGED_HEIGHT, lodged);

    float lobeCount = floor(1.0 + FloraHash21(float2(tuftSeed, BUSH_TUFT_LOBE_COUNT_SALT)) * BUSH_TUFT_MOST_LOBES);
    float lobePhase = FloraHash21(float2(tuftSeed, BUSH_TUFT_LOBE_PHASE_SALT)) * TWO_PI;
    float lobe = cos(atan2(positionOS.z, positionOS.x) * lobeCount + lobePhase) * _TuftLobes;
    positionOS.y *= 1.0 + lobe * BUSH_TUFT_LOBE_HEIGHT;
    positionOS.xz *= 1.0 + lobe * BUSH_TUFT_LOBE_REACH;

    float flatTop = height * (1.0 - _TuftFlatTop * BUSH_TUFT_FLAT_DEPTH * FloraHash21(float2(tuftSeed, BUSH_TUFT_FLAT_SALT)));
    // Off at 0: nothing above the tuft's height is pressed down, so tall leaves and spines of other kinds keep their tips.
    float flattens = _TuftFlatTop > 0.0 ? 1.0 - BUSH_TUFT_FLAT_KEEP : 0.0;
    positionOS.y -= max(positionOS.y - flatTop, 0.0) * flattens;

    float rise = saturate(positionOS.y / height);
    float leanAngle = FloraHash21(float2(tuftSeed, BUSH_TUFT_LEAN_DIRECTION_SALT)) * TWO_PI;
    float lean = _TuftLean * lerp(BUSH_TUFT_LEAST_LEAN, 1.0, FloraHash21(float2(tuftSeed, BUSH_TUFT_LEAN_AMOUNT_SALT)));
    positionOS.xz += float2(cos(leanAngle), sin(leanAngle)) * (lean * height * rise * rise);
    positionOS.y *= 1.0 - lean * BUSH_TUFT_LEAN_DROP * rise;
    return positionOS;
}

float3 VaryLeaf(float3 positionOS, inout float3 normalOS, float leafRandom, FloraInstance tuft)
{
    float leafSeed = leafRandom * BUSH_LEAF_SEED_SCALE + tuft.tint * BUSH_TUFT_SEED_SCALE;
    float turn = (FloraHash21(float2(leafSeed, BUSH_TURN_SALT)) - 0.5) * BUSH_LEAF_TURN * _LeafVariation;
    float lengthScale = 1.0 + (FloraHash21(float2(leafSeed, BUSH_LENGTH_SALT)) - 0.5) * BUSH_LEAF_LENGTH * _LeafVariation;
    float lean = (FloraHash21(float2(leafSeed, BUSH_LEAN_SALT)) - 0.5) * BUSH_LEAF_LEAN * _LeafVariation
                 - BushPlace(tuft.position) * BUSH_PLACE_LEAN;

    float cosine = cos(turn);
    float sine = sin(turn);
    float2 across = float2(positionOS.x * cosine - positionOS.z * sine, positionOS.x * sine + positionOS.z * cosine);
    float spreadScale = lengthScale * (1.0 + lean);
    float heightScale = lengthScale * max(1.0 - lean * BUSH_LEAN_DROP_SHARE, FLORA_MIN_SCALE);

    float2 normalAcross = float2(normalOS.x * cosine - normalOS.z * sine, normalOS.x * sine + normalOS.z * cosine);
    normalOS = normalize(float3(normalAcross.x / spreadScale, normalOS.y / heightScale, normalAcross.y / spreadScale));
    return ShapeTuft(float3(across.x * spreadScale, positionOS.y * heightScale, across.y * spreadScale), leafRandom, tuft);
}

// Where a leaf reads the push: out from the tuft's centre in the leaf's direction. Every vertex of the leaf reads
// almost the same point, so the leaf leans as a whole, the way it does in the wind, and is not stretched.
float3 PushAnchor(float3 positionWS, FloraInstance tuft)
{
    float2 outward = positionWS.xz - tuft.position.xz;
    float reach = length(outward);
    float2 direction = reach > FLORA_MIN_SCALE ? outward / reach : float2(0, 0);
    float anchorReach = _TuftHeight * tuft.scale * BUSH_PUSH_ANCHOR_SHARE;
    return float3(tuft.position.x + direction.x * anchorReach, tuft.position.y, tuft.position.z + direction.y * anchorReach);
}

// The vertex colour's alpha tells the parts of a tuft apart, as BushMeshBuilder marks them: 1 a living leaf, 0.5 a
// dead one, 0.25 a flower spike, 0 a tooth or the tip spine. A vertex is on a part when its alpha is within half the
// step between parts of the part's mark.
#define BUSH_PART_DEAD 0.5
#define BUSH_PART_FLOWER_SPIKE 0.25
#define BUSH_PART_THORN 0.0
#define BUSH_PART_HALF_STEP 0.125
half BushIsPart(half mark, half part) { return abs(mark - part) < BUSH_PART_HALF_STEP ? 1.0 : 0.0; }
half BushIsSpike(half mark) { return BushIsPart(mark, BUSH_PART_FLOWER_SPIKE); }

// Far away a tuft draws fewer leaves, each wider so it keeps its volume and colour (FloraLod.hlsl). lod.xyz - from the
// leaf's midrib to the vertex; lod.w - the leaf's place in the order leaves are dropped in. Returns 0 for a leaf left
// out at this distance: its vertices go to the tuft's root.
float ThinLeaf(inout float3 positionOS, float4 lod, FloraInstance tuft)
{
    float share = FloraLodShare(tuft.position, _LodFullDetailEnd, _LodLeastDetailStart, _LodLeastShare);
    positionOS += lod.xyz * (1.0 / share - 1.0);
    return FloraLodKeeps(lod.w, _LeafCount, share) ? 1.0 : 0.0;
}

// Moves a leaf vertex with the wind and the pushes. along - 0 at the leaf base, 1 at its tip; leafRandom - 0..1;
// spike - 1 on a flower spike, which sways more than the leaves and goes on bending above the tuft's height.
float3 BendLeaf(float3 positionOS, float3 positionWS, float3 normalWS, float along, float leafRandom, half spike, FloraInstance tuft)
{
    float heightShare = saturate(positionOS.y / _TuftHeight);
    float bend = heightShare * heightShare * lerp(1.0, _SpikeSway * max(positionOS.y / _TuftHeight, 1.0), spike);
    float gust = FloraGust(tuft.position);
    float sway = sin(_Time.y * _SwaySpeed + tuft.tint * BUSH_TWO_PI) * _SwayAmount * (BUSH_SWAY_CALM_SHARE + gust);
    float2 lean = FloraWindDirection() * (gust * _WindLean + sway) * bend;

    // A push leans the leaf like a strong gust. It reaches low drooping tips too, so a step into the tuft parts
    // every leaf it lands on.
    float2 pushLean = FloraPush(PushAnchor(positionWS, tuft)) * _PushResponse;
    float2 push = pushLean * max(bend, along * along);
    float2 offset = lean + push;
    // Leaves keep their length: what moves sideways drops a little.
    float drop = dot(offset, offset) / max(2.0 * _TuftHeight * tuft.scale * tuft.heightScale, FLORA_MIN_SCALE);

    // Pushed leaves tremble, as they do when something brushes through them.
    float flutterAmount = _FlutterAmount * (BUSH_FLUTTER_CALM_SHARE + gust) + length(pushLean) * _PushFlutter;
    float flutter = sin(_Time.y * _FlutterSpeed + leafRandom * BUSH_FLUTTER_LEAF_PHASE + along * BUSH_FLUTTER_ALONG_PHASE)
                    * flutterAmount * along * along * (1.0 - BushDetailFade(tuft.position));
    return positionWS + float3(offset.x, -drop, offset.y) + normalWS * flutter;
}

#endif
