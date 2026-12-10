using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Flora.Tests
{
    public sealed class DrawPlanTests
    {
        private const int Variants = 3;
        private const int Levels = 4;
        private const int PlaneCount = 6;
        private const float Fine = 15f;
        private const float Medium = 40f;
        private const float Coarse = 110f;
        private const float Max = 300f;
        private const float Reach = 2f;
        private const float Middle = 3f;
        private const float ShadowMargin = 15f;

        private static readonly FloraDrawSettings Settings = new FloraDrawSettings(Fine, Medium, Coarse, Max, 30f, ShadowMargin, 3, Reach, Middle);

        private GameObject viewer;
        private Camera camera;

        [SetUp]
        public void SetUp()
        {
            viewer = new GameObject("Draw plan test camera");
            camera = viewer.AddComponent<Camera>();
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 1000f;
            camera.fieldOfView = 60f;
            camera.aspect = 16f / 9f;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(viewer);

        [TestCase(5f, 0)]
        [TestCase(20f, 1)]
        [TestCase(60f, 2)]
        [TestCase(200f, 3)]
        public void PlantAheadIsDrawnOnlyAtTheLevelOfItsDistance(float distance, int expectedLevel)
        {
            var plan = new FloraDrawPlan(new[] { Plant(new Vector3(0f, 0f, distance), 1) }, Variants, Levels);

            Assert.That(plan.Update(Vector3.zero, PlanesLooking(Vector3.zero, Vector3.forward), Settings), Is.True);

            for (var variant = 0; variant < Variants; variant++)
            for (var level = 0; level < Levels; level++)
                Assert.That(plan.CanHold(variant, level), Is.EqualTo(variant == 1 && level == expectedLevel), $"variant {variant}, level {level}");
        }

        [Test]
        public void PlantBeyondTheMaxDistanceIsNotDrawn()
        {
            var plan = new FloraDrawPlan(new[] { Plant(new Vector3(0f, 0f, 301f), 0) }, Variants, Levels);

            Assert.That(plan.Update(Vector3.zero, PlanesLooking(Vector3.zero, Vector3.forward), Settings), Is.False);
            Assert.That(plan.CanHold(0, 3), Is.False);
        }

        [Test]
        public void PlantBehindTheViewIsDrawnOnlyWhileItsShadowCanReachIt()
        {
            var planes = PlanesLooking(Vector3.zero, Vector3.forward);
            var justBehind = new FloraDrawPlan(new[] { Plant(new Vector3(0f, 0f, -10f), 0) }, Variants, Levels);
            var farBehind = new FloraDrawPlan(new[] { Plant(new Vector3(0f, 0f, -60f), 0) }, Variants, Levels);

            Assert.That(justBehind.Update(Vector3.zero, planes, Settings), Is.True, "Within its reach and the shadow margin of the view.");
            Assert.That(farBehind.Update(Vector3.zero, planes, Settings), Is.False);
        }

        [Test]
        public void PlantsFarApartDoNotFillTheLevelsBetweenThem()
        {
            var plants = new[] { Plant(new Vector3(0f, 0f, 5f), 0), Plant(new Vector3(0f, 0f, 200f), 0) };
            var plan = new FloraDrawPlan(plants, Variants, Levels);

            plan.Update(Vector3.zero, PlanesLooking(Vector3.zero, Vector3.forward), Settings);

            Assert.That(plan.ClusterCount, Is.EqualTo(2));
            Assert.That(plan.CanHold(0, 0), Is.True);
            Assert.That(plan.CanHold(0, 1), Is.False);
            Assert.That(plan.CanHold(0, 2), Is.False);
            Assert.That(plan.CanHold(0, 3), Is.True);
        }

        [Test]
        public void FewerLevelsPutFarPlantsOnTheLast()
        {
            var plan = new FloraDrawPlan(new[] { Plant(new Vector3(0f, 0f, 200f), 0) }, Variants, 2);

            plan.Update(Vector3.zero, PlanesLooking(Vector3.zero, Vector3.forward), Settings);

            Assert.That(plan.CanHold(0, 0), Is.False);
            Assert.That(plan.CanHold(0, 1), Is.True);
        }

        [Test]
        public void NoPlantsMeansNothingToDraw()
        {
            var plan = new FloraDrawPlan(new FloraInstance[0], Variants, Levels);

            Assert.That(plan.Update(Vector3.zero, PlanesLooking(Vector3.zero, Vector3.forward), Settings), Is.False);
            Assert.That(plan.ClusterCount, Is.EqualTo(0));
        }

        [Test]
        public void EveryPlantTheShaderKeepsIsInADrawThePlanSends()
        {
            var random = new System.Random(20261209);
            float Next(float from, float to) => from + (float)random.NextDouble() * (to - from);
            for (var round = 0; round < 200; round++)
            {
                var plants = new List<FloraInstance>();
                var spread = Next(1f, 400f);
                var count = random.Next(1, 60);
                for (var index = 0; index < count; index++)
                    plants.Add(new FloraInstance(new Vector3(Next(-spread, spread), Next(-5f, 20f), Next(-spread, spread)), 0f,
                        Next(0.3f, 2.5f), Next(0.4f, 2f), 0f, random.Next(Variants)));
                var plan = new FloraDrawPlan(plants, Variants, Levels);
                var eye = new Vector3(Next(-spread, spread), Next(0f, 30f), Next(-spread, spread));
                var planes = PlanesLooking(eye, new Vector3(Next(-1f, 1f), Next(-0.5f, 0.5f), Next(-1f, 1f)));

                var any = plan.Update(eye, planes, Settings);

                foreach (var plant in plants)
                {
                    var level = ShaderLevel(plant, eye, planes);
                    if (level < 0) continue;
                    Assert.That(any, Is.True, $"round {round}");
                    Assert.That(plan.CanHold((int)plant.Variant, level), Is.True,
                        $"round {round}: the plant at {plant.Position} is kept by the shader at level {level}");
                }
            }
        }

        [Test]
        public void RejectsNumbersThatCannotMakeAPlan()
        {
            Assert.That(() => new FloraDrawPlan(null, Variants, Levels), Throws.ArgumentNullException);
            Assert.That(() => new FloraDrawPlan(new FloraInstance[0], 0, Levels), Throws.InstanceOf<System.ArgumentOutOfRangeException>());
            Assert.That(() => new FloraDrawPlan(new FloraInstance[0], Variants, 0), Throws.InstanceOf<System.ArgumentOutOfRangeException>());
            Assert.That(() => new FloraDrawPlan(new[] { Plant(Vector3.zero, Variants) }, Variants, Levels), Throws.ArgumentException);
            Assert.That(() => new FloraDrawPlan(new FloraInstance[0], Variants, Levels).Update(Vector3.zero, null, Settings),
                Throws.ArgumentNullException);
        }

        // The Cull kernel of FloraCull.compute for one plant: its detail level, or -1 when it is culled.
        private static int ShaderLevel(FloraInstance plant, Vector3 eye, IReadOnlyList<Vector4> planes)
        {
            var distance = Vector3.Distance(plant.Position, eye);
            if (distance > Max) return -1;
            var centre = plant.Position + Vector3.up * (Middle * plant.Scale * plant.HeightScale);
            var radius = Reach * plant.Scale * Mathf.Max(1f, plant.HeightScale) + ShadowMargin;
            foreach (var plane in planes)
                if (Vector3.Dot(plane, centre) + plane.w < -radius)
                    return -1;
            var level = distance < Fine ? 0 : distance < Medium ? 1 : distance < Coarse ? 2 : 3;
            return Mathf.Min(level, Levels - 1);
        }

        private static FloraInstance Plant(Vector3 position, int variant) => new FloraInstance(position, 0f, 1f, 1f, 0f, variant);

        private Vector4[] PlanesLooking(Vector3 eye, Vector3 direction)
        {
            viewer.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(direction.sqrMagnitude > 0f ? direction : Vector3.forward));
            var planes = GeometryUtility.CalculateFrustumPlanes(camera);
            var result = new Vector4[PlaneCount];
            for (var index = 0; index < PlaneCount; index++)
                result[index] = new Vector4(planes[index].normal.x, planes[index].normal.y, planes[index].normal.z, planes[index].distance);
            return result;
        }
    }
}
