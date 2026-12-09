using System;
using UnityEngine;

namespace Flora
{
    /// <summary>
    /// Flower spikes of a grass tuft: thin bare stems that rise above the leaves and end in a narrow spike, as in
    /// deergrass. They are built like leaves with a long stalk, from the tuft's own seed, and sway more than the leaves.
    /// </summary>
    [Serializable]
    public sealed class BushSpikes
    {
        private const float DefaultHeight = 1.35f;
        private const float DefaultSpread = 0.45f;
        private const float DefaultHeadLength = 0.35f;
        private const float DefaultHeadWidth = 0.012f;
        private const float DefaultStemWidth = 0.003f;
        private const float DefaultLean = 0.55f;
        private const float MinHeight = 0.5f;
        private const float MinShare = 0.05f;
        private const float MinHeadLength = 0.2f;
        private const float MinWidth = 0.001f;
        // The spike's widest part sits low on it, and its outline is fuller than a leaf's.
        private const float HeadWidestAt = 0.35f;
        private const float HeadRoundness = 0.6f;
        private const float HeadDroop = 0.15f;

        [Tooltip("Spikes in one tuft: 0 - none.")]
        [Min(0)] public int count;

        [Tooltip("How tall the spikes stand, share of the tuft's height.")]
        [Min(MinHeight)] public float height = DefaultHeight;

        [Tooltip("How far the outer spikes lean out, share of the tuft's spread.")]
        [Min(MinShare)] public float spread = DefaultSpread;

        [Tooltip("Share of a spike's stem that is the spike itself, at its top.")]
        [Range(MinHeadLength, 1f)] public float headLength = DefaultHeadLength;

        [Tooltip("Widest part of the spike, metres.")]
        [Min(MinWidth)] public float headWidth = DefaultHeadWidth;

        [Tooltip("Width of the bare stem below the spike, metres.")]
        [Min(MinWidth)] public float stemWidth = DefaultStemWidth;

        [Tooltip("How far the spikes lean out like the outer leaves: 0 all stand up, 1 the outermost lean as far as the leaves.")]
        [Range(0f, 1f)] public float lean = DefaultLean;

        public void Validate()
        {
            Require(count >= 0, nameof(count), count);
            Require(height >= MinHeight, nameof(height), height);
            Require(spread >= MinShare, nameof(spread), spread);
            Require(headLength >= MinHeadLength && headLength <= 1f, nameof(headLength), headLength);
            Require(headWidth >= MinWidth, nameof(headWidth), headWidth);
            Require(stemWidth >= MinWidth, nameof(stemWidth), stemWidth);
            Require(lean >= 0f && lean <= 1f, nameof(lean), lean);
        }

        /// <summary>The shape a spike is built from: a leaf whose stalk is the stem and whose blade is the spike.</summary>
        internal BushShape StemShape(BushShape leaves) => new BushShape
        {
            height = leaves.height * height,
            spread = leaves.spread * spread,
            leafCount = leaves.leafCount,
            leafWidth = headWidth,
            widestAt = HeadWidestAt,
            roundness = HeadRoundness,
            droop = HeadDroop,
            edgeWaveHeight = 0f,
            edgeWaves = 0f,
            cup = 0f,
            leafVariation = leaves.leafVariation,
            youngLeafWidth = 1f,
            stalk = Mathf.Min(1f - headLength, BushShape.MaxStalkShare),
            stalkWidth = stemWidth,
            untangle = false
        };

        private static void Require(bool valid, string name, object value)
        {
            if (!valid) throw new ArgumentOutOfRangeException(name, value, $"Bush spikes: {name} is out of range.");
        }
    }
}
