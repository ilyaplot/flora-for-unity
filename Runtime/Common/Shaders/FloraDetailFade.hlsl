#ifndef FLORA_DETAIL_FADE_INCLUDED
#define FLORA_DETAIL_FADE_INCLUDED

// 0 near the camera, 1 from where a plant is drawn as one even shape without the detail of its small parts: far
// away they are smaller than a pixel and would flicker. Every Flora plant fades its detail the same way.
float FloraDetailFade(float3 plantPosition, float fadeStart, float fadeEnd)
{
    return smoothstep(fadeStart, fadeEnd, distance(plantPosition, _WorldSpaceCameraPos));
}

#endif
