#ifndef FLORA_CACTUS_COMMON_INCLUDED
#define FLORA_CACTUS_COMMON_INCLUDED

// Shared by every pass of the cactus shader: the material's numbers, where the cactus stands, and dissolving between
// detail levels of its LOD group.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.ilyaplot.flora/Runtime/Common/Shaders/FloraNoise.hlsl"
#include "Packages/com.ilyaplot.flora/Runtime/Common/Shaders/FloraDetailFade.hlsl"
#if defined(LOD_FADE_CROSSFADE)
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
#endif

TEXTURE2D(_SkinMap);
SAMPLER(sampler_SkinMap);
TEXTURE2D(_SkinNormal);
SAMPLER(sampler_SkinNormal);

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
    float _AreolesPerTile;
    half _SpineGlow;
    half _ReliefStrength;
    float _BarkCracksPerMeter;
    half _Wrap;
    half _ShadowSoftness;
    half _FarSelfShadow;
    half _SpecularStrength;
    half _SpecularPower;
    half4 _DustColor;
    float _DustHeight;
    half _DustStrength;
    half _ContactShade;
    half4 _ScarColor;
    half _Scars;
    float _DetailFadeStart;
    float _DetailFadeEnd;
CBUFFER_END

// Where the cactus stands: every cactus is drawn with its own transform.
float3 CactusFoot()
{
    return float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
}

// Dithers this pixel away while the LOD group crosses from one detail level to the next.
void CactusCrossFade(float4 positionCS)
{
    #if defined(LOD_FADE_CROSSFADE)
        LODFadeCrossFade(positionCS);
    #endif
}

#endif
