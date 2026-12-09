#ifndef FLORA_TREE_DEPTH_INCLUDED
#define FLORA_TREE_DEPTH_INCLUDED

// Shadow, depth and depth-normals passes: the same swaying tree as the lit pass; leaves cut out by the texture.

#if defined(TREE_SHADOW_PASS)
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
    float3 _LightDirection;
    float3 _LightPosition;
#endif

struct DepthAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float2 uv : TEXCOORD0;
    float2 limb : TEXCOORD1;
    float2 twig : TEXCOORD2;
    float2 leaf : TEXCOORD3;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct DepthVaryings
{
    float4 positionCS : SV_POSITION;
    float3 normalWS : TEXCOORD0;
    float2 uv : TEXCOORD1;
};

float3 BentPosition(DepthAttributes input, out float3 normalWS)
{
    BushInstance tree = CurrentTree();
    normalWS = TransformObjectToWorldNormal(input.normalOS);
    TreeWindInput wind;
    wind.positionOS = input.positionOS.xyz;
    wind.limb = input.limb;
    wind.twig = input.twig;
    wind.leaf = input.leaf;
    wind.normalWS = normalWS;
    return BendTree(wind, TransformObjectToWorld(input.positionOS.xyz), tree);
}

DepthVaryings DepthVertex(DepthAttributes input)
{
    DepthVaryings output = (DepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    float3 normalWS;
    output.positionCS = TransformWorldToHClip(BentPosition(input, normalWS));
    output.normalWS = normalWS;
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    return output;
}

#if defined(TREE_SHADOW_PASS)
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
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    return output;
}
#endif

void ClipLeaf(float2 uv)
{
    #if defined(TREE_LEAVES)
        clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a - _Cutoff);
    #endif
}

half DepthFragment(DepthVaryings input) : SV_Target
{
    ClipLeaf(input.uv);
    return input.positionCS.z;
}

half4 NormalsFragment(DepthVaryings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
{
    ClipLeaf(input.uv);
    float3 normalWS = normalize(input.normalWS) * (IS_FRONT_VFACE(face, 1.0, -1.0));
    return half4(normalWS, 0);
}

#endif
