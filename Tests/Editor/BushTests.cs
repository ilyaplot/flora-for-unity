using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Flora.Tests
{
    public sealed class BushTests
    {
        private static readonly Rect Area = new Rect(-10f, -10f, 20f, 20f);

        [Test]
        public void RandomRepeatsForTheSameSeed()
        {
            var first = new FloraRandom(42u);
            var second = new FloraRandom(42u);
            for (var step = 0; step < 100; step++) Assert.That(first.NextUInt(), Is.EqualTo(second.NextUInt()));
            var zero = new FloraRandom(0u);
            Assert.That(zero.NextUInt(), Is.Not.EqualTo(0u), "Seed zero would stick at zero for ever.");
        }

        [Test]
        public void RandomStaysInsideItsRange()
        {
            var random = new FloraRandom(7u);
            for (var step = 0; step < 1000; step++)
            {
                Assert.That(random.Value(), Is.GreaterThanOrEqualTo(0f).And.LessThan(1f));
                Assert.That(random.Index(3), Is.InRange(0, 2));
            }

            Assert.Throws<ArgumentOutOfRangeException>(() => random.Index(0));
        }

        [Test]
        public void ScatterGivesTheSameTuftsForTheSameSeed()
        {
            var settings = new BushScatterSettings();
            var first = BushScatter.Scatter(Area, settings, 4, 11u, _ => 0f, _ => 1f);
            var second = BushScatter.Scatter(Area, settings, 4, 11u, _ => 0f, _ => 1f);
            Assert.That(first.Count, Is.GreaterThan(0));
            Assert.That(second.Count, Is.EqualTo(first.Count));
            for (var index = 0; index < first.Count; index++) Assert.That(second[index].Position, Is.EqualTo(first[index].Position));
        }

        [Test]
        public void ScatterKeepsGroupsTogetherAndApart()
        {
            var settings = new BushScatterSettings { groupCount = 1, minTufts = 6, maxTufts = 6, groupRadius = 1.5f, spacing = 0.4f };
            var tufts = BushScatter.Scatter(Area, settings, 2, 3u, point => point.x * 0.1f, _ => 1f);
            Assert.That(tufts.Count, Is.InRange(2, 6));
            foreach (var tuft in tufts)
            {
                Assert.That(tuft.Position.y, Is.EqualTo(tuft.Position.x * 0.1f).Within(1e-5f), "Tufts stand on the ground.");
                Assert.That(tuft.Variant, Is.LessThan(2u));
                foreach (var other in tufts)
                {
                    var distance = Vector3.Distance(tuft.Position, other.Position);
                    if (distance > 0f) Assert.That(distance, Is.GreaterThanOrEqualTo(0.4f - 1e-4f).And.LessThanOrEqualTo(3f + 1e-4f));
                }
            }
        }

        [Test]
        public void ScatterGrowsNothingWhereChanceIsZero()
        {
            var tufts = BushScatter.Scatter(Area, new BushScatterSettings(), 1, 5u, _ => 0f, _ => 0f);
            Assert.That(tufts, Is.Empty);
        }

        [Test]
        public void ScatterTakesRangesInEitherOrder()
        {
            // A "from" slider dragged past its "to" must not break the tufts: from 4 to 2 is the same as from 2 to 4.
            var settings = new BushScatterSettings
            {
                groupCount = 1, minTufts = 4, maxTufts = 2, spacing = 0f, minScale = 1.2f, maxScale = 0.8f, rimShrink = 0f
            };
            var tufts = BushScatter.Scatter(Area, settings, 1, 3u, _ => 0f, _ => 1f);

            Assert.That(tufts.Count, Is.InRange(2, 4));
            foreach (var tuft in tufts) Assert.That(tuft.Scale, Is.InRange(0.8f, 1.2f));
            Assert.That(settings.LargestScale, Is.EqualTo(1.2f));
        }

        [Test]
        public void ScatterNeedsATuftVariant()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => BushScatter.Scatter(Area, new BushScatterSettings(), 0, 1u, _ => 0f, _ => 1f));
        }

        [Test]
        public void BushesStayOnScreenWhenARebuildFails()
        {
            var holder = new GameObject("bushes");
            try
            {
                var bushes = holder.AddComponent<FloraBushes>();
                var found = new List<int>();
                bushes.Rebuild();
                bushes.Overlap(Vector3.zero, 1f, found);
                var count = bushes.Tufts.Count;
                Assume.That(count, Is.GreaterThan(0));
                Assume.That(bushes.IsDrawing, Is.True, "needs compute shaders");

                bushes.Shape.leafCount = 1;
                bushes.Rebuild();
                Assert.Throws<ArgumentOutOfRangeException>(() => bushes.Overlap(Vector3.zero, 1f, found));

                Assert.That(bushes.IsDrawing, Is.True);
                Assert.That(bushes.Tufts.Count, Is.EqualTo(count));
                found.Clear();
                bushes.Overlap(bushes.Tufts[0].Position, 1f, found);
                Assert.That(found, Is.Not.Empty);
                foreach (var index in found) Assert.That(index, Is.LessThan(count));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        [Test]
        public void GridFindsOnlyTuftsWithinReach()
        {
            var tufts = new List<BushInstance>
            {
                new BushInstance(new Vector3(0f, 0f, 0f), 0f, 1f, 1f, 0f, 0),
                new BushInstance(new Vector3(1f, 0f, 0f), 0f, 1f, 1f, 0f, 0),
                new BushInstance(new Vector3(10f, 0f, 10f), 0f, 2f, 1f, 0f, 0),
            };
            var grid = new BushGrid(tufts, 0.5f);
            var found = new List<int>();
            Assert.That(grid.Overlap(new Vector3(0.2f, 5f, 0f), 0.1f, found), Is.EqualTo(1));
            Assert.That(found, Is.EquivalentTo(new[] { 0 }));
            found.Clear();
            Assert.That(grid.Overlap(new Vector3(0.5f, 0f, 0f), 0.1f, found), Is.EqualTo(2));
            found.Clear();
            Assert.That(grid.Overlap(new Vector3(10.9f, 0f, 10f), 0.05f, found), Is.EqualTo(1), "A bigger tuft reaches further.");
            Assert.That(grid.RadiusOf(2), Is.EqualTo(1f));
        }

        [Test]
        public void ShapeRejectsNumbersThatCannotMakeATuft()
        {
            Assert.DoesNotThrow(() => new BushShape().Validate());
            Assert.Throws<ArgumentOutOfRangeException>(() => new BushShape { leafCount = 1 }.Validate());
            Assert.Throws<ArgumentOutOfRangeException>(() => new BushShape { droop = 2f }.Validate());
        }

        [Test]
        public void LeafIsNarrowAtTheBaseWidestInTheMiddleAndPointedAtTheTip()
        {
            Assert.That(BushMeshBuilder.WidthAt(0f, 0.6f), Is.LessThan(0.2f));
            Assert.That(BushMeshBuilder.WidthAt(0.6f, 0.6f), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(BushMeshBuilder.WidthAt(1f, 0.6f), Is.EqualTo(0f).Within(1e-5f));
        }

        [Test]
        public void BuilderMakesOneSubmeshPerTuftAndDetailWithinTheShape()
        {
            var shape = new BushShape();
            var builder = new BushMeshBuilder();
            builder.AddTuft(shape, 1u, new BushDetail(8, 3, 1, 1f));
            builder.AddTuft(shape, 1u, new BushDetail(4, 2, 2, 1.3f));
            var mesh = builder.Build("test");
            try
            {
                Assert.That(mesh.subMeshCount, Is.EqualTo(2));
                Assert.That(mesh.GetIndexCount(0), Is.EqualTo((uint)(shape.leafCount * 7 * 2 * 6)));
                Assert.That(mesh.GetIndexCount(1), Is.EqualTo((uint)(shape.leafCount / 2 * 3 * 1 * 6)));
                Assert.That(mesh.bounds.max.y, Is.LessThanOrEqualTo(shape.height * 1.2f + shape.cup + 0.05f));
                Assert.That(mesh.bounds.min.y, Is.GreaterThan(-0.1f));
                Assert.That(Mathf.Max(mesh.bounds.max.x, mesh.bounds.max.z), Is.LessThanOrEqualTo(shape.spread * 1.3f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void BuilderNeedsATuftBeforeBuilding()
        {
            Assert.Throws<InvalidOperationException>(() => new BushMeshBuilder().Build("empty"));
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new BushDetail(1, 3, 1, 1f));
        }
    }
}
