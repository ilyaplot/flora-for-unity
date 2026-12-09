using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Flora.Tests
{
    /// <summary>Grass tufts on the bush code: hundreds of thin blades, flower spikes on stems and per-kind detail levels.</summary>
    public sealed class BushGrassTests
    {
        private static BushShape GrassShape(int spikes = 12) => new BushShape
        {
            height = 0.8f,
            spread = 0.45f,
            leafCount = 240,
            leafWidth = 0.005f,
            widestAt = 0.25f,
            droop = 0.6f,
            edgeWaveHeight = 0f,
            edgeWaves = 0f,
            cup = 0.3f,
            leafVariation = 0.85f,
            untangle = false,
            spikes = new BushSpikes { count = spikes, height = 1.4f, spread = 0.55f, headLength = 0.4f, headWidth = 0.008f, stemWidth = 0.0025f, lean = 0.6f }
        };

        [Test]
        public void SpikesStandAboveTheBlades()
        {
            var shape = GrassShape();
            var (blades, spikes) = BuildAndSplit(shape, new BushDetail(6, 2, 1, 1f));
            Assert.That(spikes.Count, Is.EqualTo(shape.spikes.count * 6 * 2), "every spike is built at a level that keeps spikes");
            Assert.That(spikes.Max(point => point.y), Is.GreaterThan(shape.height * 1.1f), "the spikes rise above the tuft");
            Assert.That(spikes.Max(point => point.y), Is.LessThanOrEqualTo(shape.height * shape.spikes.height * 1.25f));
            Assert.That(blades.Max(point => point.y), Is.LessThanOrEqualTo(shape.height * 1.25f + shape.cup));
            Assert.That(shape.BoundingRadius, Is.GreaterThanOrEqualTo(shape.height * shape.spikes.height), "culling reaches the spike tops");
        }

        [Test]
        public void LevelWithoutSpikesLeavesThemOut()
        {
            var (blades, spikes) = BuildAndSplit(GrassShape(), new BushDetail(3, 2, 6, 5f, spikes: false));
            Assert.That(spikes, Is.Empty);
            Assert.That(blades.Count, Is.EqualTo(240 / 6 * 3 * 2));
        }

        [Test]
        public void TuftWithoutSpikesBuildsNoSpikes()
        {
            var shape = GrassShape(0);
            Assert.That(shape.HasSpikes, Is.False);
            Assert.That(shape.BoundingRadius, Is.EqualTo(Mathf.Max(shape.height, shape.spread)));
            var (_, spikes) = BuildAndSplit(shape, new BushDetail(4, 2, 1, 1f));
            Assert.That(spikes, Is.Empty);
        }

        [Test]
        public void SpikeIsABareStemWithANarrowHeadOnTop()
        {
            var shape = GrassShape();
            var stem = shape.spikes.StemShape(shape);
            Assert.That(stem.height, Is.EqualTo(shape.height * shape.spikes.height).Within(1e-5f));
            Assert.That(stem.spread, Is.EqualTo(shape.spread * shape.spikes.spread).Within(1e-5f));
            Assert.That(stem.stalk, Is.EqualTo(1f - shape.spikes.headLength).Within(1e-5f));
            Assert.That(stem.stalkWidth, Is.EqualTo(shape.spikes.stemWidth));
            Assert.That(stem.leafWidth, Is.EqualTo(shape.spikes.headWidth));
            Assert.That(stem.untangle, Is.False);
            Assert.DoesNotThrow(stem.Validate);
            var whole = new BushSpikes { count = 3, headLength = 1f };
            Assert.That(whole.StemShape(shape).stalk, Is.EqualTo(0f), "a spike that is all head has no bare stem");
        }

        [Test]
        public void SpikesRejectNumbersThatCannotMakeThem()
        {
            var shapes = new List<Action<BushSpikes>>
            {
                spikes => spikes.count = -1,
                spikes => spikes.height = 0.1f,
                spikes => spikes.spread = 0f,
                spikes => spikes.headLength = 0.05f,
                spikes => spikes.headWidth = 0f,
                spikes => spikes.stemWidth = 0f,
                spikes => spikes.lean = 1.5f
            };
            foreach (var breakIt in shapes)
            {
                var shape = GrassShape();
                breakIt(shape.spikes);
                Assert.Throws<ArgumentOutOfRangeException>(shape.Validate);
            }
        }

        [Test]
        public void HundredsOfBladesAreLaidOutQuicklyWithoutUntangling()
        {
            var shape = GrassShape();
            var clock = Stopwatch.StartNew();
            var plans = BushLeafLayout.Plan(shape, 5u);
            clock.Stop();
            Assert.That(plans.Length, Is.EqualTo(shape.leafCount + shape.spikes.count));
            Assert.That(plans.Count(plan => plan.IsSpike), Is.EqualTo(shape.spikes.count));
            Assert.That(plans.Take(shape.leafCount).Any(plan => plan.IsSpike), Is.False, "blades come first, spikes after");
            Assert.That(clock.ElapsedMilliseconds, Is.LessThan(500), "untangling is off, so laying out a grass tuft is instant");
            Assert.That(plans.Where(plan => plan.IsSpike).All(plan => plan.Openness <= shape.spikes.lean), Is.True);
        }

        [Test]
        public void SameSeedGivesTheSameGrassTuft()
        {
            var first = BushLeafLayout.Plan(GrassShape(), 9u);
            var second = BushLeafLayout.Plan(GrassShape(), 9u);
            for (var index = 0; index < first.Length; index++)
            {
                Assert.That(second[index].Yaw, Is.EqualTo(first[index].Yaw));
                Assert.That(second[index].IsSpike, Is.EqualTo(first[index].IsSpike));
            }
        }

        [Test]
        public void LeavesDeadLeavesAndSpikesEachHaveTheirOwnMark()
        {
            var shape = GrassShape(4);
            shape.deadLeaves = 6;
            var builder = new BushMeshBuilder();
            builder.AddTuft(shape, 3u, new BushDetail(5, 2, 1, 1f));
            var mesh = builder.Build("parts test");
            try
            {
                var positions = mesh.vertices;
                var colors = mesh.colors;
                int CountOf(float part) => colors.Count(color => Mathf.Abs(color.a - part) < 0.01f);
                Assert.That(CountOf(BushMeshBuilder.LivingLeafPart), Is.EqualTo(shape.leafCount * 5 * 2));
                Assert.That(CountOf(BushMeshBuilder.DeadLeafPart), Is.EqualTo(6 * 5 * 2));
                Assert.That(CountOf(BushMeshBuilder.FlowerSpikePart), Is.EqualTo(4 * 5 * 2));
                Assert.That(CountOf(BushMeshBuilder.ThornPart), Is.Zero, "grass has no teeth");
                var dead = Enumerable.Range(0, positions.Length).Where(index => Mathf.Abs(colors[index].a - BushMeshBuilder.DeadLeafPart) < 0.01f)
                    .Select(index => positions[index]).ToList();
                Assert.That(dead.Max(point => point.y), Is.LessThan(shape.height * 0.2f), "dead blades lie low");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mesh);
            }

            var broken = GrassShape(0);
            broken.deadLeaves = 13;
            Assert.Throws<ArgumentOutOfRangeException>(broken.Validate);
        }

        [Test]
        public void DefaultLevelsAreTheRosetteDetail()
        {
            var details = new BushLevels().ToDetails();
            Assert.That(details.Length, Is.EqualTo(BushLevels.Count));
            AssertDetail(details[0], 20, 5, 1, 1f);
            AssertDetail(details[1], 10, 3, 1, 1f);
            AssertDetail(details[2], 4, 3, 2, 1.35f);
            AssertDetail(details[3], 4, 2, 2, 1.8f);
            Assert.That(details.All(detail => detail.Spikes), Is.True);
        }

        [Test]
        public void LevelCarriesItsNumbersIntoTheDetail()
        {
            var detail = new BushLevel(5, 2, 3, 2.5f, false).ToDetail();
            AssertDetail(detail, 5, 2, 3, 2.5f);
            Assert.That(detail.Spikes, Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => new BushLevel(1, 2, 1, 1f, true).ToDetail());
        }

        private static void AssertDetail(BushDetail detail, int rows, int columns, int leafStep, float widthBoost)
        {
            Assert.That(detail.Rows, Is.EqualTo(rows));
            Assert.That(detail.Columns, Is.EqualTo(columns));
            Assert.That(detail.LeafStep, Is.EqualTo(leafStep));
            Assert.That(detail.WidthBoost, Is.EqualTo(widthBoost).Within(1e-5f));
        }

        /// <summary>Builds one tuft and splits its vertices into blades (alpha 1) and spikes (alpha 0).</summary>
        private static (List<Vector3> blades, List<Vector3> spikes) BuildAndSplit(BushShape shape, BushDetail detail)
        {
            var builder = new BushMeshBuilder();
            builder.AddTuft(shape, 3u, detail);
            var mesh = builder.Build("grass test");
            try
            {
                var positions = mesh.vertices;
                var colors = mesh.colors;
                var blades = new List<Vector3>();
                var spikes = new List<Vector3>();
                for (var index = 0; index < positions.Length; index++)
                    (Mathf.Abs(colors[index].a - BushMeshBuilder.FlowerSpikePart) < 0.01f ? spikes : blades).Add(positions[index]);
                return (blades, spikes);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mesh);
            }
        }
    }
}
