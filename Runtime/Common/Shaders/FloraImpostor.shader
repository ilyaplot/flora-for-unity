// Far pictures of plants drawn by FloraGpuRenderer: a card turned to the camera with the plant baked from that side,
// lit by the scene's sun like the near plants. A plant component makes its material and sets the pictures; the light
// settings are copied from the plant's leaf material.
Shader "Flora/Impostor"
{
    Properties
    {
        [NoScaleOffset] _ImpostorAlbedo ("Colour Pictures", 2D) = "black" {}
        [NoScaleOffset] _ImpostorNormal ("Facing Pictures", 2D) = "bump" {}
        _ImpostorLayout ("Pictures Around, Rows", Vector) = (8, 1, 0, 0)
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
        _MipAlphaBoost ("Fuller Far Cut-Out", Range(0, 1)) = 0.3
        _TintVariation ("Tint Between Plants", Range(0, 0.5)) = 0.08
        _Wrap ("Soft Light", Range(0, 1)) = 0.4
        _ShadowSoftness ("Shadow Softness", Range(0, 1)) = 0.2
        _FarSelfShadow ("Far Self Shadow", Range(0, 1)) = 0.65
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
            #include "FloraImpostor.hlsl"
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
            #include "FloraImpostor.hlsl"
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
            #include "FloraImpostor.hlsl"
            ENDHLSL
        }
    }
}
