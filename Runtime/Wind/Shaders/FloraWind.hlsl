#ifndef FLORA_WIND_INCLUDED
#define FLORA_WIND_INCLUDED

// The scene's one wind and its push field, set every frame by the FloraWind component. Every Flora plant shader
// includes this file, so grass, bushes and trees lean the same way and gusts run across all of them. Without a
// FloraWind in the scene _FloraWind and _FloraPushArea are zero and nothing moves.

TEXTURE2D(_FloraGustMap);
TEXTURE2D(_FloraPushMap);
SAMPLER(sampler_flora_linear_repeat);
SAMPLER(sampler_flora_linear_clamp);

// xy - where the wind blows to on the ground, z - gust map repeats per metre, w - overall strength.
float4 _FloraWind;
// xy - how far the gust map has run with the wind.
float4 _FloraGustOffset;
// xy - corner of the push field in world x and z, z - 1 / its size, w - 1 while the field is live.
float4 _FloraPushArea;

// Pushes fade out over the outer 5% of the field instead of stopping at its edge.
#define FLORA_PUSH_EDGE_FADE 20.0

float2 FloraWindDirection()
{
    return _FloraWind.xy;
}

// Gust strength at a point on the ground: the gust map times the overall strength. The map runs downwind,
// so gusts travel the way the plants lean.
float FloraGust(float3 positionWS)
{
    float2 uv = positionWS.xz * _FloraWind.z - _FloraGustOffset.xy;
    return SAMPLE_TEXTURE2D_LOD(_FloraGustMap, sampler_flora_linear_repeat, uv, 0).r * _FloraWind.w;
}

// How far pushes lean the plant tops at a point, metres in world x and z.
float2 FloraPush(float3 positionWS)
{
    float2 uv = (positionWS.xz - _FloraPushArea.xy) * _FloraPushArea.z;
    float2 inside = saturate(min(uv, 1.0 - uv) * FLORA_PUSH_EDGE_FADE);
    float fade = inside.x * inside.y * _FloraPushArea.w;
    return SAMPLE_TEXTURE2D_LOD(_FloraPushMap, sampler_flora_linear_clamp, uv, 0).xy * fade;
}

#endif
