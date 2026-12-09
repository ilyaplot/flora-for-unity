// Leaves of trees drawn by FloraTrees: cut-out leaf cards lit like Flora grass with light through them, darker inside the crown, trembling in the scene's FloraWind.
Shader "Flora/TreeLeaves"
{
    Properties
    {
        [Header(Surface)]
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Relief", Range(0, 2)) = 1
        [MainColor] _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        _ShadeColor ("Inside The Crown", Color) = (0.55, 0.6, 0.5, 1)
        _InnerShade ("Inner Shade", Range(0, 1)) = 0.7
        _BackColor ("Underside Tint", Color) = (1.1, 1.1, 0.85, 1)
        _TintVariation ("Tint Between Trees", Range(0, 0.5)) = 0.08
        _LeafLightness ("Lightness Between Leaves", Range(0, 0.5)) = 0.12
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
        _MipAlphaBoost ("Fuller Far Leaves", Range(0, 1)) = 0.3
        _DryColor ("Dry Colour", Color) = (0.45, 0.4, 0.18, 1)
        _PatchFrequency ("Colour Patches Per Meter", Float) = 0.35
        _PatchDry ("Dry Patches", Range(0, 1)) = 0
        _LitterColor ("Fallen Leaves", Color) = (0.5, 0.36, 0.2, 1)
        _DustColor ("Ground At The Foot", Color) = (0.62, 0.52, 0.4, 1)
        _DustHeight ("Dusty Foot Height", Range(0, 2)) = 0.4
        _DustAmount ("Dusty Foot", Range(0, 1)) = 0.85
        [HideInInspector] _GroundHeightmap ("Ground Heightmap", 2D) = "black" {}
        [HideInInspector] _GroundOrigin ("Ground Origin", Vector) = (0, 0, 0, 0)
        [HideInInspector] _GroundSize ("Ground Size", Vector) = (1, 1, 1, 0)
        _PatchShade ("Shade In Patches (1 - none)", Range(0, 1)) = 1

        [Header(Light)]
        _Wrap ("Soft Light", Range(0, 1)) = 0.4
        _ShadowSoftness ("Shadow Softness", Range(0, 1)) = 0.2
        _FarSelfShadow ("Far Crown Self Shadow", Range(0, 1)) = 0.65
        _TranslucencyColor ("Light Through Leaf", Color) = (0.65, 0.85, 0.2, 1)
        _Translucency ("Translucency", Range(0, 2)) = 0.6
        _NormalSoftening ("Round Crown Shading", Range(0, 1)) = 0.55
        _SpecularStrength ("Highlight", Range(0, 1)) = 0.12
        _SpecularPower ("Highlight Sharpness", Range(4, 256)) = 48
        _CrownCentreShare ("Crown Centre Height Share", Range(0, 1)) = 0.62
        _DetailFadeStart ("Detail Fade Start (m)", Float) = 25
        _DetailFadeEnd ("Detail Fade End (m)", Float) = 90

        [Header(Motion)]
        _TreeHeight ("Tree Height (m)", Float) = 11
        _TrunkLean ("Stem Lean In Gusts (m)", Float) = 0.06
        _TrunkSway ("Stem Sway (m)", Float) = 0.03
        _TrunkSwaySpeed ("Stem Sway Speed", Float) = 0.6
        _LimbLength ("Limb Length (m)", Float) = 5
        _LimbLean ("Limb Lean In Gusts (m)", Float) = 0.12
        _LimbSway ("Limb Sway (m)", Float) = 0.07
        _LimbSwaySpeed ("Limb Sway Speed", Float) = 1.3
        _TwigLength ("Twig Length (m)", Float) = 1.5
        _TwigSway ("Twig Sway (m)", Float) = 0.04
        _TwigSwaySpeed ("Twig Sway Speed", Float) = 2.6
        _FlutterAmount ("Leaf Flutter (m)", Float) = 0.025
        _FlutterSpeed ("Leaf Flutter Speed", Float) = 9
        _PushResponse ("Push Response", Range(0, 2)) = 0.8
        _PushTrunk ("Stem Push Share", Range(0, 1)) = 0.05
        _PushHeight ("Push Felt Up To (m)", Float) = 1.8
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "TreeCommon.hlsl"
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
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:setup
            #define TREE_LEAVES
            #include "TreeLit.hlsl"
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
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:setup
            #define TREE_SHADOW_PASS
            #define TREE_LEAVES
            #include "TreeDepth.hlsl"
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
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:setup
            #define TREE_LEAVES
            #include "TreeDepth.hlsl"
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
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:setup
            #define TREE_LEAVES
            #include "TreeDepth.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "FloraImpostorBake"
            Tags { "LightMode" = "FloraImpostorBake" }
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex BakeVertex
            #pragma fragment BakeFragment
            #define TREE_LEAVES
            #include "TreeBake.hlsl"
            ENDHLSL
        }
    }
}
