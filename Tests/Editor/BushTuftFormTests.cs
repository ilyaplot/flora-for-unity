using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Flora.Tests
{
    /// <summary>
    /// A dense dome of fine blades: how blades leave the base (outward, crown, rise), arch over (arch) and curve sideways
    /// (sweep), the order far tufts drop blades in, and that the shader's tuft-shape and level-of-detail numbers leave
    /// other kinds as they were.
    /// </summary>
    public sealed class BushTuftFormTests
    {
        private const float Tolerance = 1e-4f;

        private static BushShape DomeShape() => new BushShape
        {
            height = 0.5f,
            spread = 0.6f,
            leafCount = 200,
            leafWidth = 0.011f,
            widestAt = 0.6f,
            droop = 0.85f,
            edgeWaveHeight = 0f,
            edgeWaves = 0f,
            cup = 0.3f,
            leafVariation = 0.3f,
            untangle = false,
            outward = 0.5f,
            arch = 0.85f,
            crown = 0.3f,
            sweep = 70f
        };

        [Test]
        public void RisingBladesGoStraightUpFromTheBaseAndComeDownToTheirTips()
        {
            var shape = DomeShape();
            shape.rise = 1f;
            var spine = BushLeafSpine.Plan(shape, Vector3.right, 1f, 1f);
            Assert.That(spine.TangentAt(0f).normalized.y, Is.GreaterThan(0.99f), "the blade leaves its base straight up");
            Assert.That(spine.TangentAt(1f).normalized.y, Is.LessThan(-0.99f), "and comes down to its tip from above");

            shape.rise = 0f;
            var leaning = BushLeafSpine.Plan(shape, Vector3.right, 1f, 1f);
            Assert.That(leaning.TangentAt(0f).normalized.x, Is.GreaterThan(0.2f), "without rise it heads out at once");
        }

        [Test]
        public void WithoutRiseABladeKeepsItsOneEvenBend()
        {
            var shape = DomeShape();
            foreach (var openness in new[] { 0f, 0.4f, 1f })
            {
                var spine = BushLeafSpine.Plan(shape, Vector3.forward, openness, 1f, 0.5f);
                var expected = (spine.TangentAt(0f) + spine.TangentAt(1f)) * 0.5f;
                Assert.That(Vector3.Distance(spine.TangentAt(0.5f), expected), Is.LessThan(Tolerance),
                    "the arc is the same single bend as before rise existed: its direction turns evenly");
            }
        }

        [Test]
        public void CrownSetsWhereOuterBladesLeaveTheBase()
        {
            var shape = DomeShape();
            var outer = BushLeafSpine.Plan(shape, Vector3.right, 1f, 1f);
            Assert.That(outer.PointAt(0f).x, Is.EqualTo(shape.spread * shape.crown).Within(Tolerance));
            var inner = BushLeafSpine.Plan(shape, Vector3.right, 0f, 1f);
            Assert.That(inner.PointAt(0f).x, Is.EqualTo(shape.spread * BushShape.DefaultCrown).Within(Tolerance));
        }

        [Test]
        public void SweepTurnsTheTipSideways()
        {
            var shape = DomeShape();
            var tip = BushLeafSpine.Plan(shape, Vector3.right, 1f, 1f, 1f).PointAt(1f);
            Assert.That(Mathf.Atan2(tip.z, tip.x) * Mathf.Rad2Deg, Is.EqualTo(shape.sweep).Within(0.01f).Or.EqualTo(-shape.sweep).Within(0.01f));
            var straight = BushLeafSpine.Plan(shape, Vector3.right, 1f, 1f).PointAt(1f);
            Assert.That(straight.z, Is.EqualTo(0f).Within(Tolerance), "a blade with no side does not turn");
        }

        [Test]
        public void ArchLiftsOuterBladesHigher()
        {
            var low = DomeShape();
            low.arch = 0.4f;
            var high = DomeShape();
            high.arch = 1.6f;
            var lowTop = Peak(BushLeafSpine.Plan(low, Vector3.right, 1f, 1f));
            var highTop = Peak(BushLeafSpine.Plan(high, Vector3.right, 1f, 1f));
            Assert.That(highTop, Is.GreaterThan(lowTop * 1.5f));
        }

        [Test]
        public void OutwardOpensMostBladesLikeAFountain()
        {
            Assert.That(BushLeafLayout.Outward(0.5f, 0f), Is.EqualTo(0.5f).Within(Tolerance), "0 leaves the spread even");
            Assert.That(BushLeafLayout.Outward(0.5f, 1f), Is.GreaterThan(0.9f));
            Assert.That(BushLeafLayout.Outward(0f, 1f), Is.EqualTo(0f).Within(Tolerance));
            Assert.That(BushLeafLayout.Outward(1f, 1f), Is.EqualTo(1f).Within(Tolerance));
        }

        [Test]
        public void FormNumbersOutsideTheirRangeAreRejected()
        {
            var cases = new List<Action<BushShape>>
            {
                shape => shape.rise = 1.5f,
                shape => shape.rise = -0.1f,
                shape => shape.outward = 1.2f,
                shape => shape.arch = 0.1f,
                shape => shape.arch = 2.5f,
                shape => shape.crown = 0.01f,
                shape => shape.crown = 0.6f,
                shape => shape.sweep = 95f
            };
            foreach (var breakShape in cases)
            {
                var shape = DomeShape();
                breakShape(shape);
                Assert.Throws<ArgumentOutOfRangeException>(shape.Validate);
            }

            Assert.DoesNotThrow(DomeShape().Validate);
        }

        [Test]
        public void DropOrderIsEveryBladeOnceAndItsFirstBladesSpanTheTuft()
        {
            const int count = 100;
            var ranks = BushLodOrder.Ranks(count);
            Assert.That(ranks.OrderBy(rank => rank), Is.EqualTo(Enumerable.Range(0, count)));
            var firstQuarter = Enumerable.Range(0, count).Where(index => ranks[index] < count / 4).ToList();
            Assert.That(firstQuarter.Min(), Is.LessThan(count / 10), "the first blades reach the upright middle");
            Assert.That(firstQuarter.Max(), Is.GreaterThan(count * 9 / 10), "and the spread rim");
            var widestGap = firstQuarter.Zip(firstQuarter.Skip(1), (first, second) => second - first).Max();
            Assert.That(widestGap, Is.LessThanOrEqualTo(8), "evenly, with no part of the tuft left out");
        }

        [Test]
        public void LevelHoldsOnlyTheFirstBladesInTheDropOrder()
        {
            var shape = DomeShape();
            var all = VertexCount(shape, new BushDetail(4, 2, 1, 1f));
            var quarter = VertexCount(shape, new BushDetail(4, 2, 1, 1f, true, 0.25f));
            Assert.That(quarter, Is.EqualTo(all / 4));
            Assert.That(new BushDetail(4, 2, 1, 1f, true, 0.001f).KeptOf(shape.leafCount), Is.EqualTo(1), "never no blades");
            Assert.That(new BushDetail(4, 2, 1, 1f, true, 0.33f).KeptOf(10), Is.EqualTo(4), "rounded up, as the shader does");
            Assert.Throws<ArgumentOutOfRangeException>(() => new BushDetail(4, 2, 1, 1f, true, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new BushDetail(4, 2, 1, 1f, true, 1.1f));
            Assert.That(new BushLevel(4, 2, 1, 1f, true) { keep = 0.5f }.ToDetail().Keep, Is.EqualTo(0.5f));
        }

        [Test]
        public void EveryVertexCarriesItsWayToTheMidribAndItsBladesPlaceInTheDropOrder()
        {
            var shape = DomeShape();
            var builder = new BushMeshBuilder();
            builder.AddTuft(shape, 3u, new BushDetail(4, 2, 1, 1f));
            var mesh = builder.Build("lod data test");
            try
            {
                var lodData = new List<Vector4>();
                mesh.GetUVs(2, lodData);
                Assert.That(lodData.Count, Is.EqualTo(mesh.vertexCount));
                var places = lodData.Select(data => data.w).Distinct().OrderBy(place => place).ToList();
                Assert.That(places, Is.EqualTo(Enumerable.Range(0, shape.leafCount).Select(place => (float)place)));
                Assert.That(lodData.Max(data => new Vector3(data.x, data.y, data.z).magnitude), Is.LessThanOrEqualTo(shape.leafWidth),
                    "a vertex is at most half a blade's width from its midrib");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void PlannedLeavesCountsBladesFallenBladesAndSpikes()
        {
            var shape = DomeShape();
            Assert.That(shape.PlannedLeaves, Is.EqualTo(shape.leafCount));
            shape.litter = new BushLitter { count = 5, reach = 1.2f, height = 0.2f };
            shape.spikes = new BushSpikes { count = 7, height = 1.4f, spread = 0.5f, headLength = 0.4f, headWidth = 0.008f, stemWidth = 0.0025f, lean = 0.6f };
            Assert.That(shape.PlannedLeaves, Is.EqualTo(shape.leafCount + 5 + 7));
        }

        [Test]
        public void ShaderTuftShapeAndThinningAreOffByDefault()
        {
            var shader = Shader.Find("Flora/Bush");
            Assert.That(shader, Is.Not.Null);
            foreach (var property in new[] { "_TuftLean", "_TuftLobes", "_TuftFlatTop", "_LodgedShare" })
                Assert.That(DefaultOf(shader, property), Is.EqualTo(0f), property + " leaves other kinds as they were");
            Assert.That(DefaultOf(shader, "_LodLeastShare"), Is.EqualTo(1f), "far tufts of other kinds keep all their leaves");
        }

        private static float DefaultOf(Shader shader, string property) =>
            shader.GetPropertyDefaultFloatValue(shader.FindPropertyIndex(property));

        private static float Peak(BushLeafSpine spine) =>
            Enumerable.Range(0, 21).Max(step => spine.PointAt(step / 20f).y);

        private static int VertexCount(BushShape shape, BushDetail detail)
        {
            var builder = new BushMeshBuilder();
            builder.AddTuft(shape, 3u, detail);
            var mesh = builder.Build("keep test");
            try
            {
                return mesh.vertexCount;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mesh);
            }
        }
    }
}
