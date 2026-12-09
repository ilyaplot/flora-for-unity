using System;
using NUnit.Framework;
using UnityEngine;

namespace Flora.Tests
{
    public sealed class WindTests
    {
        [Test]
        public void PushHoldsForItsHoldTimeAndAtLeastOneStep()
        {
            var held = new FloraPush(Vector2.zero, 2f, 0.4f, 1.5f, 0f, 10f);
            Assert.That(held.HoldsAt(11f), Is.True);
            Assert.That(held.HoldsAt(11.5f), Is.False);

            var oneStep = new FloraPush(Vector2.zero, 2f, 0.4f, 0f, 0f, 10f);
            Assert.That(oneStep.HoldsAt(10f), Is.False, "A push without hold lasts the one step it was made in.");
        }

        [Test]
        public void PushRingRunsOutOverItsSpreadTime()
        {
            var push = new FloraPush(Vector2.zero, 4f, 0.5f, 2f, 0.5f, 3f);
            Assert.That(push.ReachAt(3f), Is.EqualTo(0f));
            Assert.That(push.ReachAt(3.25f), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(push.ReachAt(9f), Is.EqualTo(1f));
            Assert.That(new FloraPush(Vector2.zero, 4f, 0.5f, 0f, 0f, 3f).ReachAt(3f), Is.EqualTo(1f));
        }

        [TestCase(0f, 0.5f, 0f, 0f)]
        [TestCase(1f, -0.1f, 0f, 0f)]
        [TestCase(1f, 0.5f, -1f, 0f)]
        [TestCase(1f, 0.5f, 0f, -1f)]
        public void PushRejectsNumbersThatMakeNoSense(float radius, float strength, float hold, float spread)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new FloraPush(Vector2.zero, radius, strength, hold, spread, 0f));
        }

        [Test]
        public void SpringSwingsAtTheGivenRate()
        {
            var spring = new FloraSpring(1f, 0.5f, 0.6f);
            var angular = 2f * Mathf.PI;
            Assert.That(spring.Stiffness, Is.EqualTo(angular * angular).Within(1e-3f));
            Assert.That(spring.Damping, Is.EqualTo(angular).Within(1e-4f));
            Assert.That(spring.MaxLean, Is.EqualTo(0.6f));
        }

        [Test]
        public void WindBlowsWhereItsDirectionPoints()
        {
            var windObject = new GameObject("wind");
            try
            {
                var wind = windObject.AddComponent<FloraWind>();
                wind.DirectionDegrees = 90f;
                Assert.That(wind.Direction.x, Is.EqualTo(1f).Within(1e-5f));
                Assert.That(wind.Direction.y, Is.EqualTo(0f).Within(1e-5f));
                wind.DirectionDegrees = -90f;
                Assert.That(wind.DirectionDegrees, Is.EqualTo(270f).Within(1e-4f));
                Assert.That(wind.Direction.x, Is.EqualTo(-1f).Within(1e-5f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(windObject);
            }
        }

        [Test]
        public void WindWithoutReadableGustMapBlowsAtHalfStrength()
        {
            var windObject = new GameObject("wind");
            try
            {
                var wind = windObject.AddComponent<FloraWind>();
                wind.GustMap = null;
                wind.DirectionDegrees = 0f;
                wind.Strength = 2f;
                var here = wind.WindAt(new Vector3(5f, 0f, 3f));
                Assert.That(here.x, Is.EqualTo(0f).Within(1e-5f));
                Assert.That(here.y, Is.EqualTo(1f).Within(1e-5f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(windObject);
            }
        }
    }
}
