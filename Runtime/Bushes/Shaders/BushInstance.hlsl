#ifndef FLORA_BUSH_INSTANCE_INCLUDED
#define FLORA_BUSH_INSTANCE_INCLUDED

// One tuft on the ground; the same layout as Flora.BushInstance in C#.
struct BushInstance
{
    float3 position;
    float yaw;
    float scale;
    float heightScale;
    float tint;
    uint variant;
};

#endif
