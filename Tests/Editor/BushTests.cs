using System;
using System.Collections.Generic;
using System.Linq;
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
            var settings = new FloraScatterSettings();
            var first = FloraScatter.Scatter(Area, settings, 4, 11u, _ => 0f, _ => 1f);
            var second = FloraScatter.Scatter(Area, settings, 4, 11u, _ => 0f, _ => 1f);
            Assert.That(first.Count, Is.GreaterThan(0));
            Assert.That(second.Count, Is.EqualTo(first.Count));
            for (var index = 0; index < first.Count; index++) Assert.That(second[index].Position, Is.EqualTo(first[index].Position));
        }

        [Test]
        public void ScatterKeepsGroupsTogetherAndApart()
        {
            var settings = new FloraScatterSettings { groupCount = 1, minTufts = 6, maxTufts = 6, groupRadius = 1.5f, spacing = 0.4f };
            var tufts = FloraScatter.Scatter(Area, settings, 2, 3u, point => point.x * 0.1f, _ => 1f);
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
            var tufts = FloraScatter.Scatter(Area, new FloraScatterSettings(), 1, 5u, _ => 0f, _ => 0f);
            Assert.That(tufts, Is.Empty);
        }

        [Test]
        public void ScatterTakesRangesInEitherOrder()
        {
            // A "from" slider dragged past its "to" must not break the tufts: from 4 to 2 is the same as from 2 to 4.
            var settings = new FloraScatterSettings
            {
                groupCount = 1, minTufts = 4, maxTufts = 2, spacing = 0f, minScale = 1.2f, maxScale = 0.8f, rimShrink = 0f
            };
            var tufts = FloraScatter.Scatter(Area, settings, 1, 3u, _ => 0f, _ => 1f);

            Assert.That(tufts.Count, Is.InRange(2, 4));
            foreach (var tuft in tufts) Assert.That(tuft.Scale, Is.InRange(0.8f, 1.2f));
            Assert.That(settings.LargestScale, Is.EqualTo(1.2f));
        }

        [Test]
        public void ScatterRejectsANegativeVariantCount()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => FloraScatter.Scatter(Area, new FloraScatterSettings(), -1, 1u, _ => 0f, _ => 1f));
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
            var tufts = new List<FloraInstance>
            {
                new FloraInstance(new Vector3(0f, 0f, 0f), 0f, 1f, 1f, 0f, 0),
                new FloraInstance(new Vector3(1f, 0f, 0f), 0f, 1f, 1f, 0f, 0),
                new FloraInstance(new Vector3(10f, 0f, 10f), 0f, 2f, 1f, 0f, 0),
            };
            var grid = new FloraGrid(tufts, 0.5f);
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
            Assert.Throws<ArgumentOutOfRangeException>(() => new BushShape { stalk = 0.95f }.Validate());
            Assert.Throws<ArgumentOutOfRangeException>(() => new BushShape { roundness = 1.5f }.Validate());
            Assert.Throws<ArgumentOutOfRangeException>(() => new BushShape { youngLeafWidth = 0f }.Validate());
            Assert.Throws<ArgumentOutOfRangeException>(() => new BushShape { stalkWidth = -0.01f }.Validate());
        }

        [TestCase(20, 5)]
        [TestCase(4, 2)]
        public void StalkLiftsTheBladeOffTheGround(int rows, int columns)
        {
            // Half of every leaf is a bare stalk no wider than itself; the blade starts above it. The leaf's first uv
            // says where on the blade a vertex is: below 0 on the stalk, 0 at the blade's base, 1 at its tip.
            var shape = new BushShape { leafCount = 3, stalk = 0.5f, stalkWidth = 0.01f, leafWidth = 0.1f, leafVariation = 0f };
            var builder = new BushMeshBuilder();
            builder.AddTuft(shape, 1u, new BushDetail(rows, columns, 1, 1f));
            var mesh = builder.Build("stalked");
            var vertices = mesh.vertices;
            var uvs = new List<Vector2>();
            mesh.GetUVs(0, uvs);

            var widestStalk = 0f;
            var widestBlade = 0f;
            var lowestBlade = float.MaxValue;
            var stalkTops = 0;
            for (var rowStart = 0; rowStart < vertices.Length; rowStart += columns)
            {
                var width = Vector3.Distance(vertices[rowStart], vertices[rowStart + columns - 1]);
                var bladeAlong = uvs[rowStart].y;
                if (bladeAlong < 0f) widestStalk = Mathf.Max(widestStalk, width);
                else
                {
                    widestBlade = Mathf.Max(widestBlade, width);
                    lowestBlade = Mathf.Min(lowestBlade, vertices[rowStart].y);
                }

                if (Mathf.Abs(bladeAlong) > 1e-4f) continue;
                // Stalks stand steep, like a vase: the top of each one is higher than it is far from the centre.
                var stalkTop = 0.5f * (vertices[rowStart] + vertices[rowStart + columns - 1]);
                Assert.That(stalkTop.y, Is.GreaterThan(new Vector2(stalkTop.x, stalkTop.z).magnitude));
                stalkTops++;
            }

            Assert.That(stalkTops, Is.EqualTo(shape.leafCount));

            Assert.That(uvs.Min(uv => uv.y), Is.EqualTo(-1f).Within(1e-4f), "the stalk is as long as the blade");
            Assert.That(uvs.Max(uv => uv.y), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(widestStalk, Is.GreaterThan(0f).And.LessThanOrEqualTo(0.0101f));
            Assert.That(widestBlade, Is.GreaterThan(0.05f), "the blade keeps its width at every detail level");
            Assert.That(lowestBlade, Is.GreaterThan(0.1f), "the blade does not lie on the ground");
        }

        [Test]
        public void LeafIsNarrowAtTheBaseWidestInTheMiddleAndPointedAtTheTip()
        {
            Assert.That(BushMeshBuilder.WidthAt(0f, 0.6f, 0f), Is.LessThan(0.2f));
            Assert.That(BushMeshBuilder.WidthAt(0.6f, 0.6f, 0f), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(BushMeshBuilder.WidthAt(1f, 0.6f, 0f), Is.EqualTo(0f).Within(1e-5f));
        }

        private static BushShape StalkedShape() => new BushShape
        {
            height = 1f, spread = 0.75f, leafCount = 18, leafWidth = 0.2f, widestAt = 0.45f, droop = 0.35f,
            edgeWaveHeight = 0.004f, edgeWaves = 2f, cup = 0.12f, leafVariation = 0.7f, roundness = 0.8f,
            stalk = 0.5f, stalkWidth = 0.01f, youngLeafWidth = 0.5f,
        };

        private static BushShape RosetteShape() => new BushShape
        {
            height = 0.764f, spread = 0.935f, leafCount = 23, leafWidth = 0.195f, widestAt = 0.652f, droop = 0.547f,
            edgeWaveHeight = 0.022f, edgeWaves = 5.677f, cup = 0.212f, leafVariation = 0.518f, youngLeafWidth = 0.5f,
        };

        [Test]
        public void LeavesDoNotCrossEachOther([Values(1u, 2u, 3u, 4u)] uint seed, [Values(true, false)] bool stalked)
        {
            // In a real tuft one leaf lies over another; none passes through another. Where all leaves meet at the base
            // they may touch.
            const int rows = 10;
            const int columns = 3;
            const float baseShare = 0.2f;
            var shape = stalked ? StalkedShape() : RosetteShape();
            var builder = new BushMeshBuilder();
            builder.AddTuft(shape, seed, new BushDetail(rows, columns, 1, 1f));
            var mesh = builder.Build("crossing");
            var vertices = mesh.vertices;
            var bends = new List<Vector2>();
            mesh.GetUVs(1, bends);
            var triangles = mesh.GetTriangles(0);
            var perLeaf = (rows - 1) * (columns - 1) * 2 * 3;
            var leaves = new List<Vector3[]>();
            for (var start = 0; start < triangles.Length; start += perLeaf)
            {
                var corners = new List<Vector3>();
                for (var corner = start; corner < start + perLeaf; corner += 3)
                {
                    if (bends[triangles[corner]].x < baseShare || bends[triangles[corner + 1]].x < baseShare
                        || bends[triangles[corner + 2]].x < baseShare) continue;
                    corners.Add(vertices[triangles[corner]]);
                    corners.Add(vertices[triangles[corner + 1]]);
                    corners.Add(vertices[triangles[corner + 2]]);
                }

                leaves.Add(corners.ToArray());
            }

            var crossings = new List<string>();
            for (var first = 0; first < leaves.Count; first++)
            for (var second = first + 1; second < leaves.Count; second++)
                if (LeavesCross(leaves[first], leaves[second]) || LeavesCross(leaves[second], leaves[first]))
                    crossings.Add($"{first}x{second}");

            Assert.That(crossings, Is.Empty);
        }

        // True when an edge of a triangle of one leaf passes through a triangle of the other.
        private static bool LeavesCross(Vector3[] edges, Vector3[] faces)
        {
            for (var edgeTriangle = 0; edgeTriangle < edges.Length; edgeTriangle += 3)
            for (var face = 0; face < faces.Length; face += 3)
            for (var corner = 0; corner < 3; corner++)
            {
                var from = edges[edgeTriangle + corner];
                var to = edges[edgeTriangle + (corner + 1) % 3];
                if (SegmentHitsTriangle(from, to, faces[face], faces[face + 1], faces[face + 2])) return true;
            }

            return false;
        }

        private static bool SegmentHitsTriangle(Vector3 from, Vector3 to, Vector3 corner, Vector3 second, Vector3 third)
        {
            var direction = to - from;
            var firstEdge = second - corner;
            var secondEdge = third - corner;
            var directionCross = Vector3.Cross(direction, secondEdge);
            var determinant = Vector3.Dot(firstEdge, directionCross);
            if (Mathf.Abs(determinant) < 1e-12f) return false;
            var inverse = 1f / determinant;
            var offset = from - corner;
            var firstShare = Vector3.Dot(offset, directionCross) * inverse;
            if (firstShare <= 0f || firstShare >= 1f) return false;
            var offsetCross = Vector3.Cross(offset, firstEdge);
            var secondShare = Vector3.Dot(direction, offsetCross) * inverse;
            if (secondShare <= 0f || firstShare + secondShare >= 1f) return false;
            var hit = Vector3.Dot(secondEdge, offsetCross) * inverse;
            return hit > 0f && hit < 1f;
        }

        [Test]
        public void RoundLeafIsAFullOvalWithAShortPoint()
        {
            Assert.That(BushMeshBuilder.WidthAt(0.85f, 0.45f, 1f), Is.GreaterThan(BushMeshBuilder.WidthAt(0.85f, 0.45f, 0f) + 0.1f));
            Assert.That(BushMeshBuilder.WidthAt(0.15f, 0.45f, 1f), Is.GreaterThan(BushMeshBuilder.WidthAt(0.15f, 0.45f, 0f) + 0.1f));
            Assert.That(BushMeshBuilder.WidthAt(0.45f, 0.45f, 1f), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(BushMeshBuilder.WidthAt(1f, 0.45f, 1f), Is.EqualTo(0f).Within(1e-5f));
            Assert.That(BushMeshBuilder.WidthAt(0f, 0.45f, 1f), Is.EqualTo(BushMeshBuilder.WidthAt(0f, 0.45f, 0f)).Within(1e-5f),
                "the base meets the stalk the same way");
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
