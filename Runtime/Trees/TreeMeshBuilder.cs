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
        // Spray cards: drawn from their own random stream so the single leaves stay where they were.
        private const uint SpraySalt = 0x9E3779B9u;
        private const float SprayTilt = 35f;
        private const float SprayTwist = 40f;
        private const float SprayLift = 0.5f;
        private const float SprayBehindStalk = 0.35f;
        private const float FullTurn = 360f;
        private const float BarkOpennessFloor = 0.55f;
        private const float LeafOpennessFloor = 0.3f;
        private const uint ClusterSeedStep = 2654435761u;
        private const uint LitterSeed = 40503u;
        private const uint TwigLitterSeed = 9973u;
        private const float Half = 0.5f;
        private const float HalfTurn = 180f;
        // Broad leaves roll this far either way from facing the sky.
        private const float UprightRoll = 35f;
        private const float LeafDroop = 0.35f;
        // Only the nearest level folds its leaves; farther levels have fewer, bigger flat cards in a dense crown.
        private const int CurvedLeafStep = 1;
        private const float SmallestLeaf = 0.8f;
        private const float LargestLeaf = 1.2f;
        private readonly TreeMeshPart bark = new TreeMeshPart();
        private readonly TreeMeshPart leaves = new TreeMeshPart();

        public void AddTree(TreeSkeleton skeleton, TreeShape shape, TreeDetail detail, float barkTileMetres)
        {
            bark.BeginSubmesh();
            foreach (var axis in skeleton.Axes)
                if (axis.Nodes[0].Radius >= detail.MinBarkRadius) AddTube(axis, skeleton, shape, detail.BarkSides, barkTileMetres);
            TreeLitter.AddTwigs(bark, skeleton, shape, detail, TwigLitterSeed, barkTileMetres);
            bark.EndSubmesh();

            leaves.BeginSubmesh();
            var leafIndex = 0;
            for (var cluster = 0; cluster < skeleton.Clusters.Count; cluster++)
                AddCluster(skeleton.Clusters[cluster], skeleton, shape, detail, (uint)(cluster + 1) * ClusterSeedStep, ref leafIndex);
            TreeLitter.AddLeaves(leaves, skeleton, shape, detail, LitterSeed);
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

        private void AddTube(TreeAxis axis, TreeSkeleton skeleton, TreeShape shape, int sides, float barkTileMetres)
        {
            var nodes = TreeBarkRings.NodesOf(axis, shape);
            sides = TreeRoots.SidesOf(axis, shape, sides);
            var corners = TreeBarkRings.CornersOf(axis, shape, nodes, sides);
            var first = bark.VertexCount;
            var circumference = 2f * Mathf.PI * nodes[0].Radius;
            var repeats = Mathf.Max(1f, Mathf.Round(circumference / barkTileMetres));
            var ring = sides + 1;
            for (var index = 0; index < nodes.Count; index++)
            {
                var node = nodes[index];
                var openness = Mathf.Lerp(BarkOpennessFloor, 1f, skeleton.Openness(node.Position));
                for (var corner = 0; corner < ring; corner++)
                {
                    var point = corners[index * ring + corner];
                    var tangent = point.Tangent;
                    bark.Add(point.Position, point.Outward, new Vector4(tangent.x, tangent.y, tangent.z, 1f),
                        new Vector2(point.Share * repeats, point.Along / barkTileMetres), Wind(axis, node), Vector2.zero, openness);
                }
            }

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
            var halfCone = shape.clusterCone * Half;
            var facing = shape.leafFacing;
            var cells = shape.leafAtlasColumns * shape.leafAtlasRows;
            var wind = Wind(cluster.Axis, cluster.Node);
            for (var leaf = 0; leaf < shape.leavesPerCluster; leaf++)
            {
                // Draw every number before deciding to keep the leaf, so each level keeps the same leaves where they were.
                var along = random.Range(-shape.clusterRadius, 0f);
                var azimuth = random.Range(0f, FullTurn);
                var cosine = Mathf.Lerp(1f, Mathf.Cos(halfCone * Mathf.Deg2Rad), random.Value());
                var roll = random.Range(-1f, 1f);
                var leafRandom = random.Value();
                var sizeJitter = random.Range(SmallestLeaf, LargestLeaf);
                var cell = random.Index(cells);
                if (leafIndex++ % detail.LeafStep != 0) continue;

                // Every leaf grows from its twig: the stalk on the twig, the blade out and a little down under its weight.
                var outward = TreeSkeleton.Turn(cluster.Direction, Mathf.Acos(cosine) * Mathf.Rad2Deg, azimuth);
                var lengthAxis = (outward + Vector3.down * (LeafDroop * facing)).normalized;
                var level = Vector3.Cross(Vector3.up, lengthAxis);
                level = level.sqrMagnitude > Mathf.Epsilon ? level.normalized : Vector3.right;
                // Broad leaves turn their face to the sky; stiff spikes are turned any way round their length.
                var widthAxis = Quaternion.AngleAxis(roll * Mathf.Lerp(HalfTurn, UprightRoll, facing), lengthAxis) * level;
                var normal = Vector3.Cross(widthAxis, lengthAxis).normalized;
                if (normal.y < 0f)
                {
                    widthAxis = -widthAxis;
                    normal = -normal;
                }

                var length = shape.leafLength * sizeJitter * detail.LeafScale;
                var width = shape.leafWidth * sizeJitter * detail.LeafScale;
                var stalk = AlongTwig(cluster, -along);
                var openness = Mathf.Lerp(LeafOpennessFloor, 1f, skeleton.Openness(stalk + lengthAxis * (length * Half)));
                TreeLeafCards.Add(leaves, stalk, lengthAxis, widthAxis, normal, length, width, shape.LeafCell(cell), wind, leafRandom, openness,
                    shape.leafArch, shape.leafCup, detail.LeafStep <= CurvedLeafStep, 0f);
            }

            AddSprays(cluster, skeleton, shape, seed ^ SpraySalt, wind);
        }

        // Spray cards face out of the crown, so from outside the crown shows their full face; each is turned a little and
        // grows from the cluster's twig. They are kept at every detail level: they are the crown's mass for few triangles.
        private void AddSprays(TreeCluster cluster, TreeSkeleton skeleton, TreeShape shape, uint seed, Vector4 wind)
        {
            var random = new FloraRandom(seed);
            var sprays = shape.sprayAtlasColumns * shape.sprayAtlasRows;
            for (var spray = 0; spray < shape.spraysPerCluster; spray++)
            {
                var stalk = AlongTwig(cluster, random.Range(0f, shape.clusterRadius));
                var outward = stalk - skeleton.CrownCentre;
                outward = outward.sqrMagnitude > Mathf.Epsilon ? outward.normalized : Vector3.up;
                var normal = TreeSkeleton.Turn(outward, random.Range(0f, SprayTilt), random.Range(0f, FullTurn));
                var along = Vector3.ProjectOnPlane(cluster.Direction + Vector3.up * SprayLift, normal);
                along = along.sqrMagnitude > Mathf.Epsilon ? along.normalized : Vector3.ProjectOnPlane(Vector3.forward, normal).normalized;
                var lengthAxis = Quaternion.AngleAxis(random.Range(-SprayTwist, SprayTwist), normal) * along;
                var widthAxis = Vector3.Cross(lengthAxis, normal);
                var size = shape.spraySize * random.Range(SmallestLeaf, LargestLeaf);
                var start = stalk - lengthAxis * (size * SprayBehindStalk);
                var openness = Mathf.Lerp(LeafOpennessFloor, 1f, skeleton.Openness(start + lengthAxis * (size * Half)));
                TreeLeafCards.Add(leaves, start, lengthAxis, widthAxis, normal, size, size, shape.SprayCell(random.Index(sprays)), wind,
                    random.Value(), openness, 0f, 0f, false, 0f);
            }
        }

        // A point on the twig the cluster grows on, this far back from the cluster along the twig itself, so a leaf's
        // stalk always sits on wood.
        private static Vector3 AlongTwig(TreeCluster cluster, float back)
        {
            var nodes = cluster.Axis.Nodes;
            var nearest = 0;
            var nearestDistance = float.MaxValue;
            for (var index = 0; index < nodes.Count; index++)
            {
                var distance = (nodes[index].Position - cluster.Node.Position).sqrMagnitude;
                if (distance >= nearestDistance) continue;
                nearestDistance = distance;
                nearest = index;
            }

            var point = nodes[nearest].Position;
            for (var index = nearest; index > 0 && back > 0f; index--)
            {
                var step = nodes[index - 1].Position - point;
                var length = step.magnitude;
                if (length >= back) return point + step * (back / length);
                back -= length;
                point = nodes[index - 1].Position;
            }

            return point;
        }

        private static Vector4 Wind(TreeAxis axis, TreeNode node) =>
            new Vector4(node.LimbDistance, axis.LimbPhase, node.TwigDistance, axis.TwigPhase);
    }
}
