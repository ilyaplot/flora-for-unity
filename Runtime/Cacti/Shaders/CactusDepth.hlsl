#ifndef FLORA_CACTUS_DEPTH_INCLUDED
#define FLORA_CACTUS_DEPTH_INCLUDED

// Shadow, depth and depth-normals passes: the cactus as it stands, nothing else.

#if defined(CACTUS_SHADOW_PASS)
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
    float3 _LightDirection;
    float3 _LightPosition;
#endif

struct DepthAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
};

struct DepthVaryings
{
    float4 positionCS : SV_POSITION;
    float3 normalWS : TEXCOORD0;
};

DepthVaryings DepthVertex(DepthAttributes input)
{
    DepthVaryings output = (DepthVaryings)0;
    output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    return output;
}

#if defined(CACTUS_SHADOW_PASS)
DepthVaryings ShadowVertex(DepthAttributes input)
{
    DepthVaryings output = (DepthVaryings)0;
    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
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

half4 NormalsFragment(DepthVaryings input) : SV_Target
{
    return half4(normalize(input.normalWS), 0);
}

#endif
