using System;
using UnityEngine;

namespace Flora
{
    /// <summary>
    /// A short local push on the plants: they lean away from <see cref="Center"/>, stay parted for
    /// <see cref="HoldSeconds"/>, then spring back and sway until they settle. With a spread time the push runs out
    /// from the centre as a ring, like the air from something heavy landing.
    /// </summary>
    public readonly struct FloraPush
    {
        public FloraPush(Vector2 center, float radius, float strength, float holdSeconds, float spreadSeconds, float startTime)
        {
            if (radius <= 0f) throw new ArgumentOutOfRangeException(nameof(radius), radius, "A push needs a radius above zero.");
            if (strength < 0f) throw new ArgumentOutOfRangeException(nameof(strength), strength, "A push cannot pull plants in.");
            if (holdSeconds < 0f) throw new ArgumentOutOfRangeException(nameof(holdSeconds), holdSeconds, "Hold time cannot be negative.");
            if (spreadSeconds < 0f) throw new ArgumentOutOfRangeException(nameof(spreadSeconds), spreadSeconds, "Spread time cannot be negative.");
            Center = center;
            Radius = radius;
            Strength = strength;
            HoldSeconds = holdSeconds;
            SpreadSeconds = spreadSeconds;
            StartTime = startTime;
        }

        /// <summary>Centre on the ground, world X and Z.</summary>
        public Vector2 Center { get; }

        /// <summary>Plants further than this from the centre, metres, do not feel the push.</summary>
        public float Radius { get; }

        /// <summary>How far the plant tops lean away, metres.</summary>
        public float Strength { get; }

        /// <summary>How long the plants stay parted. Zero lasts one frame: push again every frame to keep them parted.</summary>
        public float HoldSeconds { get; }

        /// <summary>How long the ring takes to run from the centre to the radius. Zero reaches the radius at once.</summary>
        public float SpreadSeconds { get; }

        public float StartTime { get; }

        /// <summary>Whether the push still holds the plants after <paramref name="time"/>; a push always lasts one step.</summary>
        public bool HoldsAt(float time) => time - StartTime < HoldSeconds;

        /// <summary>How far the ring has run at <paramref name="time"/>: 0 at the start, 1 at the full radius.</summary>
        public float ReachAt(float time) => SpreadSeconds <= 0f ? 1f : Mathf.Clamp01((time - StartTime) / SpreadSeconds);
    }
}
