#ifndef FLORA_BUSH_DEPTH_INCLUDED
#define FLORA_BUSH_DEPTH_INCLUDED

// Shadow, depth and depth-normals passes: the same bent leaves as the lit pass, nothing else.

#if defined(BUSH_SHADOW_PASS)
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
    float3 _LightDirection;
    float3 _LightPosition;
#endif

struct DepthAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float2 bendUv : TEXCOORD1;
    half4 color : COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct DepthVaryings
{
    float4 positionCS : SV_POSITION;
    float3 normalWS : TEXCOORD0;
};

float3 BentPosition(DepthAttributes input, out float3 normalWS)
{
    BushInstance tuft = CurrentBush();
    float3 normalOS = input.normalOS;
    float3 positionOS = VaryLeaf(input.positionOS.xyz, normalOS, input.bendUv.y, tuft);
    float3 positionWS = TransformObjectToWorld(positionOS);
    normalWS = TransformObjectToWorldNormal(normalOS);
    return BendLeaf(positionOS, positionWS, normalWS, input.bendUv.x, input.bendUv.y, 1.0 - input.color.a, tuft);
}

DepthVaryings DepthVertex(DepthAttributes input)
{
    DepthVaryings output = (DepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    float3 normalWS;
    float3 positionWS = BentPosition(input, normalWS);
    output.positionCS = TransformWorldToHClip(positionWS);
    output.normalWS = normalWS;
    return output;
}

#if defined(BUSH_SHADOW_PASS)
DepthVaryings ShadowVertex(DepthAttributes input)
{
    DepthVaryings output = (DepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    float3 normalWS;
    float3 positionWS = BentPosition(input, normalWS);
    #if _CASTING_PUNCTUAL_LIGHT_SHADOW
        float3 lightDirectionWS = normalize(_LightPosition - positionWS);
    #else
        float3 lightDirectionWS = _LightDirection;
    #endif
    output.positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
    #if UNITY_REVERSED_Z
        output.positionCS.z = min(output.positionCS.z, output.positionCS.w * UNITY_NEAR_CLIP_VALUE);
    #else
        output.positionCS.z = max(output.positionCS.z, output.positionCS.w * UNITY_NEAR_CLIP_VALUE);
    #endif
    output.normalWS = normalWS;
    return output;
}
#endif

half DepthFragment(DepthVaryings input) : SV_Target
{
    return input.positionCS.z;
}

half4 NormalsFragment(DepthVaryings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
{
    float3 normalWS = normalize(input.normalWS) * (IS_FRONT_VFACE(face, 1.0, -1.0));
    return half4(normalWS, 0);
}

#endif
