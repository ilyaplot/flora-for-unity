#ifndef FLORA_FOLIAGE_DEPTH_INCLUDED
#define FLORA_FOLIAGE_DEPTH_INCLUDED

// The parts of the shadow, depth and depth-normals passes every Flora plant shares; a plant's shader only moves
// its vertices (wind, pushes, growth) and hands the world position and normal here.
// Define FLORA_SHADOW_PASS in the shadow caster pass before including this file.

#if defined(FLORA_SHADOW_PASS)
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
    float3 _LightDirection;
    float3 _LightPosition;

// Clip-space position in the shadow map, pushed off the surface so it does not shadow itself.
float4 FloraShadowClipPosition(float3 positionWS, float3 normalWS)
{
    #if _CASTING_PUNCTUAL_LIGHT_SHADOW
        float3 lightDirectionWS = normalize(_LightPosition - positionWS);
    #else
        float3 lightDirectionWS = _LightDirection;
    #endif
    float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
    #if UNITY_REVERSED_Z
        positionCS.z = min(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
    #else
        positionCS.z = max(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
    #endif
    return positionCS;
}
#endif

// Normal for the depth-normals pass; two-sided leaves turn it over on the back face.
half4 FloraFacingNormal(float3 normalWS, bool frontFace)
{
    return half4(normalize(normalWS) * (frontFace ? 1.0 : -1.0), 0);
}

#endif
