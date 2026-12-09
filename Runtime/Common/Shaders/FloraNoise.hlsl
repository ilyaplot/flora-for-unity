#ifndef FLORA_NOISE_INCLUDED
#define FLORA_NOISE_INCLUDED

// Noise shared by every Flora plant. Grass and tufts read the same colour patches, so a dry patch is dry for both.

#define FLORA_UINT_TO_UNIT (1.0 / 4294967295.0)
#define FLORA_PATCH_SMALL_SCALE 3.1
#define FLORA_PATCH_SMALL_OFFSET 23.7
#define FLORA_PATCH_LARGE_SHARE 0.7

// Hashed from the exact bits of the input. A float hash gave neighbouring grass blades almost the same value,
// so colour ran in stripes.
uint FloraPcgHash(uint value)
{
    uint state = value * 747796405u + 2891336453u;
    uint word = ((state >> ((state >> 28u) + 4u)) ^ state) * 277803737u;
    return (word >> 22u) ^ word;
}

float FloraHash21(float2 position)
{
    return FloraPcgHash(asuint(position.x) ^ FloraPcgHash(asuint(position.y))) * FLORA_UINT_TO_UNIT;
}

float FloraCellValue(int2 cell)
{
    return FloraPcgHash(asuint(cell.x) ^ FloraPcgHash(asuint(cell.y))) * FLORA_UINT_TO_UNIT;
}

float FloraSmoothNoise(float2 position)
{
    int2 cell = (int2)floor(position);
    float2 local = frac(position);
    float2 blend = local * local * (3.0 - 2.0 * local);
    float bottom = lerp(FloraCellValue(cell), FloraCellValue(cell + int2(1, 0)), blend.x);
    float top = lerp(FloraCellValue(cell + int2(0, 1)), FloraCellValue(cell + int2(1, 1)), blend.x);
    return lerp(bottom, top, blend.y);
}

// Smooth value noise in two octaves turned against each other, so patch edges do not follow the axes. 0..1.
float FloraPatchNoise(float2 worldXZ, float frequency)
{
    const float2x2 turn = float2x2(0.8, -0.6, 0.6, 0.8);
    float large = FloraSmoothNoise(worldXZ * frequency);
    float small = FloraSmoothNoise(mul(turn, worldXZ) * frequency * FLORA_PATCH_SMALL_SCALE + FLORA_PATCH_SMALL_OFFSET);
    return lerp(small, large, FLORA_PATCH_LARGE_SHARE);
}

#endif
