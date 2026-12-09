#ifndef FLORA_INSTANCING_INCLUDED
#define FLORA_INSTANCING_INCLUDED

// Every Flora plant drawn by FloraGpuRenderer: which plant this copy of the mesh is, how it shrinks away before the
// max distance instead of popping out, and how its mesh is placed on it. Include after the render pipeline's Core.

#include "FloraInstance.hlsl"

StructuredBuffer<FloraInstance> _Instances;
StructuredBuffer<uint> _Visible;
uint _VisibleOffset;
float _MaxDistance;
float _FadeDistance;

#define FLORA_MIN_SCALE 0.0001

FloraInstance FloraCurrentInstance()
{
    #if defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
        return _Instances[_Visible[_VisibleOffset + unity_InstanceID]];
    #else
        FloraInstance none = (FloraInstance)0;
        none.scale = 1;
        none.heightScale = 1;
        return none;
    #endif
}

// The plant's scale, shrinking to nothing over the last stretch before the max distance.
float FloraShrunkScale(FloraInstance plant)
{
    float fade = saturate((_MaxDistance - length(plant.position - _WorldSpaceCameraPos)) / max(_FadeDistance, FLORA_MIN_SCALE));
    return max(plant.scale * fade, FLORA_MIN_SCALE);
}

// Places this copy of the mesh on the plant: turned by its yaw, scale across, height up.
void FloraPlaceInstance(FloraInstance plant, float scale, float height)
{
    #if defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
        float cosine = cos(plant.yaw);
        float sine = sin(plant.yaw);
        float3 position = plant.position;

        unity_ObjectToWorld = float4x4(
            cosine * scale, 0, sine * scale, position.x,
            0, height, 0, position.y,
            -sine * scale, 0, cosine * scale, position.z,
            0, 0, 0, 1);

        float3 inverseRow0 = float3(cosine, 0, -sine) / scale;
        float3 inverseRow1 = float3(0, 1, 0) / height;
        float3 inverseRow2 = float3(sine, 0, cosine) / scale;
        unity_WorldToObject = float4x4(
            inverseRow0, -dot(inverseRow0, position),
            inverseRow1, -dot(inverseRow1, position),
            inverseRow2, -dot(inverseRow2, position),
            0, 0, 0, 1);
    #endif
}

#endif
