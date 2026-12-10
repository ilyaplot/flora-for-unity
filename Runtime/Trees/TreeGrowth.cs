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

        /// <summary>Height at <paramref name="age"/> as a share of the height at <see cref="shapeAge"/>.</summary>
        public float HeightShare(float age) => HeightCurve(age) / HeightCurve(shapeAge);

        private float HeightCurve(float age) => Mathf.Pow(1f - Mathf.Exp(-growthRate * Mathf.Max(age, 0f)), growthCurve);
    }
}
