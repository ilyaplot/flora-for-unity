using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Flora.Tests
{
    /// <summary>
    /// What a conifer needs from the tree numbers: many limbs along one leader, limbs that reach the crown's outline while
    /// their branches stay short, a young tree with wide whorls, an old one that keeps its bare stem.
    /// </summary>
    public sealed class TreeConiferTests
    {
        private const float Tolerance = 0.001f;
        private const uint Seed = 11u;
        private const int ManyLimbs = 30;

        [Test]
        public void ShapeTakesManyLimbsButNotMoreThanTheLimit()
        {
            Assert.DoesNotThrow(new TreeShape { limbs = TreeShape.MaxLimbs }.Validate);
            Assert.Throws<ArgumentOutOfRangeException>(new TreeShape { limbs = TreeShape.MaxLimbs + 1 }.Validate);
            Assert.Throws<ArgumentOutOfRangeException>(new TreeShape { limbReach = -0.1f }.Validate);
            Assert.Throws<ArgumentOutOfRangeException>(new TreeShape { limbReach = 2f }.Validate);
        }

        [Test]
        public void SkeletonGrowsEveryLimbAskedFor()
        {
            var skeleton = new TreeSkeleton(Conifer(), Seed);
            Assert.That(skeleton.Axes.Count(axis => axis.Order == 1), Is.EqualTo(ManyLimbs));
        }

        [Test]
        public void LimbReachLengthensLimbsAndLeavesBranchesAsShortAsTheyWere()
        {
            var plain = Conifer();
            var reaching = Conifer();
            reaching.limbReach = 0.95f;
            var plainLimbs = MeanLength(new TreeSkeleton(plain, Seed), 1);
            var reachingSkeleton = new TreeSkeleton(reaching, Seed);
            var reachingLimbs = MeanLength(reachingSkeleton, 1);
            Assert.That(reachingLimbs, Is.GreaterThan(plainLimbs * 1.5f));
            // A branch is still the child length's share of its limb, not the limb reach's.
            Assert.That(MeanLength(reachingSkeleton, 2) / reachingLimbs, Is.LessThan(reaching.childLength * 1.4f));
        }

        [Test]
        public void ZeroLimbReachKeepsTheChildLengthForLimbs()
        {
            var plain = Conifer();
            var same = Conifer();
            same.limbReach = same.childLength;
            Assert.That(MeanLength(new TreeSkeleton(same, Seed), 1), Is.EqualTo(MeanLength(new TreeSkeleton(plain, Seed), 1)).Within(Tolerance));
        }

        [Test]
        public void GrowthDefaultsAreTheBroadleafYouthAndOldAge()
        {
            var adult = new TreeShape { childAngle = 70f, rise = 0f, crownWidth = 0.4f };
            var seedling = TreeAging.Grow(adult, new TreeGrowth(), 1f);
            Assert.That(seedling.childAngle, Is.EqualTo(40f).Within(1f));
            Assert.That(seedling.rise, Is.EqualTo(0.4f).Within(0.01f));
            Assert.That(seedling.crownWidth, Is.EqualTo(0.7f).Within(0.01f));
        }

        [Test]
        public void YoungConiferTakesItsOwnAngleRiseAndCrownWidth()
        {
            var adult = new TreeShape { childAngle = 80f, rise = 0.1f, crownWidth = 0.36f };
            var growth = new TreeGrowth { shapeAge = 100f, youngChildAngle = 68f, youngRise = 0.15f, youngCrownWidth = 0.5f };
            var seedling = TreeAging.Grow(adult, growth, 1f);
            Assert.That(seedling.childAngle, Is.EqualTo(68f).Within(1f));
            Assert.That(seedling.rise, Is.EqualTo(0.15f).Within(0.01f));
            Assert.That(seedling.crownWidth, Is.EqualTo(0.5f).Within(0.01f));
            var grown = TreeAging.Grow(adult, growth, growth.shapeAge);
            Assert.That(grown.childAngle, Is.EqualTo(adult.childAngle).Within(Tolerance));
            Assert.That(grown.crownWidth, Is.EqualTo(adult.crownWidth).Within(Tolerance));
        }

        [Test]
        public void OldTreeKeepsItsBareStemWhenTheKindSaysSo()
        {
            var adult = new TreeShape { childStart = 0.4f };
            var dropping = new TreeGrowth { shapeAge = 50f };
            var keeping = new TreeGrowth { shapeAge = 50f, oldCrownBaseDrop = 0f };
            const float OldAge = 200f;
            Assert.That(TreeAging.Grow(adult, dropping, OldAge).childStart, Is.LessThan(adult.childStart));
            Assert.That(TreeAging.Grow(adult, keeping, OldAge).childStart, Is.EqualTo(adult.childStart).Within(Tolerance));
        }

        [Test]
        public void OldTreeWithItsOwnLimbCountGrowsMoreLimbsUpToTheLimbLimit()
        {
            var growth = new TreeGrowth { shapeAge = 50f };
            const float OldAge = 200f;
            var conifer = TreeAging.Grow(new TreeShape { limbs = ManyLimbs }, growth, OldAge);
            Assert.That(conifer.limbs, Is.GreaterThan(ManyLimbs));
            Assert.That(conifer.limbs, Is.LessThanOrEqualTo(TreeShape.MaxLimbs));
            var crowded = TreeAging.Grow(new TreeShape { limbs = TreeShape.MaxLimbs }, growth, OldAge);
            Assert.That(crowded.limbs, Is.EqualTo(TreeShape.MaxLimbs));
            // A kind that grows as many limbs as children stays within the children's limit, as before.
            var broadleaf = TreeAging.Grow(new TreeShape { children = TreeShape.MaxChildren }, growth, OldAge);
            Assert.That(broadleaf.limbs, Is.EqualTo(TreeShape.MaxChildren));
        }

        private static TreeShape Conifer() => new TreeShape
        {
            height = 26f, stemShare = 1f, childStart = 0.35f, orders = 2, limbs = ManyLimbs, children = 3, childLength = 0.4f,
            childAngle = 78f, crownWidth = 0.4f,
        };

        private static float MeanLength(TreeSkeleton skeleton, int order)
        {
            var lengths = new List<float>();
            foreach (var axis in skeleton.Axes)
            {
                if (axis.Order != order) continue;
                var length = 0f;
                for (var node = 1; node < axis.Nodes.Count; node++) length += Vector3.Distance(axis.Nodes[node - 1].Position, axis.Nodes[node].Position);
                lengths.Add(length);
            }

            return lengths.Average();
        }
    }
}
