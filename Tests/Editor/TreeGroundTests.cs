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
        public void StemCollidersRunFromTheGroundToTheCrownTop()
        {
            var shape = new TreeShape();
            var skeleton = new TreeSkeleton(shape, 9u);
            var tree = new FloraInstance(new Vector3(5f, 1f, -2f), 0.3f, 1.2f, 1f, 0f, 0);
            var grove = new GameObject("grove");
            var colliders = new TreeColliders();
            try
            {
                colliders.Build(grove.transform, new[] { tree }, new[] { skeleton }, shape);
                var capsules = grove.GetComponentsInChildren<CapsuleCollider>();
                Assert.That(capsules, Is.Not.Empty);
                var stemRadius = skeleton.Axes.Where(axis => axis.Order == 0).Max(axis => axis.Nodes[0].Radius) * tree.Scale;
                Assert.That(capsules.All(capsule => Mathf.Abs(capsule.radius - stemRadius) < Tolerance), Is.True);
                var top = capsules.Max(capsule => capsule.bounds.max.y);
                Assert.That(top, Is.GreaterThanOrEqualTo(tree.Position.y + shape.height * tree.Scale - Tolerance));
                var bottom = capsules.Min(capsule => capsule.bounds.min.y);
                Assert.That(bottom, Is.LessThanOrEqualTo(tree.Position.y));
            }
            finally
            {
                colliders.Clear();
                Object.DestroyImmediate(grove);
            }
        }
    }
}
