// Leafy tufts drawn by FloraBushes: two-sided leaves lit the way Flora grass is lit, light shining through them from
// behind, the midrib and fine veins drawn on top of the leaf texture, the grass's colour patches, and the leaves
// bending with the scene's FloraWind and its pushes. Every leaf of every tuft is a little different, places differ
// by a noise map, and far tufts lose their single-leaf detail so they do not flicker. Leaves may stand on bare
// stalks, carry pale stripes, have a coloured underside and a faint pearly sheen; all of it is off by default.
// Thick succulent leaves with teeth and a tip spine come from the mesh; the teeth and spine take their own colour.
Shader "Flora/Bush"
{
    Properties
    {
        [Header(Leaf)]
        [MainTexture] _BaseMap ("Leaf Texture", 2D) = "white" {}
        [Normal] _BumpMap ("Leaf Normal Map", 2D) = "bump" {}
        _BumpScale ("Leaf Relief", Range(0, 2)) = 1
        [MainColor] _BaseColor ("Base Colour", Color) = (0.36, 0.62, 0.12, 1)
        _TipColor ("Tip Colour", Color) = (0.55, 0.78, 0.2, 1)
        _BackColor ("Underside Tint", Color) = (1.15, 1.1, 0.85, 1)
        _TintVariation ("Tint Between Tufts", Range(0, 0.5)) = 0.12
        _LeafLightness ("Lightness Between Leaves", Range(0, 0.5)) = 0.12
        _BaseShade ("Shade At Leaf Base (1 - none)", Range(0, 1)) = 0.45
        _MidribColor ("Midrib Colour", Color) = (0.12, 0.09, 0.05, 1)
        _MidribWidth ("Midrib Width", Range(0, 0.2)) = 0.035
        _MidribStrength ("Midrib Strength", Range(0, 1)) = 0.85
        _VeinDensity ("Veins Along Leaf", Float) = 70
        _VeinSlant ("Vein Slant", Float) = 6
        _VeinStrength ("Vein Strength", Range(0, 1)) = 0.18
        _RustColor ("Old Tip Colour", Color) = (0.45, 0.3, 0.1, 1)
        _RustAmount ("Old Tips", Range(0, 1)) = 0.35
        _TranslucencyColor ("Light Through Leaf", Color) = (0.65, 0.85, 0.2, 1)
        _Translucency ("Translucency", Range(0, 2)) = 0.7
        _NormalSoftening ("Round Tuft Shading", Range(0, 1)) = 0.35

        [Header(Stalk Stripes Underside And Sheen)]
        _StalkColor ("Stalk Colour", Color) = (0.28, 0.12, 0.07, 1)
        _UndersideColor ("Underside Colour", Color) = (0.3, 0.05, 0.09, 1)
        _Underside ("Underside Colour Strength", Range(0, 1)) = 0
        _StripeColor ("Stripe Colour", Color) = (0.95, 0.93, 0.88, 1)
        _StripeYoungColor ("Young Stripe Colour", Color) = (0.95, 0.7, 0.76, 1)
        _Stripes ("Stripes", Range(0, 1)) = 0
        _StripeBunches ("Stripe Bunches Along Leaf", Float) = 14
        _StripeSlant ("Stripe Slant", Float) = 0.08
        _StripeWidth ("Stripe Width", Range(0, 1)) = 0.5
        _StripeReach ("Stripe Reach To Edge", Range(0, 1)) = 0.8
        _PaleLeaves ("Pale Leaves", Range(0, 1)) = 0.08
        _PearlColor ("Pearl Colour", Color) = (0.4, 0.62, 1, 1)
        _PearlEdgeColor ("Pearl Colour Edge On", Color) = (0.66, 0.45, 1, 1)
        _Pearl ("Pearl Sheen", Range(0, 1)) = 0
        _ThornColor ("Teeth And Spine Colour", Color) = (0.17, 0.11, 0.07, 1)
        _DeadLeafColor ("Dead Leaf Colour", Color) = (0.42, 0.33, 0.22, 1)
        [Header(Imprints)]
        _Imprint ("Imprints Of Neighbour Leaves", Range(0, 1)) = 0
        _ImprintColor ("Imprint Colour", Color) = (0.86, 0.9, 0.88, 1)

        [Header(Ground)]
        _GroundBounceColor ("Light From The Ground", Color) = (0.8, 0.6, 0.4, 1)
        _GroundBounce ("Light From The Ground Strength", Range(0, 1)) = 0
        _DustColor ("Dust Colour", Color) = (0.62, 0.5, 0.38, 1)
        _Dust ("Dust On Low Parts", Range(0, 1)) = 0
        _DustHeight ("Dust Reaches Up (m)", Float) = 0.25

        [Header(Grass)]
        _SpikeColor ("Flower Spike Colour", Color) = (0.62, 0.55, 0.45, 1)
        _DeadShare ("Old Dead Blades, In Dead Leaf Colour", Range(0, 1)) = 0
        _SpikeSway ("Spike Sway (times the leaves')", Range(1, 4)) = 1
        [Header(Levels of detail)]
        // Far tufts draw fewer leaves, each wider (FloraLod.hlsl); a least share of 1 never thins them.
        _LodFullDetailEnd ("All Leaves Up To (m)", Float) = 5
        _LodLeastDetailStart ("Fewest Leaves From (m)", Float) = 80
        _LodLeastShare ("Fewest Leaves, Share", Range(0, 1)) = 1
        // Set by FloraBushes every frame.
        [HideInInspector] _LeafCount ("Leaves In A Tuft", Float) = 1

        [Header(Light)]
        _Wrap ("Soft Light", Range(0, 1)) = 0.5
        _ShadowSoftness ("Shadow Softness", Range(0, 1)) = 0.25
        _SpecularStrength ("Highlight", Range(0, 1)) = 0.2
        _SpecularPower ("Highlight Sharpness", Range(4, 256)) = 64
        _GlossVariation ("Uneven Gloss", Range(0, 1)) = 0.7

        [Header(Places And Distance)]
        _DryColor ("Dry Patch Colour", Color) = (0.45, 0.4, 0.18, 1)
        _PatchFrequency ("Colour Patches Per Meter", Float) = 0.35
        _PatchDry ("Dry Patches", Range(0, 1)) = 0.3
        _PatchShade ("Dark Patches (1 - none)", Range(0, 1)) = 0.7
        _LeafVariation ("Leaves Differ", Range(0, 1)) = 0.6
        _PlaceVariation ("Places Differ", Range(0, 1)) = 0.5
        _PlaceFrequency ("Places Per Meter", Float) = 0.12
        _DetailFadeStart ("Detail Fade Start (m)", Float) = 8
        _DetailFadeEnd ("Detail Fade End (m)", Float) = 25

        [Header(Motion)]
        _TuftHeight ("Tuft Height (m)", Float) = 0.5
        [Header(Each tuft its own shape)]
        _TuftLean ("Leans To One Side, Share Of Height", Range(0, 1)) = 0
        _TuftLobes ("Lobes And Hollows Around", Range(0, 1)) = 0
        _TuftFlatTop ("Flat Top", Range(0, 1)) = 0
        _LodgedShare ("Leaves Lying Lodged, Share", Range(0, 0.5)) = 0
        _WindLean ("Lean In Gusts (m)", Float) = 0.035
        _SwayAmount ("Sway (m)", Float) = 0.012
        _SwaySpeed ("Sway Speed", Float) = 1.6
        _FlutterAmount ("Leaf Flutter (m)", Float) = 0.006
        _FlutterSpeed ("Leaf Flutter Speed", Float) = 6.5
        _PushResponse ("Push Response", Range(0, 2)) = 1
        _PushFlutter ("Trembling When Pushed", Range(0, 1)) = 0.3
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull Off

        HLSLINCLUDE
        #include "BushCommon.hlsl"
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
            #include "BushLit.hlsl"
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
            #define BUSH_SHADOW_PASS
            #include "BushDepth.hlsl"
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
            #include "BushDepth.hlsl"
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
            #include "BushDepth.hlsl"
            ENDHLSL
        }
    }
}
