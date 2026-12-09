using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Flora.Tests
{
    /// <summary>How a tree meets the ground and the walker: roots, litter, branches above the ground, collars, folded
    /// leaves and solid stems.</summary>
    public sealed class TreeGroundTests
    {
        private const float Tolerance = 0.001f;
        private const float BarkTile = 1.2f;
        private const int BarkSides = 8;
        private const float Half = 0.5f;

        [Test]
        public void BranchesGrowUpOrSidewaysNeverDown()
        {
            var skeleton = new TreeSkeleton(new TreeShape { crooked = 1f }, 7u);
            foreach (var axis in skeleton.Axes.Where(axis => axis.Order > 0))
                for (var index = 1; index < axis.Nodes.Count; index++)
                    Assert.That(axis.Nodes[index].Position.y, Is.GreaterThanOrEqualTo(axis.Nodes[index - 1].Position.y - Tolerance));
        }

        [Test]
        public void DroopingBranchesStillStayAboveTheGround()
        {
            var skeleton = new TreeSkeleton(new TreeShape { rise = -1f, crooked = 1f }, 3u);
            foreach (var axis in skeleton.Axes.Where(axis => axis.Order > 0))
            foreach (var node in axis.Nodes)
                Assert.That(node.Position.y, Is.GreaterThan(0f));
        }

        [Test]
        public void GroundCheckTurnsATreeOffASlopeOrLeavesItOut()
        {
            var shape = new TreeShape();
            var skeleton = new TreeSkeleton(shape, 2u);
            var tree = new FloraInstance(Vector3.zero, 0f, 1f, 1f, 0f, 0);
            Assert.That(TreeGroundCheck.Clears(tree, skeleton, shape, _ => 0f), Is.True);

            // A steep hill rising to one side: whatever turn is found clears it.
            float Hill(Vector2 point) => Mathf.Max(0f, point.x) * 1.5f;
            if (TreeGroundCheck.TryClear(tree, skeleton, shape, Hill, out var turned))
                Assert.That(TreeGroundCheck.Clears(turned, skeleton, shape, Hill), Is.True);

            // Ground above the whole crown: no turn helps.
            Assert.That(TreeGroundCheck.TryClear(tree, skeleton, shape, _ => shape.height * 2f, out _), Is.False);
        }

        [Test]
        public void WorldOfPlacesAPointAsTheShaderDoes()
        {
            var tree = new FloraInstance(new Vector3(1f, 2f, 3f), Mathf.PI * 0.5f, 2f, 1.5f, 0f, 0);
            var world = TreeGroundCheck.WorldOf(tree, new Vector3(1f, 1f, 0f));
            Assert.That(world.x, Is.EqualTo(1f).Within(Tolerance));
            Assert.That(world.y, Is.EqualTo(2f + 3f).Within(Tolerance));
            Assert.That(world.z, Is.EqualTo(3f - 2f).Within(Tolerance));
        }

        [Test]
        public void RootsWidenTheFootAndStopAtTheirHeight()
        {
            var shape = new TreeShape { rootFlare = 1f, roots = 0, rootHeight = 1f };
            Assert.That(TreeRoots.Flare(shape, 0f, 0f), Is.EqualTo(2f).Within(Tolerance));
            Assert.That(TreeRoots.Flare(shape, 1f, 0f), Is.EqualTo(1f).Within(Tolerance));
            var ridged = new TreeShape { rootFlare = 1f, roots = 4, rootHeight = 1f };
            Assert.That(TreeRoots.Flare(ridged, 0f, 0f), Is.GreaterThan(TreeRoots.Flare(ridged, 0f, 1f / 8f)));
        }

        [Test]
        public void CollarSwellsAtTheBaseOfABranchAndFadesOut()
        {
            const float reach = 0.5f;
            Assert.That(TreeCollar.Swell(0f, reach), Is.GreaterThan(1f));
            Assert.That(TreeCollar.Swell(reach * 0.5f, reach), Is.LessThan(TreeCollar.Swell(0f, reach)));
            Assert.That(TreeCollar.Swell(reach, reach), Is.EqualTo(1f).Within(Tolerance));
            Assert.That(TreeCollar.Swell(0f, 0f), Is.EqualTo(1f));
        }

        [Test]
        public void FoldedLeafIsNeverFlatAndAFlatCardIsOneQuad()
        {
            var folded = new TreeMeshPart();
            TreeLeafCards.Add(folded, Vector3.zero, Vector3.forward, Vector3.right, Vector3.up, 1f, 0.6f, new Rect(0f, 0f, 1f, 1f),
                Vector4.zero, 0f, 1f, 0.2f, 0.3f, true, 0f);
            Assert.That(folded.VertexCount, Is.EqualTo(6));
            var flat = new TreeMeshPart();
            TreeLeafCards.Add(flat, Vector3.zero, Vector3.forward, Vector3.right, Vector3.up, 1f, 0.6f, new Rect(0f, 0f, 1f, 1f),
                Vector4.zero, 0f, 1f, 0f, 0f, false, 0f);
            Assert.That(flat.VertexCount, Is.EqualTo(4));

            var mesh = folded.Build("leaf");
            try
            {
                // The fold lifts the edges off the plane through the midrib: seen edge on, the leaf still has width.
                var heights = mesh.vertices.Select(vertex => vertex.y).ToArray();
                Assert.That(heights.Max() - heights.Min(), Is.GreaterThan(0.05f));
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void LitterLiesOnTheGroundUnderTheCrown()
        {
            var shape = new TreeShape { litterLeaves = 40, litterTwigs = 6 };
            var skeleton = new TreeSkeleton(shape, 4u);
            var builder = new TreeMeshBuilder();
            builder.AddTree(skeleton, shape, new TreeDetail(8, 0f, 1), BarkTile);
            var bark = builder.BuildBark("bark");
            var leaves = builder.BuildLeaves("leaves");
            try
            {
                foreach (var mesh in new[] { bark, leaves })
                {
                    var onGround = mesh.vertices.Where((_, index) => mesh.colors[index].g > 0.5f).ToArray();
                    Assert.That(onGround, Is.Not.Empty);
                    foreach (var vertex in onGround)
                    {
                        Assert.That(vertex.y, Is.LessThan(0.2f));
                        Assert.That(new Vector2(vertex.x, vertex.z).magnitude,
                            Is.LessThanOrEqualTo(skeleton.CrownRadii.x * shape.litterReach + shape.leafLength + 1f));
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(bark);
                Object.DestroyImmediate(leaves);
            }
        }

        [Test]
        public void StemColliderWallsInTheRootsAndIsTheBarkAbove()
        {
            var shape = new TreeShape { rootFlare = 1.5f, roots = 6, rootHeight = 1.5f, barkBumps = 0.3f };
            var skeleton = new TreeSkeleton(shape, 9u);
            var stem = skeleton.Axes.Single(axis => axis.Order == 0);
            var nodes = TreeBarkRings.NodesOf(stem, shape);
            var sides = TreeRoots.SidesOf(stem, shape, BarkSides);
            var corners = TreeBarkRings.CornersOf(stem, shape, nodes, sides);
            var solid = TreeSolidBark.Build(skeleton, shape, BarkSides, "solid");
            try
            {
                var vertices = solid.vertices;
                var ring = sides + 1;
                var foot = stem.Nodes[0].Position;
                // Low down no bark sticks out of the wall: every corner below its top is inside it.
                for (var index = 0; index < nodes.Count && nodes[index].Position.y <= TreeSolidBark.WallHeight; index++)
                for (var corner = 0; corner < ring; corner++)
                {
                    var flat = Vector3.ProjectOnPlane(vertices[corner] - foot, Vector3.up).normalized;
                    var wall = Vector3.Dot(vertices[corner] - foot, flat);
                    Assert.That(Vector3.Dot(corners[index * ring + corner].Position - foot, flat), Is.LessThanOrEqualTo(wall + Tolerance));
                }

                // The wall stands on the root ridges, well out past the stem, from below the ground to its top.
                Assert.That(vertices.Take(ring).Max(vertex => Vector3.ProjectOnPlane(vertex - foot, Vector3.up).magnitude),
                    Is.GreaterThan(stem.Nodes[0].Radius * (1f + shape.rootFlare * Half)));
                Assert.That(vertices[0].y, Is.LessThan(0f));
                Assert.That(vertices[ring].y, Is.EqualTo(TreeSolidBark.WallHeight).Within(Tolerance));
                // Above the wall it is the bark itself, up to the top of the stem.
                var top = corners.Skip(corners.Count - ring).Select(corner => corner.Position).ToArray();
                var last = vertices.Skip(vertices.Length - ring).ToArray();
                for (var corner = 0; corner < ring; corner++)
                    Assert.That(Vector3.Distance(last[corner], top[corner]), Is.LessThan(Tolerance));
            }
            finally
            {
                Object.DestroyImmediate(solid);
            }
        }

        [Test]
        public void WalkerMeetsTheStemFromOutsideAndACapsuleGoesOnToTheCrownTop()
        {
            var shape = new TreeShape { rootFlare = 1.5f, roots = 6, rootHeight = 1.5f, barkBumps = 0.3f };
            var skeleton = new TreeSkeleton(shape, 9u);
            var tree = new FloraInstance(new Vector3(5f, 1f, -2f), 0.3f, 1.2f, 1f, 0f, 0);
            var grove = new GameObject("grove");
            var colliders = new TreeColliders();
            try
            {
                colliders.Build(grove.transform, new[] { tree }, new[] { skeleton }, shape, BarkSides);
                Physics.SyncTransforms();
                var bark = grove.GetComponentsInChildren<MeshCollider>().Single();
                const float Away = 20f;
                var from = tree.Position + new Vector3(Away, 1f, 0f);
                Assert.That(bark.Raycast(new Ray(from, Vector3.left), out var hit, Away + Away), Is.True);
                var stemRadius = skeleton.Axes.Where(axis => axis.Order == 0).Max(axis => axis.Nodes[0].Radius) * tree.Scale;
                Assert.That(hit.distance, Is.LessThan(Away - stemRadius));

                var capsules = grove.GetComponentsInChildren<CapsuleCollider>();
                Assert.That(capsules, Is.Not.Empty);
                Assert.That(capsules.All(capsule => Mathf.Abs(capsule.radius - stemRadius) < Tolerance), Is.True);
                Assert.That(capsules.Max(capsule => capsule.bounds.max.y), Is.GreaterThanOrEqualTo(tree.Position.y + shape.height * tree.Scale - Tolerance));
            }
            finally
            {
                colliders.Clear();
                Object.DestroyImmediate(grove);
            }
        }

        [Test]
        public void ThinStemBendsOutOfTheWay()
        {
            int CollidersOf(float stemRadius)
            {
                var shape = new TreeShape { stemRadius = stemRadius };
                var grove = new GameObject("grove");
                var colliders = new TreeColliders();
                try
                {
                    colliders.Build(grove.transform, new[] { new FloraInstance(Vector3.zero, 0f, 1f, 1f, 0f, 0) },
                        new[] { new TreeSkeleton(shape, 4u) }, shape, BarkSides);
                    return grove.GetComponentsInChildren<Collider>().Length;
                }
                finally
                {
                    colliders.Clear();
                    Object.DestroyImmediate(grove);
                }
            }

            Assert.That(CollidersOf(TreeColliders.SolidFromRadius * Half), Is.EqualTo(0));
            Assert.That(CollidersOf(TreeColliders.SolidFromRadius * 2f), Is.GreaterThan(0));
        }
    }
}
