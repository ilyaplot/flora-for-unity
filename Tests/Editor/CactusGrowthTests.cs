using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Flora.Tests
{
    public sealed class CactusGrowthTests
    {
        private const float Tolerance = 0.001f;
        // Growth walks the axis in steps of 5 cm, so a column ends within one step above its height.
        private const float AxisStep = 0.05f;
        private const float GroundSink = 0.3f;

        private static CactusShape Saguaro() => new CactusShape
        {
            height = 9f, radius = 0.3f, arms = 8, fewestArms = 3, armsFromHeight = 4f, armReach = 0.8f,
            armVariety = 0.4f, crooked = 0.03f, swell = 0.1f, ribTwist = 8f, ribUneven = 0.4f, topVariation = 0.3f
        };

        private static CactusShape OrganPipe() => new CactusShape
        {
            height = 5f, radius = 0.12f, columns = 9, columnSpread = 0.5f, columnLean = 25f, shortestColumn = 0.5f
        };

        [Test]
        public void ShapeRejectsNumbersThatCannotMakeACactus()
        {
            Assert.DoesNotThrow(new CactusShape().Validate);
            Assert.DoesNotThrow(Saguaro().Validate);
            Assert.Throws<InvalidOperationException>(new CactusShape { height = 0f }.Validate);
            Assert.Throws<InvalidOperationException>(new CactusShape { radius = 0f }.Validate);
            Assert.Throws<InvalidOperationException>(new CactusShape { ribs = 2 }.Validate);
            Assert.Throws<InvalidOperationException>(new CactusShape { columns = 0 }.Validate);
            Assert.Throws<InvalidOperationException>(new CactusShape { armLowest = 0.7f, armHighest = 0.5f }.Validate);
            Assert.Throws<InvalidOperationException>(new CactusShape { armTopLowest = 0.9f, armTopHighest = 0.6f }.Validate);
            Assert.Throws<InvalidOperationException>(new CactusShape { arms = 2, fewestArms = 3 }.Validate);
            Assert.Throws<InvalidOperationException>(new CactusShape { shortestColumn = 1.5f }.Validate);
        }

        [Test]
        public void StemRejectsAnAxisWithoutLength()
        {
            Assert.Throws<ArgumentNullException>(() => new CactusStem(null, 0.3f, 0f, 0f, 0f));
            Assert.Throws<ArgumentException>(() => new CactusStem(new[] { Vector3.zero }, 0.3f, 0f, 0f, 0f));
        }

        [Test]
        public void StemMeasuresItsAxis()
        {
            var stem = new CactusStem(new[] { Vector3.zero, Vector3.up, new Vector3(1f, 1f, 0f) }, 0.3f, 0.5f, 0f, 0f);
            Assert.That(stem.Length, Is.EqualTo(2f).Within(Tolerance));
            Assert.That(stem.LengthAt(1), Is.EqualTo(1f).Within(Tolerance));
            Assert.That(stem.Base, Is.EqualTo(Vector3.zero));
            Assert.That(stem.Top, Is.EqualTo(new Vector3(1f, 1f, 0f)));
            Assert.That(stem.TangentAt(0), Is.EqualTo(Vector3.up));
        }

        [Test]
        public void GrowthRepeatsForTheSameSeed()
        {
            var shape = Saguaro();
            var first = CactusGrowth.Grow(shape, shape.height, 7u);
            var second = CactusGrowth.Grow(shape, shape.height, 7u);
            var other = CactusGrowth.Grow(shape, shape.height, 8u);
            Assert.That(PointsOf(first), Is.EqualTo(PointsOf(second)));
            Assert.That(PointsOf(first), Is.Not.EqualTo(PointsOf(other)));
        }

        [Test]
        public void TheFirstColumnRisesFromBelowTheFootToTheCactusHeight()
        {
            foreach (var height in new[] { 3f, 6f, 9f })
            {
                var column = CactusGrowth.Grow(Saguaro(), height, 3u)[0];
                Assert.That(column.Base.y, Is.EqualTo(-GroundSink).Within(Tolerance));
                Assert.That(column.Top.y, Is.InRange(height, height + AxisStep + Tolerance));
            }
        }

        [Test]
        public void AFullGrownSaguaroHasAsManyArmsAsTheShapeAllows()
        {
            var shape = Saguaro();
            for (var seed = 1u; seed <= 20u; seed++)
            {
                var arms = CactusGrowth.Grow(shape, shape.height, seed).Count - shape.columns;
                Assert.That(arms, Is.InRange(shape.fewestArms, shape.arms));
            }
        }

        [Test]
        public void AYoungCactusHasNoArms()
        {
            var shape = Saguaro();
            var stems = CactusGrowth.Grow(shape, shape.armsFromHeight - 0.5f, 4u);
            Assert.That(stems.Count, Is.EqualTo(shape.columns));
        }

        [Test]
        public void ArmsLeaveAStemOfTheSameCactusAndAreThinnerThanItsColumn()
        {
            var shape = Saguaro();
            shape.armBranching = 1f;
            for (var seed = 1u; seed <= 10u; seed++)
            {
                var stems = CactusGrowth.Grow(shape, shape.height, seed);
                var column = stems[0];
                foreach (var arm in stems.Skip(shape.columns))
                {
                    var parents = stems.TakeWhile(stem => stem != arm);
                    Assert.That(parents.Any(parent => parent.Axis.Any(point => (point - arm.Base).sqrMagnitude < Tolerance)),
                        "An arm floats off its cactus.");
                    Assert.That(arm.Radius, Is.LessThanOrEqualTo(column.Radius * shape.armThickness + Tolerance));
                    Assert.That(arm.NeckAt, Is.GreaterThan(0f));
                    Assert.That(arm.Top.y, Is.GreaterThan(arm.Base.y));
                }
            }
        }

        [Test]
        public void OldArmsGrowArmsOfTheirOwn()
        {
            var shape = Saguaro();
            shape.armBranching = 1f;
            var stems = CactusGrowth.Grow(shape, shape.height, 5u);
            var arms = stems.Skip(shape.columns).ToList();
            var onArms = arms.Count(arm => arms.Any(other => other != arm
                && other.Axis.Any(point => (point - arm.Base).sqrMagnitude < Tolerance)));
            Assert.That(onArms * 2, Is.EqualTo(arms.Count));
        }

        [Test]
        public void ArmsDifferFromEachOther()
        {
            var shape = Saguaro();
            var arms = CactusGrowth.Grow(shape, shape.height, 6u).Skip(shape.columns).ToList();
            Assert.That(arms.Select(arm => Mathf.Round(arm.Length * 100f)).Distinct().Count(), Is.GreaterThan(1));
            Assert.That(arms.Select(arm => Mathf.Round(arm.Base.y * 100f)).Distinct().Count(), Is.GreaterThan(1));
        }

        [Test]
        public void AClusterGrowsItsColumnsFromTheGroundLeaningOutAndNoArms()
        {
            var shape = OrganPipe();
            var stems = CactusGrowth.Grow(shape, shape.height, 2u);
            Assert.That(stems.Count, Is.EqualTo(shape.columns));
            foreach (var column in stems)
            {
                Assert.That(column.Base.y, Is.EqualTo(-GroundSink).Within(Tolerance));
                Assert.That(column.Top.y, Is.InRange(shape.height * shape.shortestColumn, shape.height + AxisStep + Tolerance));
                var outAtBase = new Vector2(column.TangentAt(0).x, column.TangentAt(0).z).magnitude;
                Assert.That(outAtBase, Is.GreaterThan(Tolerance), "A cluster column stands straight up from the ground.");
                Assert.That(column.NeckAt, Is.EqualTo(0f));
            }
        }

        [Test]
        public void ACrookedStemWandersAndAStraightOneDoesNot()
        {
            var straight = new CactusShape { crooked = 0f };
            var crooked = new CactusShape { crooked = 0.05f };
            var straightColumn = CactusGrowth.Grow(straight, straight.height, 1u)[0];
            var crookedColumn = CactusGrowth.Grow(crooked, crooked.height, 1u)[0];
            Assert.That(Sideways(straightColumn), Is.LessThan(Tolerance));
            Assert.That(Sideways(crookedColumn), Is.GreaterThan(Tolerance));
            Assert.That(Sideways(crookedColumn), Is.LessThanOrEqualTo(crooked.crooked * crookedColumn.Length * 2f));
            Assert.That(crookedColumn.Base, Is.EqualTo(straightColumn.Base));
        }

        [Test]
        public void WalkTurnsUpOnceFarEnoughOut()
        {
            var axis = CactusGrowth.Walk(Vector3.zero, Vector3.right, 0.5f, 0.3f, 2f);
            Assert.That(axis[0], Is.EqualTo(Vector3.zero));
            Assert.That(axis[axis.Count - 1].y, Is.GreaterThanOrEqualTo(2f));
            var level = axis.TakeWhile(point => point.x < 0.5f).ToList();
            Assert.That(level.All(point => Mathf.Abs(point.y) < Tolerance), "The axis rose before it was far enough out.");
            var last = axis[axis.Count - 1] - axis[axis.Count - 2];
            Assert.That(last.normalized.y, Is.GreaterThan(0.99f));
        }

        private static float Sideways(CactusStem stem) =>
            stem.Axis.Max(point => new Vector2(point.x - stem.Base.x, point.z - stem.Base.z).magnitude);

        private static List<Vector3> PointsOf(List<CactusStem> stems) => stems.SelectMany(stem => stem.Axis).ToList();
    }
}
