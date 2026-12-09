#ifndef FLORA_BUSH_STRIPES_INCLUDED
#define FLORA_BUSH_STRIPES_INCLUDED

// Thin pale lines in bunches of two or three, from near the midrib towards the edge, slanting to the tip along the
// side veins, as on Calathea ornata. A few leaves are almost white, with thin green lines left between.
// Lines thinner than a couple of pixels flicker as the camera moves, so they are drawn the way a texture is
// filtered: near, every line; further, the lines of a bunch merge into one pale band; further still, the bands merge
// into an even pale tint over the leaf.

// Distances inside one bunch's period along the leaf.
#define BUSH_STRIPE_LINE_SPACING 0.11
#define BUSH_STRIPE_FEWEST_LINES 2.0
#define BUSH_STRIPE_THIRD_LINE_CHANCE 0.5
#define BUSH_PALE_LINES 4.0
#define BUSH_PALE_LINE_SPACING 0.22
#define BUSH_PALE_LINE_WIDTH 0.75
// Across the leaf: lines start a little off the midrib; the shortest bunch reaches this share of Stripe Reach,
// and every line thins out over the last part of its length.
#define BUSH_STRIPE_START 0.04
#define BUSH_STRIPE_START_FULL 0.1
#define BUSH_STRIPE_SHORTEST 0.6
#define BUSH_STRIPE_TAPER_START 0.55
// Along the blade: no lines at the very base and tip.
#define BUSH_STRIPE_BASE_END 0.06
#define BUSH_STRIPE_TIP_START 0.86
#define BUSH_STRIPE_TIP_END 0.96
#define BUSH_STRIPE_AVERAGE_LINES 2.5
#define BUSH_STRIPE_BUNCH_SALT 7.3
#define BUSH_PALE_SALT 5.1
// A shape is drawn sharp while it is at least this many pixels wide, and fully merged once it is one pixel wide.
#define BUSH_STRIPE_SHARP_PIXELS 2.0
// Leaf age by which the lines have turned from pink to white.
#define BUSH_STRIPE_YOUNG_END 0.6
#define BUSH_STRIPE_MIN_SIZE 0.00001
// The leaf's random number reaches each pixel through interpolation and differs in its last bits from pixel to pixel;
// a hash turns that into noise, so it is rounded to this many steps first.
#define BUSH_STRIPE_SEED_STEPS 1024.0

// Coverage of a band of the given half width centred at distance 0, antialiased over one pixel.
half StripeBand(float distanceToCentre, float halfWidth, float pixel)
{
    return saturate((halfWidth - distanceToCentre) / pixel + 0.5) * saturate(2.0 * halfWidth / pixel);
}

// 0 while a shape of this size is drawn sharp, 1 once it is too small and must be merged with its neighbours.
half StripeMerge(float size, float pixel)
{
    return saturate((BUSH_STRIPE_SHARP_PIXELS * pixel / max(size, BUSH_STRIPE_MIN_SIZE) - 1.0)
                    / (BUSH_STRIPE_SHARP_PIXELS - 1.0));
}

// How much of this point the pale lines cover, 0..1. across - 0 at the midrib, 1 at the edge; along - 0 at the
// blade's base, 1 at its tip; fade - 0 near, 1 far, where the lines give way to what they cover on average.
half LeafStripes(float across, float along, half leafRandom, half fade)
{
    float leafSeed = round(leafRandom * BUSH_STRIPE_SEED_STEPS);
    half pale = step(FloraHash21(float2(leafSeed, BUSH_PALE_SALT)), _PaleLeaves);
    float period = (along - across * _StripeSlant) * _StripeBunches;
    float bunchRandom = FloraHash21(float2(floor(period), leafSeed + BUSH_STRIPE_BUNCH_SALT));

    float lines = lerp(BUSH_STRIPE_FEWEST_LINES + step(bunchRandom, BUSH_STRIPE_THIRD_LINE_CHANCE), BUSH_PALE_LINES, pale);
    float spacing = lerp(BUSH_STRIPE_LINE_SPACING, BUSH_PALE_LINE_SPACING, pale);
    float reach = _StripeReach * lerp(lerp(BUSH_STRIPE_SHORTEST, 1.0, bunchRandom), 1.0, pale);
    float taper = 1.0 - smoothstep(reach * BUSH_STRIPE_TAPER_START, reach, across);
    float halfWidth = 0.5 * spacing * lerp(_StripeWidth, BUSH_PALE_LINE_WIDTH, pale) * taper;
    float pixel = max(fwidth(period), BUSH_STRIPE_MIN_SIZE);
    float inPeriod = frac(period);

    // Every line of the bunch.
    float slot = inPeriod / spacing - 0.5;
    float nearest = clamp(round(slot), 0.0, lines - 1.0);
    half single = StripeBand(abs(slot - nearest) * spacing, halfWidth, pixel);

    // The bunch as one band, as pale as its lines are on average.
    float bandHalfWidth = 0.5 * lines * spacing;
    half band = StripeBand(abs(inPeriod - bandHalfWidth), bandHalfWidth, pixel) * saturate(halfWidth / (0.5 * spacing));

    // The whole leaf as one even tint.
    half average = lerp(BUSH_STRIPE_AVERAGE_LINES, lines, pale) * 2.0 * halfWidth;

    float lineGap = spacing - 2.0 * halfWidth;
    half cover = lerp(single, band, StripeMerge(min(2.0 * halfWidth, lineGap), pixel));
    cover = lerp(cover, average, max(fade, StripeMerge(min(2.0 * bandHalfWidth, 1.0 - 2.0 * bandHalfWidth), pixel)));

    half zone = smoothstep(BUSH_STRIPE_START, BUSH_STRIPE_START_FULL, across)
                * smoothstep(0.0, BUSH_STRIPE_BASE_END, along)
                * (1.0 - smoothstep(BUSH_STRIPE_TIP_START, BUSH_STRIPE_TIP_END, along));
    return cover * zone;
}

// Lines are pink on young leaves and white on old ones. age - 0 young, 1 old.
half3 StripeColour(half age)
{
    return lerp(_StripeYoungColor.rgb, _StripeColor.rgb, smoothstep(0.0, BUSH_STRIPE_YOUNG_END, age));
}

#endif
