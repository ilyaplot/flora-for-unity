// Far picture of trees drawn by FloraTrees: a card turned to the camera with the tree baked from that side, lit by
// the scene's sun like the near crowns. Its material is made by FloraTrees from the leaf material; nothing to set here.
Shader "Flora/TreeImpostor"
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

        [Header(Light)]
        _Wrap ("Soft Light", Range(0, 1)) = 0.4
        _ShadowSoftness ("Shadow Softness", Range(0, 1)) = 0.2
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
        _PushHeight ("Push Felt Up To (m)", Float) = 4
        _PushHighShare ("Push High Up", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ImpostorVertex
            #pragma fragment ImpostorFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:setup
            #define TREE_LEAVES
            #include "TreeImpostorPass.hlsl"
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
            #pragma vertex ImpostorVertex
            #pragma fragment ImpostorDepthFragment
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:setup
            #define TREE_LEAVES
            #include "TreeImpostorPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ImpostorVertex
            #pragma fragment ImpostorNormalsFragment
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:setup
            #define TREE_LEAVES
            #include "TreeImpostorPass.hlsl"
            ENDHLSL
        }
    }
}
