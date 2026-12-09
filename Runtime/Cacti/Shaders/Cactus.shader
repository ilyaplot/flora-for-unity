// Columnar cacti drawn by FloraCacti, one LOD group per cactus, dissolving between detail levels: a waxy skin lit by Flora's shared foliage light, grooves between the ribs in
// shade, felt areoles and spines down the ridges from the skin texture (one rib across, with mip maps so far spines
// blend into a haze), spines glowing against the sun, old woody bark at the base. Cacti do not move.
Shader "Flora/Cactus"
{
    Properties
    {
        [Header(Skin)]
        [MainColor] _BaseColor ("Skin Colour", Color) = (0.27, 0.36, 0.22, 1)
        _TopColor ("Young Top Colour", Color) = (0.32, 0.42, 0.24, 1)
        _TopShare ("Young Top Share", Range(0, 0.5)) = 0.12
        _TintVariation ("Tint Between Cacti", Range(0, 0.5)) = 0.1
        _GrooveShade ("Shade In Grooves (1 - none)", Range(0, 1)) = 0.6
        _GrainStrength ("Skin Grain", Range(0, 1)) = 0.3

        [Header(Skin Texture)]
        [NoScaleOffset] _SkinMap ("Skin Mask (r spine, g felt, b grain)", 2D) = "black" {}
        [NoScaleOffset] _SkinNormal ("Skin Relief (rg normal)", 2D) = "bump" {}
        _AreolesPerTile ("Areoles Per Texture Tile", Float) = 4

        [Header(Spines)]
        _SpineColor ("Spine Colour", Color) = (0.74, 0.7, 0.62, 1)
        _FeltColor ("Areole Felt Colour", Color) = (0.42, 0.38, 0.33, 1)
        _Spines ("Spines", Range(0, 1)) = 1
        _AreoleSpacing ("Areoles Apart (m)", Float) = 0.025
        _SpineGlow ("Spines Glow Against Sun", Range(0, 4)) = 1.2
        _ReliefStrength ("Spine Relief", Range(0, 2)) = 1

        [Header(Bark)]
        _BarkColor ("Old Bark Colour", Color) = (0.36, 0.3, 0.23, 1)
        _BarkCrackColor ("Bark Crack Colour", Color) = (0.2, 0.16, 0.12, 1)
        [Header(Ground)]
        _DustColor ("Dust and sand of the ground", Color) = (0.62, 0.52, 0.4, 1)
        _DustHeight ("Dust reaches up, m", Float) = 0.7
        _DustStrength ("Dust strength", Range(0, 1)) = 0.85
        _ContactShade ("Shade at the ground", Range(0, 1)) = 0.45
        _ScarColor ("Scars", Color) = (0.42, 0.38, 0.3, 1)
        _Scars ("Scars cover", Range(0, 1)) = 0.35
        _BarkCracksPerMeter ("Bark Cracks Per Meter", Float) = 9

        [Header(Light)]
        _Wrap ("Soft Light", Range(0, 1)) = 0.35
        _ShadowSoftness ("Shadow Softness", Range(0, 1)) = 0.2
        _FarSelfShadow ("Far Self Shadow", Range(0, 1)) = 0.85
        _SpecularStrength ("Highlight", Range(0, 1)) = 0.08
        _SpecularPower ("Highlight Sharpness", Range(4, 256)) = 24
        _DetailFadeStart ("Detail Fade Start (m)", Float) = 15
        _DetailFadeEnd ("Detail Fade End (m)", Float) = 45
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull Back

        HLSLINCLUDE
        #include "CactusCommon.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex LitVertex
            #pragma fragment LitFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include "CactusLit.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ShadowVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #define FLORA_SHADOW_PASS
            #include "CactusDepth.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include "CactusDepth.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex DepthVertex
            #pragma fragment NormalsFragment
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include "CactusDepth.hlsl"
            ENDHLSL
        }
    }
}
