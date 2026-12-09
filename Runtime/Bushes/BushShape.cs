using System;
using UnityEngine;

namespace Flora
{
    /// <summary>
    /// What one kind of leafy tuft looks like: a rosette of long leaves from one point, the young ones in the middle
    /// standing up, the old ones around them spread out with drooping tips. A leaf may start with a bare stalk, which
    /// lifts its blade off the ground, as in Calathea. Every tuft of the kind is built from these numbers with its own
    /// seed, so no two are the same.
    /// </summary>
    [Serializable]
    public sealed class BushShape
    {
        private const float DefaultHeight = 0.5f;
        private const float DefaultSpread = 0.5f;
        private const int DefaultLeafCount = 14;
        private const float DefaultLeafWidth = 0.09f;
        private const float DefaultWidestAt = 0.6f;
        private const float DefaultDroop = 0.4f;
        private const float DefaultEdgeWaveHeight = 0.008f;
        private const float DefaultEdgeWaves = 9f;
        private const float DefaultCup = 0.12f;
        private const float DefaultLeafVariation = 0.35f;
        private const float DefaultStalkWidth = 0.012f;
        private const float DefaultArch = 0.62f;
        private const float MinArch = 0.3f;
        private const float MaxArch = 2f;
        internal const float DefaultCrown = 0.05f;
        private const float MaxCrown = 0.5f;
        private const float MaxSweep = 90f;
        private const float MaxStalk = 0.8f;
        internal const float MaxStalkShare = MaxStalk;
        private const float MinYoungLeafWidth = 0.1f;
        private const float MinSize = 0.05f;
        private const float MinLeafWidth = 0.005f;
        private const int MinLeafCount = 3;
        private const float MinWidestAt = 0.2f;
        private const float MaxWidestAt = 0.85f;
        private const float MaxCup = 0.5f;

        [Tooltip("How tall the tuft stands, metres.")]
        [Min(MinSize)] public float height = DefaultHeight;

        [Tooltip("How far the outer leaves reach from the centre, metres.")]
        [Min(MinSize)] public float spread = DefaultSpread;

        [Tooltip("Leaves in one tuft.")]
        [Min(MinLeafCount)] public int leafCount = DefaultLeafCount;

        [Tooltip("Widest part of a leaf, metres.")]
        [Min(MinLeafWidth)] public float leafWidth = DefaultLeafWidth;

        [Tooltip("Where along the leaf it is widest: 0 at the base, 1 at the tip.")]
        [Range(MinWidestAt, MaxWidestAt)] public float widestAt = DefaultWidestAt;

        [Tooltip("How far the outer leaf tips fall below their arc: 0 not at all, 1 down to the ground.")]
        [Range(0f, 1f)] public float droop = DefaultDroop;

        [Tooltip("Height of the waves along the leaf edges, metres.")]
        [Min(0f)] public float edgeWaveHeight = DefaultEdgeWaveHeight;

        [Tooltip("Waves along one leaf edge.")]
        [Min(0f)] public float edgeWaves = DefaultEdgeWaves;

        [Tooltip("How far the leaf edges curl up from the midrib, share of the leaf width.")]
        [Range(0f, MaxCup)] public float cup = DefaultCup;

        [Tooltip("How much the leaves of one tuft differ in length, angle and turn: 0 all the same.")]
        [Range(0f, 1f)] public float leafVariation = DefaultLeafVariation;

        [Tooltip("Width of the youngest leaves in the middle, share of the full width: young leaves are still rolled up.")]
        [Range(MinYoungLeafWidth, 1f)] public float youngLeafWidth = 1f;

        [Tooltip("How full the leaf's outline is: 0 a long taper to a sharp tip, 1 a full oval with a short point.")]
        [Range(0f, 1f)] public float roundness;

        [Tooltip("Share of a leaf's length that is a bare stalk below the blade: 0 the blade starts at the ground.")]
        [Range(0f, MaxStalk)] public float stalk;

        [Tooltip("Width of the bare stalk, metres.")]
        [Min(0f)] public float stalkWidth = DefaultStalkWidth;

        [Tooltip("How many leaves lean out: 0 - evenly from upright in the middle to spread at the rim, 1 - most of them arch out like a fountain.")]
        [Range(0f, 1f)] public float outward;

        [Tooltip("How high the outer leaves rise before they arch over, share of the height: low - they spread flat, high - a round fountain.")]
        [Range(MinArch, MaxArch)] public float arch = DefaultArch;

        [Tooltip("How wide the base the leaves grow from, share of the spread: the inner leaves start in the middle, the outer ones at its rim.")]
        [Range(DefaultCrown, MaxCrown)] public float crown = DefaultCrown;

        [Tooltip("How far each leaf curves to one side on its way out, degrees at most: grass blades cross each other instead of all running straight from the middle.")]
        [Range(0f, MaxSweep)] public float sweep;

        [Tooltip("How the leaves leave the base: 0 - each heads out for its tip at once, 1 - they rise together like a sheaf and arch out only near the top.")]
        [Range(0f, 1f)] public float rise;

        [Tooltip("Turn leaves that would pass through each other apart. Off for grass: hundreds of thin blades cross unseen, and the check would take long.")]
        public bool untangle = true;

        [Tooltip("Flower spikes on long stems above the leaves, as in grasses.")]
        public BushSpikes spikes = new BushSpikes();

        [Tooltip("Old blades fallen around the base, lying across the ground, as in grasses.")]
        public BushLitter litter = new BushLitter();

        /// <summary>Throws when a number cannot make a tuft, so a typo shows up at once and not as an empty patch.</summary>
        public void Validate()
        {
            Require(height >= MinSize, nameof(height), height);
            Require(spread >= MinSize, nameof(spread), spread);
            Require(leafCount >= MinLeafCount, nameof(leafCount), leafCount);
            Require(leafWidth >= MinLeafWidth, nameof(leafWidth), leafWidth);
            Require(widestAt >= MinWidestAt && widestAt <= MaxWidestAt, nameof(widestAt), widestAt);
            Require(droop >= 0f && droop <= 1f, nameof(droop), droop);
            Require(edgeWaveHeight >= 0f, nameof(edgeWaveHeight), edgeWaveHeight);
            Require(edgeWaves >= 0f, nameof(edgeWaves), edgeWaves);
            Require(cup >= 0f && cup <= MaxCup, nameof(cup), cup);
            Require(leafVariation >= 0f && leafVariation <= 1f, nameof(leafVariation), leafVariation);
            Require(roundness >= 0f && roundness <= 1f, nameof(roundness), roundness);
            Require(youngLeafWidth >= MinYoungLeafWidth && youngLeafWidth <= 1f, nameof(youngLeafWidth), youngLeafWidth);
            Require(stalk >= 0f && stalk <= MaxStalk, nameof(stalk), stalk);
            Require(stalkWidth >= 0f, nameof(stalkWidth), stalkWidth);
            Require(outward >= 0f && outward <= 1f, nameof(outward), outward);
            Require(arch >= MinArch && arch <= MaxArch, nameof(arch), arch);
            Require(crown >= DefaultCrown && crown <= MaxCrown, nameof(crown), crown);
            Require(sweep >= 0f && sweep <= MaxSweep, nameof(sweep), sweep);
            Require(rise >= 0f && rise <= 1f, nameof(rise), rise);
            spikes?.Validate();
            litter?.Validate();
        }

        /// <summary>How many leaves, fallen blades and flower spikes one tuft is planned with.</summary>
        public int PlannedLeaves => leafCount + (HasLitter ? litter.count : 0) + (HasSpikes ? spikes.count : 0);

        /// <summary>True when old blades lie around the tuft's base.</summary>
        public bool HasLitter => litter != null && litter.count > 0;

        /// <summary>True when the tuft has flower spikes above its leaves.</summary>
        public bool HasSpikes => spikes != null && spikes.count > 0;

        /// <summary>How far from the base a tuft of this shape reaches at most, for culling and touch.</summary>
        public float BoundingRadius => Mathf.Max(HasSpikes ? height * Mathf.Max(1f, spikes.height) : height,
            HasLitter ? spread * Mathf.Max(1f, litter.reach) : spread);

        private static void Require(bool valid, string name, object value)
        {
            if (!valid) throw new ArgumentOutOfRangeException(name, value, $"Bush shape: {name} is out of range.");
        }
    }
}
