using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Flora.Tests
{
    public sealed class CactusBuildTests
    {
        private const float Tolerance = 0.001f;
        private const float SolidUpTo = 2.5f;
        private static readonly CactusDetail Ribbed = new CactusDetail(4, 0, 0.12f, 8f, 6);
        private static readonly CactusDetail Plain = new CactusDetail(0, 8, 1.4f, 35f, 1);

        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void DestroyCreated()
        {
            foreach (var thing in created) Object.DestroyImmediate(thing);
            created.Clear();
        }

        [Test]
        public void MeshHasOnePartPerVariantAndDetail()
        {
            var shape = new CactusShape { arms = 4, fewestArms = 2, armsFromHeight = 3f };
            var builder = new CactusMeshBuilder();
            foreach (var detail in new[] { Ribbed, Plain })
            {
                builder.NextPart();
                foreach (var stem in CactusGrowth.Grow(shape, shape.height, 3u)) builder.AddStem(stem, shape, detail);
            }

            var mesh = Keep(builder.Build("Cactus"));
            Assert.That(mesh.subMeshCount, Is.EqualTo(2));
            Assert.That(mesh.GetIndices(1).Length, Is.LessThan(mesh.GetIndices(0).Length), "Far detail is not lighter.");
        }

        [Test]
        public void MeshCarriesWhatTheShaderReads()
        {
            var shape = new CactusShape { bark = 0.1f, ribUneven = 0.4f, swell = 0.1f };
            var builder = new CactusMeshBuilder();
            builder.AddStem(CactusGrowth.Grow(shape, shape.height, 1u)[0], shape, Ribbed);
            var mesh = Keep(builder.Build("Cactus"));
            var tubeNormals = new List<Vector3>();
            mesh.GetUVs(1, tubeNormals);
            Assert.That(mesh.normals.All(normal => Mathf.Abs(normal.magnitude - 1f) < Tolerance));
            Assert.That(tubeNormals.All(normal => Mathf.Abs(normal.magnitude - 1f) < Tolerance));
            var colors = mesh.colors;
            Assert.That(colors.Min(color => color.a), Is.EqualTo(0f).Within(Tolerance), "Base is not marked.");
            Assert.That(colors.Max(color => color.a), Is.EqualTo(1f).Within(Tolerance), "Top is not marked.");
            Assert.That(colors.Max(color => color.g), Is.GreaterThan(0.5f), "Old bark is missing at the base.");
            Assert.That(colors.Max(color => color.r), Is.GreaterThan(0.5f), "Grooves are missing.");
        }

        [Test]
        public void MeshStaysAroundItsStem()
        {
            var shape = new CactusShape { swell = 0.2f };
            var stem = CactusGrowth.Grow(shape, shape.height, 2u)[0];
            var builder = new CactusMeshBuilder();
            builder.AddStem(stem, shape, Ribbed);
            var mesh = Keep(builder.Build("Cactus"));
            var reach = stem.Radius * (1f + shape.swell) + Tolerance;
            foreach (var vertex in mesh.vertices)
            {
                var sideways = new Vector2(vertex.x - stem.Base.x, vertex.z - stem.Base.z).magnitude;
                Assert.That(sideways, Is.LessThanOrEqualTo(reach));
                Assert.That(vertex.y, Is.InRange(stem.Base.y - Tolerance, stem.Top.y + Tolerance));
            }
        }

        [Test]
        public void MeanGrooveIsBetweenARidgeAndAGroove()
        {
            Assert.That(CactusMeshBuilder.MeanGroove, Is.InRange(0.1f, 0.9f));
        }

        [Test]
        public void SkinRepeatsForTheSameSeed()
        {
            var (mask, normal) = CactusSkin.Draw(4u);
            var (sameMask, _) = CactusSkin.Draw(4u);
            var (otherMask, _) = CactusSkin.Draw(5u);
            Assert.That(mask.Length, Is.EqualTo(CactusSkin.Width * CactusSkin.Height));
            Assert.That(normal.Length, Is.EqualTo(mask.Length));
            Assert.That(mask, Is.EqualTo(sameMask));
            Assert.That(mask, Is.Not.EqualTo(otherMask));
            Assert.That(mask.Any(pixel => pixel.r > 0), "No spines drawn.");
            Assert.That(mask.Any(pixel => pixel.g > 0), "No felt drawn.");
        }

        [Test]
        public void ScatterKeepsCactiApartOutOfTheClearingAndOnTheGround()
        {
            var settings = new CactusScatterSettings { count = 30, spacing = 12f, minHeight = 3f, maxHeight = 8f };
            var area = new Rect(-50f, -50f, 100f, 100f);
            var keepAway = new[] { new Vector3(20f, 0f, 20f) };
            var clearing = new Vector3(0f, 0f, 15f);
            var plants = CactusScatter.Scatter(area, settings, 9u, spot => spot.x * 0.1f, keepAway, clearing);
            Assert.That(plants.Count, Is.InRange(1, settings.count));
            foreach (var plant in plants)
            {
                var spot = new Vector2(plant.Position.x, plant.Position.z);
                Assert.That(area.Contains(spot));
                Assert.That(spot.magnitude, Is.GreaterThanOrEqualTo(clearing.z));
                Assert.That(Vector2.Distance(spot, new Vector2(20f, 20f)), Is.GreaterThanOrEqualTo(settings.spacing));
                Assert.That(plant.Position.y, Is.EqualTo(spot.x * 0.1f).Within(Tolerance));
                Assert.That(plant.Height, Is.InRange(settings.minHeight, settings.maxHeight));
                foreach (var other in plants.Where(other => !other.Equals(plant)))
                    Assert.That(Vector3.Distance(plant.Position, other.Position), Is.GreaterThanOrEqualTo(settings.spacing));
            }
        }

        [Test]
        public void ScatterRejectsHeightsSetTheWrongWayRound()
        {
            var settings = new CactusScatterSettings { minHeight = 8f, maxHeight = 3f };
            Assert.Throws<InvalidOperationException>(() =>
                CactusScatter.Scatter(new Rect(0f, 0f, 10f, 10f), settings, 1u, _ => 0f, null, Vector3.zero));
        }

        [Test]
        public void CapsulesFollowEveryStem()
        {
            var shape = new CactusShape { arms = 5, fewestArms = 3, armsFromHeight = 3f, crooked = 0.03f };
            var stems = CactusGrowth.Grow(shape, shape.height, 2u);
            var cactus = AddColliders(stems, _ => 0f);
            var capsules = cactus.GetComponentsInChildren<CapsuleCollider>();
            foreach (var stem in stems)
            foreach (var point in stem.Axis)
                Assert.That(capsules.Any(capsule => Inside(capsule, point, stem.Radius)), $"Nothing solid at {point}.");
        }

        [Test]
        public void TheLowPartIsSolidAboveTheHighestGroundNearby()
        {
            var shape = new CactusShape();
            var stems = CactusGrowth.Grow(shape, shape.height, 1u);
            // Ground that rises 1 m per metre east: 3 m away it is 3 m higher than at the foot.
            var hull = AddColliders(stems, local => local.x).GetComponentInChildren<MeshCollider>();
            Assert.That(hull.convex);
            // The last axis point still under the reach brings its ring along, up to a radius above it.
            Assert.That(hull.sharedMesh.bounds.max.y, Is.InRange(3f + SolidUpTo, 3f + SolidUpTo + stems[0].Radius));
            Assert.That(hull.sharedMesh.bounds.min.y, Is.EqualTo(stems[0].Base.y).Within(Tolerance));
        }

        [Test]
        public void AStemHighAboveTheGroundGetsNoHull()
        {
            var high = new CactusStem(new[] { new Vector3(0f, 5f, 0f), new Vector3(0f, 6f, 0f) }, 0.3f, 0f, 0.3f, 0f);
            var cactus = AddColliders(new[] { high }, _ => 0f);
            Assert.That(cactus.GetComponentsInChildren<MeshCollider>(), Is.Empty);
            Assert.That(cactus.GetComponentsInChildren<CapsuleCollider>(), Is.Not.Empty);
        }

        [Test]
        public void CollidersNeedStemsGroundAndParts()
        {
            var stems = new List<CactusStem>();
            Func<string, GameObject> part = name => Keep(new GameObject(name));
            Assert.Throws<ArgumentNullException>(() => CactusColliders.Add(null, SolidUpTo, _ => 0f, part));
            Assert.Throws<ArgumentNullException>(() => CactusColliders.Add(stems, SolidUpTo, null, part));
            Assert.Throws<ArgumentNullException>(() => CactusColliders.Add(stems, SolidUpTo, _ => 0f, null));
        }

        private GameObject AddColliders(IReadOnlyList<CactusStem> stems, Func<Vector3, float> groundUnder)
        {
            var cactus = Keep(new GameObject("Cactus"));
            var hulls = CactusColliders.Add(stems, SolidUpTo, groundUnder, name =>
            {
                var part = new GameObject(name);
                part.transform.SetParent(cactus.transform, false);
                return part;
            });
            foreach (var hull in hulls) Keep(hull);
            return cactus;
        }

        private static bool Inside(CapsuleCollider capsule, Vector3 point, float radius)
        {
            var transform = capsule.transform;
            var half = Mathf.Max(0f, capsule.height * 0.5f - capsule.radius);
            var bottom = transform.localPosition - transform.localRotation * Vector3.up * half;
            var top = transform.localPosition + transform.localRotation * Vector3.up * half;
            var segment = top - bottom;
            var share = segment.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(point - bottom, segment) / segment.sqrMagnitude) : 0f;
            return Vector3.Distance(point, bottom + segment * share) <= capsule.radius + Tolerance
                   && Mathf.Abs(capsule.radius - radius) < Tolerance;
        }

        private T Keep<T>(T thing) where T : Object
        {
            created.Add(thing);
            return thing;
        }
    }
}
