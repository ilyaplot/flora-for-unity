#ifndef FLORA_LOD_INCLUDED
#define FLORA_LOD_INCLUDED

// The author's rule for every Flora plant: far away it gets simpler, but it never disappears before the edge of
// drawing. Each plant type draws fewer of its small parts (blades, leaves, twigs) with distance through these two
// functions, so all plants simplify the same way and none invents its own levels of detail.

// The smallest share of parts a plant keeps however far it is: never zero, so it does not vanish.
#define FLORA_LOD_LEAST_SHARE_FLOOR 0.02

// Share of a plant's parts drawn at its distance: 1 up to fullDetailEnd, falling smoothly to leastShare at
// leastDetailStart and staying there. A plant type widens the parts it keeps by its own measure so the plant keeps
// its mass and colour.
float FloraLodShare(float3 plantPosition, float fullDetailEnd, float leastDetailStart, float leastShare)
{
    float far = smoothstep(fullDetailEnd, leastDetailStart, distance(plantPosition, _WorldSpaceCameraPos));
    return lerp(1.0, max(leastShare, FLORA_LOD_LEAST_SHARE_FLOOR), far);
}

// Whether part partIndex of partCount is still drawn at this share. The plant type orders its parts so that the first
// ones alone already give the plant its whole shape (spread round it, not bunched on one side); at least one is kept.
bool FloraLodKeeps(float partIndex, float partCount, float share)
{
    return partIndex < max(1.0, ceil(partCount * share));
}

#endif
