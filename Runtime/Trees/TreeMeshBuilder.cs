using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Flora
{
    /// <summary>How finely one detail level of a tree is built.</summary>
    internal readonly struct TreeDetail
    {
        public TreeDetail(int barkSides, float minBarkRadius, int leafStep)
        {
            BarkSides = barkSides;
            MinBarkRadius = minBarkRadius;
            LeafStep = leafStep;
        }

        /// <summary>Sides of the bark tube.</summary>
        public int BarkSides { get; }
        /// <summary>Axes thinner than this at the base are left out, metres.</summary>
        public float MinBarkRadius { get; }
        /// <summary>Every this many leaves one is kept, larger, so the crown keeps its fullness.</summary>
        public int LeafStep { get; }
        public float LeafScale => Mathf.Sqrt(LeafStep);
    }

    /// <summary>
    /// Builds the bark and the leaves of trees from their skeletons, every variant at every detail level, as two meshes
    /// whose submesh <c>variant * levels + level</c> is that variant at that level. Vertices carry what the shaders
    /// need for the wind: UV1 - metres along the limb and its phase, UV2 - metres along the twig and its phase,
    /// UV3 - along the leaf and its random, colour red - how open the point is to the sky.
    /// </summary>
    internal sealed class TreeMeshBuilder
    {
        private const float FullTurn = 360f;
        private const float BarkOpennessFloor = 0.55f;
        private const float LeafOpennessFloor = 0.3f;
        private const uint ClusterSeedStep = 2654435761u;
        private const float InnerClusterShare = 0.35f;
        // Leaf card corners in order round the card; the quad joins the first to the last through the opposite one.
        private static readonly Vector2[] CardCorners = { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
        private const int CardOpposite = 2;
        private const int CardLast = 3;

        private readonly Part bark = new Part();
        private readonly Part leaves = new Part();

        public void AddTree(TreeSkeleton skeleton, TreeShape shape, TreeDetail detail, float barkTileMetres)
        {
            bark.BeginSubmesh();
            foreach (var axis in skeleton.Axes)
                if (axis.Nodes[0].Radius >= detail.MinBarkRadius) AddTube(axis, skeleton, detail.BarkSides, barkTileMetres);
            bark.EndSubmesh();

            leaves.BeginSubmesh();
            var leafIndex = 0;
            for (var cluster = 0; cluster < skeleton.Clusters.Count; cluster++)
                AddCluster(skeleton.Clusters[cluster], skeleton, shape, detail, (uint)(cluster + 1) * ClusterSeedStep, ref leafIndex);
            leaves.EndSubmesh();
        }

        /// <summary>A level drawn by something else, such as the far picture: no bark and no leaves.</summary>
        public void AddEmptyLevel()
        {
            bark.BeginSubmesh();
            bark.EndSubmesh();
            leaves.BeginSubmesh();
            leaves.EndSubmesh();
        }

        public Mesh BuildBark(string name) => bark.Build(name);

        public Mesh BuildLeaves(string name) => leaves.Build(name);

        private void AddTube(TreeAxis axis, TreeSkeleton skeleton, int sides, float barkTileMetres)
        {
            var nodes = axis.Nodes;
            var first = bark.VertexCount;
            var side = Vector3.Cross(Direction(nodes, 0), Vector3.forward);
            if (side.sqrMagnitude < Mathf.Epsilon) side = Vector3.right;
            side.Normalize();
            var along = 0f;
            var circumference = 2f * Mathf.PI * nodes[0].Radius;
            var repeats = Mathf.Max(1f, Mathf.Round(circumference / barkTileMetres));
            for (var index = 0; index < nodes.Count; index++)
            {
                var node = nodes[index];
                var heading = Direction(nodes, index);
                // Carry the side round the bend, so the bark does not twist from ring to ring.
                side = Vector3.ProjectOnPlane(side, heading).normalized;
                if (index > 0) along += Vector3.Distance(nodes[index - 1].Position, node.Position);
                var openness = Mathf.Lerp(BarkOpennessFloor, 1f, skeleton.Openness(node.Position));
                for (var corner = 0; corner <= sides; corner++)
                {
                    var share = corner / (float)sides;
                    var outward = Quaternion.AngleAxis(share * FullTurn, heading) * side;
                    var tangent = Vector3.Cross(heading, outward);
                    bark.Add(node.Position + outward * node.Radius, outward, new Vector4(tangent.x, tangent.y, tangent.z, 1f),
                        new Vector2(share * repeats, along / barkTileMetres), Wind(axis, node), Vector2.zero, openness);
                }
            }

            var ring = sides + 1;
            for (var index = 0; index < nodes.Count - 1; index++)
            for (var corner = 0; corner < sides; corner++)
            {
                var lower = first + index * ring + corner;
                var upper = lower + ring;
                bark.Quad(lower, upper, upper + 1, lower + 1);
            }
        }

        private void AddCluster(TreeCluster cluster, TreeSkeleton skeleton, TreeShape shape, TreeDetail detail, uint seed, ref int leafIndex)
        {
            var random = new FloraRandom(seed);
            var halfCone = shape.clusterCone * 0.5f;
            for (var leaf = 0; leaf < shape.leavesPerCluster; leaf++)
            {
                // Draw every number before deciding to keep the leaf, so each level keeps the same leaves where they were.
                var azimuth = random.Range(0f, FullTurn);
                var cosine = Mathf.Lerp(1f, Mathf.Cos(halfCone * Mathf.Deg2Rad), random.Value());
                var reach = random.Range(InnerClusterShare, 1f);
                var roll = random.Range(0f, FullTurn);
                var leafRandom = random.Value();
                var lengthJitter = random.Range(0.8f, 1.2f);
                if (leafIndex++ % detail.LeafStep != 0) continue;

                var outward = TreeSkeleton.Turn(cluster.Direction, Mathf.Acos(cosine) * Mathf.Rad2Deg, azimuth);
                var across = Quaternion.AngleAxis(roll, outward) * Vector3.Cross(outward, Mathf.Abs(outward.y) < 0.99f ? Vector3.up : Vector3.right).normalized;
                var facing = shape.leafFacing;
                var lengthAxis = Vector3.Slerp(outward, across, facing).normalized;
                var widthAxis = Vector3.Cross(lengthAxis, facing > 0.5f ? outward : across).normalized;
                var length = shape.leafLength * lengthJitter * detail.LeafScale;
                var width = shape.leafWidth * lengthJitter * detail.LeafScale;
                var centre = cluster.Node.Position + outward * (shape.clusterRadius * reach * facing + length * 0.5f * (1f - facing));
                var normal = Vector3.Cross(widthAxis, lengthAxis).normalized;
                if (Vector3.Dot(normal, outward) < 0f) normal = -normal;
                var openness = Mathf.Lerp(LeafOpennessFloor, 1f, skeleton.Openness(centre));
                var wind = Wind(cluster.Axis, cluster.Node);
                var tangent = new Vector4(widthAxis.x, widthAxis.y, widthAxis.z, 1f);
                var bottom = centre - lengthAxis * (length * 0.5f);
                var top = centre + lengthAxis * (length * 0.5f);
                var halfWidth = widthAxis * (width * 0.5f);
                var first = leaves.VertexCount;
                foreach (var corner in CardCorners)
                {
                    var position = Vector3.Lerp(bottom, top, corner.y) + halfWidth * (corner.x * 2f - 1f);
                    leaves.Add(position, normal, tangent, corner, wind, new Vector2(corner.y, leafRandom), openness);
                }

                leaves.Quad(first, first + CardLast, first + CardOpposite, first + 1);
            }
        }

        private static Vector4 Wind(TreeAxis axis, TreeNode node) =>
            new Vector4(node.LimbDistance, axis.LimbPhase, node.TwigDistance, axis.TwigPhase);

        private static Vector3 Direction(List<TreeNode> nodes, int index)
        {
            var from = nodes[Mathf.Max(index - 1, 0)].Position;
            var to = nodes[Mathf.Min(index + 1, nodes.Count - 1)].Position;
            var direction = to - from;
            return direction.sqrMagnitude > Mathf.Epsilon ? direction.normalized : Vector3.up;
        }

        /// <summary>One mesh being filled: vertices, and triangles in submeshes.</summary>
        private sealed class Part
        {
            private readonly List<Vector3> positions = new List<Vector3>();
            private readonly List<Vector3> normals = new List<Vector3>();
            private readonly List<Vector4> tangents = new List<Vector4>();
            private readonly List<Vector2> uvs = new List<Vector2>();
            private readonly List<Vector2> limbs = new List<Vector2>();
            private readonly List<Vector2> twigs = new List<Vector2>();
            private readonly List<Vector2> leafData = new List<Vector2>();
            private readonly List<Color> colors = new List<Color>();
            private readonly List<int> indices = new List<int>();
            private readonly List<SubMeshDescriptor> submeshes = new List<SubMeshDescriptor>();
            private int submeshStart;

            public int VertexCount => positions.Count;

            public void BeginSubmesh() => submeshStart = indices.Count;

            public void EndSubmesh() =>
                submeshes.Add(new SubMeshDescriptor(submeshStart, indices.Count - submeshStart));

            public void Add(Vector3 position, Vector3 normal, Vector4 tangent, Vector2 uv, Vector4 wind, Vector2 leaf, float openness)
            {
                positions.Add(position);
                normals.Add(normal);
                tangents.Add(tangent);
                uvs.Add(uv);
                limbs.Add(new Vector2(wind.x, wind.y));
                twigs.Add(new Vector2(wind.z, wind.w));
                leafData.Add(leaf);
                colors.Add(new Color(openness, 0f, 0f, 1f));
            }

            public void Quad(int first, int second, int third, int fourth)
            {
                indices.Add(first);
                indices.Add(second);
                indices.Add(third);
                indices.Add(first);
                indices.Add(third);
                indices.Add(fourth);
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(positions);
                mesh.SetNormals(normals);
                mesh.SetTangents(tangents);
                mesh.SetUVs(0, uvs);
                mesh.SetUVs(1, limbs);
                mesh.SetUVs(2, twigs);
                mesh.SetUVs(3, leafData);
                mesh.SetColors(colors);
                mesh.SetIndexBufferParams(indices.Count, IndexFormat.UInt32);
                mesh.SetIndexBufferData(indices, 0, 0, indices.Count);
                mesh.subMeshCount = submeshes.Count;
                for (var submesh = 0; submesh < submeshes.Count; submesh++) mesh.SetSubMesh(submesh, submeshes[submesh]);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
