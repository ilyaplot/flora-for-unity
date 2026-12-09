using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Flora.Tests
{
    /// <summary>Stiff rosettes: broken and dead leaves, thick leaves that do not cross, and tufts nobody walks through.</summary>
    public sealed class BushRosetteTests
    {
        private static BushShape ThickRosette(int brokenLeaves = 2, int deadLeaves = 5) => new BushShape
        {
            height = 1.7f, spread = 1.35f, leafCount = 28, leafWidth = 0.3f, widestAt = 0.2f, droop = 0.7f, cup = 0.3f,
            leafVariation = 0.55f, youngLeafWidth = 0.6f, straightness = 0.8f, thickness = 0.06f, teeth = 16,
            toothSize = 0.011f, spine = 0.07f, spineWidth = 0.009f, deadLeaves = deadLeaves, brokenLeaves = brokenLeaves,
        };

        [Test]
        public void ShapeTakesUpToEightBrokenLeaves()
        {
            Assert.DoesNotThrow(() => ThickRosette(brokenLeaves: 8).Validate());
            Assert.Throws<ArgumentOutOfRangeException>(() => ThickRosette(brokenLeaves: 9).Validate());
            Assert.Throws<ArgumentOutOfRangeException>(() => ThickRosette(brokenLeaves: -1).Validate());
        }

        [Test]
        public void NoBrokenLeavesUnlessAsked()
        {
            var leaves = BushLeafLayout.Plan(ThickRosette(brokenLeaves: 0), 1u);

            Assert.That(leaves.Count(leaf => leaf.IsBroken), Is.Zero);
        }

        [Test]
        public void BrokenLeavesAreOuterOnesBentDownToTheGround([Values(1u, 2u, 3u)] uint seed)
        {
            var shape = ThickRosette();
            var leaves = BushLeafLayout.Plan(shape, seed);
            var living = leaves.Where(leaf => !leaf.Dead).ToArray();
            var broken = living.Where(leaf => leaf.IsBroken).ToArray();

            Assert.That(broken.Length, Is.EqualTo(shape.brokenLeaves));
            Assert.That(broken.All(leaf => leaf.Openness >= 0.4f), Is.True, "only outer, older leaves break");
            foreach (var leaf in broken)
            {
                BushLeafLayout.Outline(shape, leaf, out var strip, out _, out _);
                var columns = BushLeafLayout.ColumnsOf(shape);
                var tipHeight = strip.Skip(strip.Length - columns).Max(point => point.y);
                Assert.That(tipHeight, Is.LessThan(shape.height * 0.1f), "a broken leaf's tip lies on the ground");
            }
        }

        [Test]
        public void ThickLivingLeavesDoNotCrossEachOther([Values(1u, 2u, 3u)] uint seed)
        {
            // Agave leaves are thick and stiff: one lies over another, none passes through another, broken ones included.
            var shape = ThickRosette();
            var columns = BushLeafLayout.ColumnsOf(shape);
            var strips = BushLeafLayout.Plan(shape, seed).Where(leaf => !leaf.Dead).Select(leaf =>
            {
                BushLeafLayout.Outline(shape, leaf, out var strip, out _, out _);
                return strip;
            }).ToArray();

            var crossings = new List<string>();
            for (var first = 0; first < strips.Length; first++)
            for (var second = first + 1; second < strips.Length; second++)
                if (BushLeafCrossing.Cross(strips[first], strips[second], columns)) crossings.Add($"{first}x{second}");

            Assert.That(crossings, Is.Empty);
        }

        [Test]
        public void CrossingTestAgreesWithCheckingEveryTriangle()
        {
            // The crossing test skips bands of a leaf far from the other; it must give the same answer as trying every
            // edge against every triangle, for leaves that cross and for leaves that do not.
            var shape = ThickRosette(brokenLeaves: 0, deadLeaves: 0);
            var columns = BushLeafLayout.ColumnsOf(shape);
            var leaves = BushLeafLayout.Plan(shape, 7u);
            var crossing = 0;
            var apart = 0;
            foreach (var leaf in leaves.Take(12))
            foreach (var turn in new[] { 0.05f, 0.2f, 0.6f, 1.5f })
            {
                BushLeafLayout.Outline(shape, leaf, out var first, out _, out _);
                BushLeafLayout.Outline(shape, leaf.WithYaw(leaf.Yaw + turn), out var second, out _, out _);
                var expected = EveryTriangleCrosses(first, second, columns) || EveryTriangleCrosses(second, first, columns);

                Assert.That(BushLeafCrossing.Cross(first, second, columns), Is.EqualTo(expected), $"turn {turn}");
                if (expected) crossing++;
                else apart++;
            }

            Assert.That(crossing, Is.Positive, "some pairs cross");
            Assert.That(apart, Is.Positive, "some pairs are apart");
        }

        [Test]
        public void SolidTuftsGetACapsuleEachAtLeastAsTallAsAsked()
        {
            var shape = ThickRosette();
            var parent = new GameObject("Rosettes");
            try
            {
                var tufts = new[]
                {
                    new FloraInstance(new Vector3(1f, 0f, 2f), 0f, 1f, 1f, 0f, 0),
                    new FloraInstance(new Vector3(-3f, 0.5f, 0f), 0f, 0.25f, 1f, 0f, 0),
                };
                var colliders = new BushColliders();
                colliders.Build(parent.transform, tufts, shape, 0.5f, 2.5f);

                var capsules = parent.GetComponentsInChildren<CapsuleCollider>();
                Assert.That(capsules.Length, Is.EqualTo(tufts.Length));
                for (var index = 0; index < tufts.Length; index++)
                {
                    var capsule = capsules[index];
                    Assert.That(capsule.radius, Is.EqualTo(shape.spread * tufts[index].Scale * 0.5f).Within(1e-5f));
                    Assert.That(capsule.height, Is.GreaterThanOrEqualTo(2.5f));
                    var bottom = capsule.transform.position.y - capsule.height * 0.5f;
                    Assert.That(bottom, Is.EqualTo(tufts[index].Position.y).Within(1e-4f), "the capsule stands on the ground");
                }

                colliders.Clear();
                Assert.That(parent.GetComponentsInChildren<CapsuleCollider>(), Is.Empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public void NoCollidersUnlessTuftsAreSolid()
        {
            var parent = new GameObject("Soft tufts");
            try
            {
                new BushColliders().Build(parent.transform, new[] { new FloraInstance(Vector3.zero, 0f, 1f, 1f, 0f, 0) },
                    ThickRosette(), 0f, 2.5f);

                Assert.That(parent.transform.childCount, Is.Zero);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(parent);
            }
        }

        // Every edge of one strip (along rows, along columns and across each quad) against every triangle of the other.
        private static bool EveryTriangleCrosses(Vector3[] edges, Vector3[] faces, int columns)
        {
            for (var row = 0; row + columns < edges.Length; row += columns)
            for (var column = 0; column < columns - 1; column++)
            {
                var corner = row + column;
                if (HitsAny(edges[corner], edges[corner + 1], faces, columns)
                    || HitsAny(edges[corner], edges[corner + columns], faces, columns)
                    || HitsAny(edges[corner + 1], edges[corner + columns], faces, columns)) return true;
            }

            return false;
        }

        private static bool HitsAny(Vector3 from, Vector3 to, Vector3[] faces, int columns)
        {
            for (var row = 0; row + columns < faces.Length; row += columns)
            for (var column = 0; column < columns - 1; column++)
            {
                var corner = row + column;
                var next = corner + columns;
                if (BushLeafCrossing.SegmentHitsTriangle(from, to, faces[corner], faces[corner + 1], faces[next])
                    || BushLeafCrossing.SegmentHitsTriangle(from, to, faces[corner + 1], faces[next + 1], faces[next])) return true;
            }

            return false;
        }
    }
}
