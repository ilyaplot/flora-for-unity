using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Flora.Tests
{
    /// <summary>One kind of tree at any age: regrown, not scaled; each tree of a stand at its own age.</summary>
    public sealed class TreeAgeTests
    {
        private const float Tolerance = 0.001f;
        private const int BarkSides = 8;

        [Test]
        public void HeightGrowsWithAgeAndIsTheShapesAtItsAge()
        {
            var growth = new TreeGrowth();
            Assert.That(growth.HeightShare(growth.shapeAge), Is.EqualTo(1f).Within(Tolerance));
            var ages = new[] { 1f, 5f, 15f, 40f, 100f, 300f };
            for (var index = 1; index < ages.Length; index++)
                Assert.That(growth.HeightShare(ages[index]), Is.GreaterThan(growth.HeightShare(ages[index - 1])));
        }

        [Test]
        public void TreeAtItsShapeAgeKeepsTheShape()
        {
            var adult = new TreeShape();
            var growth = new TreeGrowth { shapeAge = 50f };
            var same = TreeAging.Grow(adult, growth, growth.shapeAge);
            Assert.That(same.height, Is.EqualTo(adult.height).Within(Tolerance));
            Assert.That(same.orders, Is.EqualTo(adult.orders));
            Assert.That(same.children, Is.EqualTo(adult.children));
            Assert.That(same, Is.Not.SameAs(adult));
        }

        [Test]
        public void SeedlingIsARodWithAFewSmallLeavesNotAShrunkTree()
        {
            var adult = new TreeShape { orders = 4, children = 5, leavesPerCluster = 14, rootFlare = 1f, litterLeaves = 100 };
            var seedling = TreeAging.Grow(adult, new TreeGrowth(), 1f);
            Assert.That(seedling.orders, Is.EqualTo(1));
            Assert.That(seedling.children, Is.LessThan(adult.children));
            Assert.That(seedling.leavesPerCluster, Is.LessThan(adult.leavesPerCluster));
            Assert.That(seedling.height, Is.LessThan(adult.height * 0.05f));
            Assert.That(seedling.rootFlare, Is.LessThan(adult.rootFlare * 0.01f));
            Assert.That(seedling.litterLeaves, Is.LessThanOrEqualTo(1));
            // Leaves shrink far less than the tree: a seedling is not the adult scaled down.
            Assert.That(seedling.leafLength / adult.leafLength, Is.GreaterThan(seedling.height / adult.height * 5f));
        }

        [Test]
        public void OldTreeHasAThickerStemLowerForksAndBiggerButtresses()
        {
            var adult = new TreeShape { rootFlare = 1f };
            var growth = new TreeGrowth { shapeAge = 50f };
            var grown = TreeAging.Grow(adult, growth, 50f);
            var old = TreeAging.Grow(adult, growth, 120f);
            Assert.That(old.height, Is.GreaterThan(grown.height));
            Assert.That(old.stemRadius / grown.stemRadius, Is.GreaterThan(old.height / grown.height));
            Assert.That(old.childStart, Is.LessThan(grown.childStart));
            Assert.That(old.rootFlare, Is.GreaterThan(grown.rootFlare));
            Assert.That(old.orders, Is.EqualTo(adult.orders));
        }

        [Test]
        public void SpraysComeWithAGrownCrownAndSaplingsBranchFromTheGround()
        {
            var adult = new TreeShape { spraysPerCluster = 2, childStart = 0.3f };
            var growth = new TreeGrowth { shapeAge = 50f };
            Assert.That(TreeAging.Grow(adult, growth, 5f).spraysPerCluster, Is.EqualTo(0));
            Assert.That(TreeAging.Grow(adult, growth, 40f).spraysPerCluster, Is.EqualTo(2));
            var sapling = TreeAging.Grow(adult, growth, 5f);
            Assert.That(sapling.childStart, Is.LessThan(adult.childStart * 0.5f));
            Assert.That(sapling.children, Is.GreaterThan(adult.children));
        }

        [Test]
        public void YoungCrownWithoutSpraysCarriesMoreSingleLeavesAndAGrownOneIsTucked()
        {
            var adult = new TreeShape { spraysPerCluster = 2, leavesPerCluster = 14 };
            var growth = new TreeGrowth { shapeAge = 50f };
            var young = TreeAging.Grow(adult, growth, 15f);
            var grown = TreeAging.Grow(adult, growth, 50f);
            Assert.That(young.spraysPerCluster, Is.EqualTo(0));
            Assert.That(young.leavesPerCluster, Is.GreaterThan(adult.leavesPerCluster));
            Assert.That(grown.leavesPerCluster, Is.EqualTo(adult.leavesPerCluster));
            Assert.That(young.crownTuck, Is.EqualTo(0f).Within(Tolerance));
            Assert.That(grown.crownTuck, Is.EqualTo(1f).Within(Tolerance));
        }

        [Test]
        public void OldCrownGrowsMoreLimbsAndSpraysButNoMoreTwigsToABranch()
        {
            var adult = new TreeShape { spraysPerCluster = 2, children = 5 };
            var growth = new TreeGrowth { shapeAge = 50f };
            var grown = TreeAging.Grow(adult, growth, 50f);
            var old = TreeAging.Grow(adult, growth, 150f);
            Assert.That(grown.limbs, Is.EqualTo(adult.children));
            Assert.That(old.limbs, Is.GreaterThan(adult.children));
            Assert.That(old.children, Is.EqualTo(adult.children));
            Assert.That(old.spraysPerCluster, Is.GreaterThan(adult.spraysPerCluster));
            Assert.That(TreeAging.Grow(new TreeShape { spraysPerCluster = 8, children = 12 }, growth, 300f).spraysPerCluster, Is.EqualTo(8));
        }

        [Test]
        public void AgeFactorsStayBetweenZeroAndOne()
        {
            var growth = new TreeGrowth();
            foreach (var age in new[] { 0.5f, 1f, 10f, 50f, 100f, 1000f })
            {
                Assert.That(TreeAging.Youth(growth, age), Is.InRange(0f, 1f));
                Assert.That(TreeAging.OldAge(growth, age), Is.InRange(0f, 1f));
                Assert.That(TreeAging.FullCrown(growth, age), Is.InRange(0f, 1f));
            }

            Assert.That(TreeAging.Youth(growth, growth.shapeAge), Is.EqualTo(0f).Within(Tolerance));
            Assert.That(TreeAging.OldAge(growth, growth.shapeAge), Is.EqualTo(0f).Within(Tolerance));
        }

        [Test]
        public void GrowRejectsNoAge()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => TreeAging.Grow(new TreeShape(), new TreeGrowth(), 0f));
            Assert.Throws<ArgumentNullException>(() => TreeAging.Grow(null, new TreeGrowth(), 1f));
            Assert.Throws<ArgumentNullException>(() => TreeAging.Grow(new TreeShape(), null, 1f));
        }

        [Test]
        public void StandSplitsTreesByNearestAgeClassAndScalesTheRest()
        {
            var growth = new TreeGrowth();
            var classes = new[] { 1f, 15f, 100f };
            Assert.That(TreeStand.NearestClass(3f, classes), Is.EqualTo(0));
            Assert.That(TreeStand.NearestClass(5f, classes), Is.EqualTo(1));
            Assert.That(TreeStand.NearestClass(60f, classes), Is.EqualTo(2));

            var trees = new[]
            {
                new FloraInstance(Vector3.zero, 0f, 1f, 1f, 0f, 0), new FloraInstance(Vector3.right, 0f, 1f, 1f, 0f, 1),
                new FloraInstance(Vector3.forward, 0f, 2f, 1f, 0f, 2),
            };
            var groves = TreeStand.ByAge(trees, new[] { 1f, 20f, 100f }, classes, growth);
            Assert.That(groves.Select(grove => grove.Count), Is.EqualTo(new[] { 1, 1, 1 }));
            Assert.That(groves[0][0].Scale, Is.EqualTo(1f).Within(Tolerance));
            Assert.That(groves[1][0].Scale, Is.EqualTo(growth.HeightShare(20f) / growth.HeightShare(15f)).Within(Tolerance));
            Assert.That(groves[2][0].Scale, Is.EqualTo(2f).Within(Tolerance));
            Assert.That(groves[1][0].Variant, Is.EqualTo(1));
        }

        [Test]
        public void StandRejectsAgesThatDoNotMatchTheTrees()
        {
            var trees = new[] { new FloraInstance(Vector3.zero, 0f, 1f, 1f, 0f, 0) };
            Assert.Throws<ArgumentException>(() => TreeStand.ByAge(trees, new[] { 1f, 2f }, new[] { 1f }, new TreeGrowth()));
            Assert.Throws<ArgumentException>(() => TreeStand.ByAge(trees, new[] { 1f }, new float[0], new TreeGrowth()));
            Assert.Throws<ArgumentOutOfRangeException>(() => TreeStand.NearestClass(0f, new[] { 1f }));
        }

        [Test]
        public void PlantedTreesKeepTheirPlaceAndWrapVariants()
        {
            var tree = new FloraInstance(new Vector3(1f, 2f, 3f), 0.5f, 1.5f, 0.9f, 0.2f, 5);
            var packed = PlantedTree.Pack(new[] { tree });
            var unpacked = PlantedTree.Unpack(packed, 4).Single();
            Assert.That(unpacked.Position, Is.EqualTo(tree.Position));
            Assert.That(unpacked.Yaw, Is.EqualTo(tree.Yaw));
            Assert.That(unpacked.Scale, Is.EqualTo(tree.Scale));
            Assert.That(unpacked.HeightScale, Is.EqualTo(tree.HeightScale));
            Assert.That(unpacked.Tint, Is.EqualTo(tree.Tint));
            Assert.That(unpacked.Variant, Is.EqualTo(1));
        }

        [Test]
        public void DrawBoxHoldsEveryTreeOfAStand()
        {
            var shape = new TreeShape();
            var trees = new[]
            {
                new FloraInstance(new Vector3(-40f, 2f, 10f), 0f, 0.7f, 1.1f, 0f, 0),
                new FloraInstance(new Vector3(35f, -3f, -60f), 1f, 1.3f, 0.9f, 0f, 1),
            };
            var box = FloraTrees.DrawBoundsOf(trees, shape, Vector3.zero);
            foreach (var tree in trees)
            {
                var reach = shape.BoundingRadius * tree.Scale * Mathf.Max(1f, tree.HeightScale);
                Assert.That(box.Contains(tree.Position + new Vector3(reach, 0f, reach) * 0.99f), Is.True);
                Assert.That(box.Contains(tree.Position - new Vector3(reach, 0f, reach) * 0.99f), Is.True);
                Assert.That(box.Contains(tree.Position + Vector3.up * shape.height * tree.Scale * tree.HeightScale), Is.True);
            }

            Assert.That(FloraTrees.DrawBoundsOf(new FloraInstance[0], shape, Vector3.one).center, Is.EqualTo(Vector3.one));
        }

        [Test]
        public void SeedlingStandsOnFlatGroundAndHasNoCollider()
        {
            var shape = TreeAging.Grow(new TreeShape(), new TreeGrowth(), 1f);
            var skeleton = new TreeSkeleton(shape, 3u);
            var tree = new FloraInstance(Vector3.zero, 0f, 1f, 1f, 0f, 0);
            Assert.That(TreeGroundCheck.TryClear(tree, skeleton, shape, _ => 0f, out _), Is.True);

            var grove = new GameObject("seedling");
            var colliders = new TreeColliders();
            try
            {
                colliders.Build(grove.transform, new[] { tree }, new[] { skeleton }, shape, BarkSides);
                Assert.That(grove.GetComponentsInChildren<Collider>(), Is.Empty);
            }
            finally
            {
                colliders.Clear();
                UnityEngine.Object.DestroyImmediate(grove);
            }
        }
    }
}
