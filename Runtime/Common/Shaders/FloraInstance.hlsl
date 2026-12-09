#ifndef FLORA_INSTANCE_INCLUDED
#define FLORA_INSTANCE_INCLUDED

// One plant on the ground: a tuft, a bush, a tree. The same layout as Flora.FloraInstance in C#.
struct FloraInstance
{
    float3 position;
    float yaw;
    float scale;
    float heightScale;
    float tint;
    uint variant;
};

#endif
