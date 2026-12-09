#ifndef FLORA_CACTUS_COMMON_INCLUDED
#define FLORA_CACTUS_COMMON_INCLUDED

// Shared by every pass of the cactus shader.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.ilyaplot.flora/Runtime/Common/Shaders/FloraNoise.hlsl"

// The skin is drawn in code by FloraCacti and handed over per draw.
TEXTURE2D(_SkinMap);
SAMPLER(sampler_SkinMap);
TEXTURE2D(_SkinNormal);
SAMPLER(sampler_SkinNormal);
float _AreolesPerTile;
half _MeanGroove;

CBUFFER_START(UnityPerMaterial)
    half4 _BaseColor;
    half4 _TopColor;
    half4 _SpineColor;
    half4 _FeltColor;
    half4 _BarkColor;
    half4 _BarkCrackColor;
    half _TopShare;
    half _TintVariation;
    half _GrooveShade;
    half _GrainStrength;
    half _Spines;
    float _AreoleSpacing;
    half _SpineGlow;
    half _ReliefStrength;
    float _BarkCracksPerMeter;
    half _Wrap;
    half _ShadowSoftness;
    half _SpecularStrength;
    half _SpecularPower;
    float _DetailFadeStart;
    float _DetailFadeEnd;
CBUFFER_END

// Where the cactus stands: every cactus is drawn with its own matrix.
float3 CactusFoot()
{
    return float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
}

#endif
