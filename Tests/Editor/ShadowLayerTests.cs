using NUnit.Framework;
using UnityEngine;

namespace Flora.Tests
{
    public sealed class ShadowLayerTests
    {
        private const float ShadowDistance = 160f;

        [Test]
        public void HighSunAddsAShortShadowToTheShadowDistance()
        {
            var steep = new Vector3(1f, -1f, 0f).normalized;

            Assert.That(FloraShadowReach.Around(ShadowDistance, 15f, steep), Is.EqualTo(175f).Within(1e-3f));
        }

        [Test]
        public void SunStraightDownAddsNothing()
        {
            Assert.That(FloraShadowReach.Around(ShadowDistance, 15f, Vector3.down), Is.EqualTo(ShadowDistance));
        }

        [Test]
        public void LowSunAddsNoMoreThanTheShadowDistance()
        {
            var grazing = new Vector3(1f, -0.01f, 0f).normalized;

            Assert.That(FloraShadowReach.Around(ShadowDistance, 15f, grazing), Is.EqualTo(ShadowDistance + ShadowDistance));
            Assert.That(FloraShadowReach.Around(ShadowDistance, 15f, Vector3.right), Is.EqualTo(ShadowDistance + ShadowDistance),
                "A sun on the horizon.");
            Assert.That(FloraShadowReach.Around(ShadowDistance, 15f, Vector3.up), Is.EqualTo(ShadowDistance + ShadowDistance),
                "A sun below the horizon.");
        }

        [Test]
        public void PlanFindsAVariantsPlantsWithinRangeWhereverTheEyeLooks()
        {
            var plants = new[]
            {
                new FloraInstance(new Vector3(0f, 0f, -50f), 0f, 1f, 1f, 0f, 0),
                new FloraInstance(new Vector3(0f, 0f, 400f), 0f, 1f, 1f, 0f, 1)
            };
            var plan = new FloraDrawPlan(plants, 3, 4);

            Assert.That(plan.HasPlantsWithin(0, Vector3.zero, 60f), Is.True, "Behind the eye, in range.");
            Assert.That(plan.HasPlantsWithin(0, Vector3.zero, 40f), Is.False);
            Assert.That(plan.HasPlantsWithin(1, Vector3.zero, 60f), Is.False);
            Assert.That(plan.HasPlantsWithin(2, Vector3.zero, 1000f), Is.False, "A variant without plants.");
        }
    }
}
