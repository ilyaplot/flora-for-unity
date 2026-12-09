using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Flora.Tests
{
    public sealed class TreeTests
    {
        private const float Tolerance = 0.001f;
        private const float BarkTile = 1.2f;

        [Test]
        public void ShapeRejectsNumbersThatCannotMakeATree()
        {
            Assert.DoesNotThrow(new TreeShape().Validate);
            Assert.Throws<ArgumentOutOfRangeException>(new TreeShape { orders = 0 }.Validate);
            Assert.Throws<ArgumentOutOfRangeException>(new TreeShape { height = 0f }.Validate);
            Assert.Throws<ArgumentOutOfRangeException>(new TreeShape { forkAtTip = 2f }.Validate);
            Assert.Throws<ArgumentOutOfRangeException>(new TreeShape { leafWidth = 0f }.Validate);
            Assert.Throws<ArgumentOutOfRangeException>(new TreeShape { limbs = -1 }.Validate);
        }

        [Test]
        public void SkeletonRepeatsForTheSameSeed()
        {
            var shape = new TreeShape();
            var first = new TreeSkeleton(shape, 5u);
            var second = new TreeSkeleton(shape, 5u);
            var other = new TreeSkeleton(shape, 6u);
            Assert.That(NodesOf(first), Is.EqualTo(NodesOf(second)));
            Assert.That(first.Clusters.Count, Is.EqualTo(second.Clusters.Count));
            Assert.That(NodesOf(first), Is.Not.EqualTo(NodesOf(other)));
        }

        [Test]
        public void EveryOrderBranchesAsTheShapeSays()
        {
            var shape = new TreeShape { stems = 2, orders = 3, children = 4 };
            var skeleton = new TreeSkeleton(shape, 3u);
            Assert.That(skeleton.Axes.Count(axis => axis.Order == 0), Is.EqualTo(2));
            Assert.That(skeleton.Axes.Count(axis => axis.Order == 1), Is.EqualTo(8));
            Assert.That(skeleton.Axes.Count(axis => axis.Order == 2), Is.EqualTo(32));
            Assert.That(skeleton.Axes.Count(axis => axis.Order == 3), Is.EqualTo(128));
        }

        [Test]
        public void LimbAndTwigDistancesTellTheWindHowFarOutAPointIs()
        {
            var skeleton = new TreeSkeleton(new TreeShape { orders = 3 }, 9u);
            foreach (var axis in skeleton.Axes)
            {
                var nodes = axis.Nodes;
                for (var index = 1; index < nodes.Count; index++)
                {
                    if (axis.Order >= 1) Assert.That(nodes[index].LimbDistance, Is.GreaterThan(nodes[index - 1].LimbDistance));
                    if (axis.Order >= 2) Assert.That(nodes[index].TwigDistance, Is.GreaterThan(nodes[index - 1].TwigDistance));
                }

                if (axis.Order == 0) Assert.That(nodes.All(node => node.LimbDistance == 0f && node.TwigDistance == 0f));
                // A twig counts from the limb it leaves, so it flicks on its own.
                if (axis.Order == 2) Assert.That(nodes[0].TwigDistance, Is.EqualTo(0f));
            }
        }

        [Test]
        public void LeavesGrowOnTheOutermostBranches()
        {
            var shape = new TreeShape { orders = 3 };
            var skeleton = new TreeSkeleton(shape, 2u);
            Assert.That(skeleton.Clusters, Is.Not.Empty);
            Assert.That(skeleton.Clusters.All(cluster => cluster.Axis.Order >= shape.orders - 1));
            Assert.That(skeleton.Openness(skeleton.CrownCentre), Is.EqualTo(0f));
            Assert.That(skeleton.Openness(skeleton.CrownCentre + Vector3.up * shape.height * 2f), Is.EqualTo(1f));
        }

        [Test]
        public void ForkAtTipPutsChildrenAndLeavesAtTheEnds()
        {
            var shape = new TreeShape { orders = 2, children = 3, forkAtTip = 1f, crooked = 0f };
            var skeleton = new TreeSkeleton(shape, 4u);
            var stemTip = skeleton.Axes.First(axis => axis.Order == 0).Nodes.Last().Position;
            foreach (var limb in skeleton.Axes.Where(axis => axis.Order == 1))
                Assert.That(Vector3.Distance(limb.Nodes[0].Position, stemTip), Is.LessThan(Tolerance));
            foreach (var cluster in skeleton.Clusters)
                Assert.That(Vector3.Distance(cluster.Node.Position, cluster.Axis.Nodes.Last().Position), Is.LessThan(Tolerance));
        }

        [Test]
        public void SeveralStemsStandApartAtTheGround()
        {
            var shape = new TreeShape { stems = 5, height = 2f, stemShare = 0.3f, childStart = 0.1f, orders = 2 };
            var stems = new TreeSkeleton(shape, 8u).Axes.Where(axis => axis.Order == 0).ToList();
            Assert.That(stems.Count, Is.EqualTo(5));
            foreach (var stem in stems) Assert.That(stem.Nodes[0].Position.y, Is.EqualTo(0f));
            var bases = stems.Select(stem => stem.Nodes[0].Position).ToList();
            for (var first = 0; first < bases.Count; first++)
            for (var second = first + 1; second < bases.Count; second++)
                Assert.That(Vector3.Distance(bases[first], bases[second]), Is.GreaterThan(Tolerance));
        }

        [Test]
        public void MeshHasOnePartPerVariantAndLevelAndCoarserLevelsAreLighter()
        {
            var shape = new TreeShape();
            var builder = new TreeMeshBuilder();
            var details = new[] { new TreeDetail(8, 0f, 1), new TreeDetail(4, 0.045f, 4) };
            const int variants = 2;
            for (var variant = 0; variant < variants; variant++)
            {
                var skeleton = new TreeSkeleton(shape, (uint)variant + 1u);
                foreach (var detail in details) builder.AddTree(skeleton, shape, detail, BarkTile);
                builder.AddEmptyLevel();
            }

            var bark = builder.BuildBark("bark");
            var leaves = builder.BuildLeaves("leaves");
            try
            {
                const int levels = 3;
                Assert.That(bark.subMeshCount, Is.EqualTo(variants * levels));
                Assert.That(leaves.subMeshCount, Is.EqualTo(variants * levels));
                for (var variant = 0; variant < variants; variant++)
                {
                    var fine = variant * levels;
                    Assert.That(bark.GetIndexCount(fine + 1), Is.LessThan(bark.GetIndexCount(fine)));
                    Assert.That(leaves.GetIndexCount(fine + 1), Is.LessThan(leaves.GetIndexCount(fine)));
                    Assert.That(bark.GetIndexCount(fine + 2), Is.EqualTo(0));
                    Assert.That(leaves.GetIndexCount(fine + 2), Is.EqualTo(0));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(bark);
                UnityEngine.Object.DestroyImmediate(leaves);
            }
        }

        [Test]
        public void FarPictureFrameHoldsThePlantSeenFromAnySide()
        {
            var bounds = new Bounds(new Vector3(1f, 5f, -2f), new Vector3(4f, 10f, 6f));
            var box = FloraImpostorBaker.FrameBox(bounds);
            Assert.That(box.width, Is.EqualTo(box.height).Within(Tolerance));
            Assert.That(box.center.x, Is.EqualTo(0f).Within(Tolerance));
            var reach = new Vector2(Mathf.Max(Mathf.Abs(bounds.min.x), bounds.max.x), Mathf.Max(Mathf.Abs(bounds.min.z), bounds.max.z)).magnitude;
            Assert.That(box.width * 0.5f, Is.GreaterThanOrEqualTo(reach - Tolerance));
            Assert.That(box.yMin, Is.LessThanOrEqualTo(Mathf.Min(0f, bounds.min.y)));
            Assert.That(box.yMax, Is.GreaterThanOrEqualTo(bounds.max.y - Tolerance));
        }

        [Test]
        public void TuckedCrownKeepsItsTwigsShorter()
        {
            float TwigLength(TreeSkeleton skeleton) => skeleton.Axes.Where(axis => axis.Order >= 2)
                .Sum(axis => Vector3.Distance(axis.Nodes[0].Position, axis.Nodes[axis.Nodes.Count - 1].Position));
            var loose = new TreeSkeleton(new TreeShape { crownTuck = 0f }, 2u);
            var tucked = new TreeSkeleton(new TreeShape { crownTuck = 1f }, 2u);
            Assert.That(TwigLength(tucked), Is.LessThan(TwigLength(loose)));
        }

        [Test]
        public void TuckedCrownKeepsItsLimbsInsideANarrowCrown()
        {
            float LimbLength(TreeSkeleton skeleton) => skeleton.Axes.Where(axis => axis.Order == 1)
                .Sum(axis => Vector3.Distance(axis.Nodes[0].Position, axis.Nodes[axis.Nodes.Count - 1].Position));
            var loose = new TreeSkeleton(new TreeShape { crownWidth = 0.2f, orders = 1, crownTuck = 0f }, 2u);
            var tucked = new TreeSkeleton(new TreeShape { crownWidth = 0.2f, orders = 1, crownTuck = 1f }, 2u);
            Assert.That(LimbLength(tucked), Is.LessThan(LimbLength(loose)));
        }

        [Test]
        public void StemGrowsItsOwnNumberOfLimbs()
        {
            var many = new TreeSkeleton(new TreeShape { children = 3, limbs = 8, orders = 2 }, 2u);
            Assert.That(many.Axes.Count(axis => axis.Order == 1), Is.EqualTo(8));
            Assert.That(many.Axes.Count(axis => axis.Order == 2), Is.EqualTo(8 * 3));
            var same = new TreeSkeleton(new TreeShape { children = 3, limbs = 0, orders = 1 }, 2u);
            Assert.That(same.Axes.Count(axis => axis.Order == 1), Is.EqualTo(3));
        }

        [Test]
        public void LeafAndSprayCellsLieInTheirOwnPartsOfTheTexture()
        {
            var shape = new TreeShape
            {
                leafAtlasArea = new Rect(0f, 0f, 0.5f, 1f), leafAtlasColumns = 3, leafAtlasRows = 2,
                sprayAtlasArea = new Rect(0.5f, 0f, 0.5f, 1f), sprayAtlasColumns = 2, sprayAtlasRows = 2,
            };
            var firstLeaf = shape.LeafCell(0);
            Assert.That(firstLeaf.x, Is.EqualTo(0f).Within(Tolerance));
            Assert.That(firstLeaf.y, Is.EqualTo(0.5f).Within(Tolerance));
            Assert.That(firstLeaf.width, Is.EqualTo(0.5f / 3f).Within(Tolerance));
            var lastSpray = shape.SprayCell(3);
            Assert.That(lastSpray.x, Is.EqualTo(0.75f).Within(Tolerance));
            Assert.That(lastSpray.y, Is.EqualTo(0f).Within(Tolerance));
            Assert.That(shape.SprayCell(4), Is.EqualTo(shape.SprayCell(0)));
        }

        [Test]
        public void SpraysAddTwoTrianglesEachAtEveryLevel()
        {
            var bare = new TreeShape();
            var sprayed = new TreeShape { spraysPerCluster = 2 };
            var skeleton = new TreeSkeleton(bare, 4u);
            var details = new[] { new TreeDetail(8, 0f, 1), new TreeDetail(4, 0.045f, 4) };
            var trianglesPerSpray = 2;
            foreach (var detail in details)
            {
                var plain = new TreeMeshBuilder();
                plain.AddTree(skeleton, bare, detail, BarkTile);
                var withSprays = new TreeMeshBuilder();
                withSprays.AddTree(skeleton, sprayed, detail, BarkTile);
                var plainLeaves = plain.BuildLeaves("plain");
                var sprayLeaves = withSprays.BuildLeaves("sprays");
                try
                {
                    var added = (sprayLeaves.GetIndexCount(0) - plainLeaves.GetIndexCount(0)) / 3;
                    Assert.That(added, Is.EqualTo(skeleton.Clusters.Count * sprayed.spraysPerCluster * trianglesPerSpray));
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(plainLeaves);
                    UnityEngine.Object.DestroyImmediate(sprayLeaves);
                }
            }
        }

        private static Vector3[] NodesOf(TreeSkeleton skeleton) =>
            skeleton.Axes.SelectMany(axis => axis.Nodes).Select(node => node.Position).ToArray();
    }
}
