using NUnit.Framework;
using UnityEngine;

namespace Flora.Tests
{
    public sealed class GrassPatchBoxTests
    {
        private const float DrawDistance = 45f;
        private const float Side = 4f;
        private const float BladeHeight = 0.3f;

        private GameObject viewer;
        private Camera camera;

        [SetUp]
        public void SetUp()
        {
            viewer = new GameObject("Grass patch test camera");
            camera = viewer.AddComponent<Camera>();
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 1000f;
            camera.fieldOfView = 60f;
            camera.aspect = 16f / 9f;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(viewer);

        [Test]
        public void PatchAheadAndNearIsDrawn()
        {
            Assert.That(Patch(new Vector3(0f, 0f, 20f)).CanBeDrawn(Vector3.up, PlanesLooking(Vector3.up, Vector3.forward), DrawDistance), Is.True);
        }

        [Test]
        public void PatchIsDrawnWhileItsNearEdgeIsWithinTheDrawDistance()
        {
            var planes = PlanesLooking(Vector3.zero, Vector3.forward);

            Assert.That(Patch(new Vector3(0f, 0f, 46.5f)).CanBeDrawn(Vector3.zero, planes, DrawDistance), Is.True, "Its near edge is at 44.5 m.");
            Assert.That(Patch(new Vector3(0f, 0f, 48f)).CanBeDrawn(Vector3.zero, planes, DrawDistance), Is.False, "Its near edge is at 46 m.");
        }

        [Test]
        public void PatchBehindTheViewIsNotDrawn()
        {
            Assert.That(Patch(new Vector3(0f, 0f, -20f)).CanBeDrawn(Vector3.up, PlanesLooking(Vector3.up, Vector3.forward), DrawDistance), Is.False);
        }

        [Test]
        public void BladesStrayingPastTheSquareKeepThePatchDrawn()
        {
            var planes = PlanesLooking(Vector3.zero, Vector3.forward);
            var centre = new Vector3(0f, 0f, 48f);

            Assert.That(new GrassPatchBox(centre, Side, 1.5f, 0f, 0f, BladeHeight).CanBeDrawn(Vector3.zero, planes, DrawDistance), Is.True);
        }

        [Test]
        public void GroundThatMayRiseIntoViewKeepsThePatchDrawn()
        {
            // The camera looks up over flat ground: a patch on a hill would be in view, on the flat it is below it.
            var eye = new Vector3(0f, 2f, 0f);
            var planes = PlanesLooking(eye, new Vector3(0f, 1f, 1f));
            var centre = new Vector3(0f, 0f, 10f);

            Assert.That(new GrassPatchBox(centre, Side, 0f, 0f, 0f, BladeHeight).CanBeDrawn(eye, planes, DrawDistance), Is.False);
            Assert.That(new GrassPatchBox(centre, Side, 0f, 0f, 30f, BladeHeight).CanBeDrawn(eye, planes, DrawDistance), Is.True);
        }

        [Test]
        public void EveryBladeTheShaderKeepsIsInAPatchThatIsDrawn()
        {
            var random = new System.Random(20261209);
            float Next(float from, float to) => from + (float)random.NextDouble() * (to - from);
            for (var round = 0; round < 2000; round++)
            {
                var centre = new Vector3(Next(-60f, 60f), 0f, Next(-60f, 60f));
                var lowest = Next(-3f, 0f);
                var highest = Next(0f, 12f);
                var patch = new GrassPatchBox(centre, Side, 0.5f, lowest, highest, BladeHeight);
                var eye = new Vector3(Next(-60f, 60f), Next(0f, 15f), Next(-60f, 60f));
                var planes = PlanesLooking(eye, new Vector3(Next(-1f, 1f), Next(-0.7f, 0.7f), Next(-1f, 1f)));
                var blade = new Vector3(centre.x + Next(-2.5f, 2.5f), Next(lowest, highest), centre.z + Next(-2.5f, 2.5f));
                var height = Next(0.01f, BladeHeight);
                if (!ShaderKeeps(blade, height, eye, planes)) continue;

                Assert.That(patch.CanBeDrawn(eye, planes, DrawDistance), Is.True, $"round {round}: blade at {blade}, eye at {eye}");
            }
        }

        [Test]
        public void RejectsNumbersThatCannotMakeAPatch()
        {
            Assert.That(() => new GrassPatchBox(Vector3.zero, -1f, 0f, 0f, 0f, BladeHeight), Throws.InstanceOf<System.ArgumentOutOfRangeException>());
            Assert.That(() => new GrassPatchBox(Vector3.zero, Side, 0f, 1f, 0f, BladeHeight), Throws.ArgumentException);
            Assert.That(() => Patch(Vector3.zero).CanBeDrawn(Vector3.zero, null, DrawDistance), Throws.ArgumentNullException);
        }

        // The CSCull kernel of GrassCompute.compute for one blade, without the thinning and the depth test.
        private static bool ShaderKeeps(Vector3 blade, float height, Vector3 eye, Plane[] planes)
        {
            if ((blade - eye).sqrMagnitude > DrawDistance * DrawDistance) return false;
            var centre = blade + Vector3.up * (height * 0.5f);
            foreach (var plane in planes)
                if (plane.GetDistanceToPoint(centre) < -height)
                    return false;
            return true;
        }

        private static GrassPatchBox Patch(Vector3 centre) => new GrassPatchBox(centre, Side, 0f, centre.y, centre.y, BladeHeight);

        private Plane[] PlanesLooking(Vector3 eye, Vector3 direction)
        {
            viewer.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(direction.sqrMagnitude > 0f ? direction : Vector3.forward));
            return GeometryUtility.CalculateFrustumPlanes(camera);
        }
    }
}
