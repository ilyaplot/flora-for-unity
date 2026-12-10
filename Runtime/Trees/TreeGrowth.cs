using System;
using UnityEngine;

namespace Flora
{
    /// <summary>
    /// How one kind of tree changes with age, from a seedling to an old giant. The kind's <see cref="TreeShape"/> describes
    /// it at <see cref="shapeAge"/>; at any other age the tree is regrown, not scaled: a seedling is a thin rod with a few
    /// leaves, a young tree a leader with a light narrow crown, an old one a thick stem on root buttresses under a wide crown.
    /// Leaves stay about their size; their number changes with the branches.
    /// </summary>
    [Serializable]
    public sealed class TreeGrowth
    {
        private const float DefaultShapeAge = 50f;
        private const float DefaultGrowthRate = 0.025f;
        private const float DefaultGrowthCurve = 1.2f;
        private const float DefaultStemThickening = 1.5f;
        private const float DefaultYoungChildAngle = 40f;
        private const float DefaultYoungRise = 0.4f;
        private const float DefaultYoungCrownWidth = 0.7f;
        private const float DefaultOldCrownBaseDrop = 0.4f;
        private const float DefaultOldCrownWiden = 0.2f;
        private const float DefaultOldMoreLimbs = 0.6f;
        private const float DefaultYoungLeafBoost = 2f;
        private const float MaxAngle = 120f;

        [Tooltip("Age in years that the tree shape describes.")]
        [Min(1f)] public float shapeAge = DefaultShapeAge;
        [Tooltip("How fast the tree gains height: the rate of the Chapman–Richards curve, per year.")]
        [Min(0.001f)] public float growthRate = DefaultGrowthRate;
        [Tooltip("How slowly a seedling starts: the power of the Chapman–Richards curve.")]
        [Min(1f)] public float growthCurve = DefaultGrowthCurve;
        [Tooltip("How much faster the stem thickens than the tree grows taller: stem radius goes as height to this power.")]
        [Min(1f)] public float stemThickening = DefaultStemThickening;
        [Tooltip("Angle between a young tree's limbs and its leader, degrees: steep for a broadleaf sapling, wide for a young conifer.")]
        [Range(0f, MaxAngle)] public float youngChildAngle = DefaultYoungChildAngle;
        [Tooltip("How far a young tree's branches curve towards the sky.")]
        [Range(-1f, 1f)] public float youngRise = DefaultYoungRise;
        [Tooltip("Crown width of a young tree against its height.")]
        [Min(0.05f)] public float youngCrownWidth = DefaultYoungCrownWidth;
        [Tooltip("How much lower an old tree's first limbs start, share of the kind's: an old oak is a dome down to low limbs, an old pine keeps its bare stem at 0.")]
        [Range(0f, 1f)] public float oldCrownBaseDrop = DefaultOldCrownBaseDrop;

        [Tooltip("How much wider an old tree's crown is than the kind's, share.")]
        [Min(0f)] public float oldCrownWiden = DefaultOldCrownWiden;
        [Tooltip("How many more limbs an old tree grows off its stem than the kind's, share; 0 keeps the kind's limbs at any age.")]
        [Min(0f)] public float oldMoreLimbs = DefaultOldMoreLimbs;
        [Tooltip("A seedling's leaves against the kind's: 1 the same size, 0.4 much smaller.")]
        [Range(0.05f, 1f)] public float seedlingLeafShare = 1f;
        [Tooltip("How much larger the leaves of a filled-in crown are than the kind's, share; 0 keeps leaves their size at any age.")]
        [Min(0f)] public float fullCrownLeafSize;
        [Tooltip("How far in along its twigs a filled-in crown is leafy, 0..1; 0 leaves it as the kind's.")]
        [Range(0f, 1f)] public float fullCrownLeafyShare;
        [Tooltip("A tree taller than the kind's carries as many more spray cards as its crown has more surface; off keeps the kind's number.")]
        public bool moreSpraysOnTallTrees = true;
        [Tooltip("A crown with spray cards keeps its twigs inside its outline; off leaves them as the kind's Crown Tuck says.")]
        public bool spraysTuckCrown = true;
        [Tooltip("A young crown of a kind with spray cards, still without them, carries this many times more single leaves; 0 keeps the kind's number.")]
        [Min(0f)] public float youngLeafBoost = DefaultYoungLeafBoost;

        /// <summary>Height at <paramref name="age"/> as a share of the height at <see cref="shapeAge"/>.</summary>
        public float HeightShare(float age) => HeightCurve(age) / HeightCurve(shapeAge);

        private float HeightCurve(float age) => Mathf.Pow(1f - Mathf.Exp(-growthRate * Mathf.Max(age, 0f)), growthCurve);
    }
}
