using System;
using UnityEngine;

namespace Flora
{
    /// <summary>
    /// Old blades fallen around the base of a grass tuft: low, long and grey, lying across the ground past the living
    /// blades. They tie the tuft to the ground, so it grows out of it instead of standing on it.
    /// </summary>
    [Serializable]
    public sealed class BushLitter
    {
        private const float DefaultReach = 1.35f;
        private const float DefaultHeight = 0.12f;
        private const float MinShare = 0.02f;
        private const float WidthShare = 1.2f;
        private const float Droop = 0.9f;

        [Tooltip("Fallen blades around one tuft: 0 - none.")]
        [Min(0)] public int count;

        [Tooltip("How far they reach from the centre, share of the tuft's spread.")]
        [Min(MinShare)] public float reach = DefaultReach;

        [Tooltip("How high they arch above the ground, share of the tuft's height.")]
        [Min(MinShare)] public float height = DefaultHeight;

        public void Validate()
        {
            Require(count >= 0, nameof(count), count);
            Require(reach >= MinShare, nameof(reach), reach);
            Require(height >= MinShare, nameof(height), height);
        }

        /// <summary>The shape a fallen blade is built from: a low, wide, drooping copy of the living blades.</summary>
        internal BushShape LyingShape(BushShape leaves) => new BushShape
        {
            height = leaves.height * height,
            spread = leaves.spread * reach,
            leafCount = leaves.leafCount,
            leafWidth = leaves.leafWidth * WidthShare,
            widestAt = leaves.widestAt,
            roundness = leaves.roundness,
            droop = Droop,
            edgeWaveHeight = 0f,
            edgeWaves = 0f,
            cup = leaves.cup,
            crown = leaves.crown,
            leafVariation = leaves.leafVariation,
            youngLeafWidth = 1f,
            untangle = false
        };

        private static void Require(bool valid, string name, object value)
        {
            if (!valid) throw new ArgumentOutOfRangeException(name, value, $"Bush litter: {name} is out of range.");
        }
    }
}
