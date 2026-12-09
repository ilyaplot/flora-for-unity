using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Flora
{
    /// <summary>How finely one tuft is built: rows along a leaf, vertices across it, and how many leaves are kept.</summary>
    public readonly struct BushDetail
    {
        public BushDetail(int rows, int columns, int leafStep, float widthBoost)
        {
            if (rows < 2) throw new ArgumentOutOfRangeException(nameof(rows), rows, "A leaf needs at least two rows.");
            if (columns < 2) throw new ArgumentOutOfRangeException(nameof(columns), columns, "A leaf needs at least two columns.");
            if (leafStep < 1) throw new ArgumentOutOfRangeException(nameof(leafStep), leafStep, "Leaf step starts at one.");
            Rows = rows;
            Columns = columns;
            LeafStep = leafStep;
            WidthBoost = widthBoost;
        }

        public int Rows { get; }
        public int Columns { get; }

        /// <summary>1 keeps every leaf, 2 every other one.</summary>
        public int LeafStep { get; }

        /// <summary>Leaves are this much wider, so a tuft with fewer leaves covers the same ground from afar.</summary>
        public float WidthBoost { get; }
    }

    /// <summary>
    /// Builds tufts of one kind into a single mesh, each tuft at each detail level as its own submesh, so one mesh
    /// and one material draw every tuft of the kind. All detail levels of one seed share the same leaves, so a tuft
    /// does not change its look when it switches level.
    /// Vertex data the bush shader reads: uv0 - across and along the leaf; uv1.x - along the leaf, uv1.y - the
    /// leaf's own random number; colour r - the same random number, g - how open to the sky, b - how old the leaf is.
    /// </summary>
    public sealed class BushMeshBuilder
    {
        private const float GoldenAngle = 2.39996323f;
        private const float FullTurn = 2f * Mathf.PI;
        private const float HalfPi = 0.5f * Mathf.PI;
        private const float BaseRingShare = 0.05f;
        private const float InnerReachShare = 0.18f;
        private const float InnerControlReach = 0.08f;
        private const float OuterControlReach = 0.5f;
        private const float InnerControlHeight = 0.8f;
        private const float OuterControlHeight = 0.62f;
        private const float OuterTipHeight = 0.55f;
        private const float InnerLengthShare = 0.85f;
        // Young leaves in the middle are smoother than the old ones at the rim.
        private const float InnerWaveShare = 0.35f;
        private const float LengthJitter = 0.2f;
        private const float WidthJitter = 0.2f;
        private const float YawJitter = 0.35f;
        private const float TwistJitter = 0.5f;
        private const float BaseWidthShare = 0.12f;
        private const float WaveEdgePower = 1.5f;
        private const float BaseShade = 0.35f;
        private const float InnerShade = 0.8f;
        private const int TrianglesPerQuad = 2;
        private const int CornersPerTriangle = 3;

        private readonly List<Vector3> positions = new List<Vector3>();
        private readonly List<Vector2> leafUvs = new List<Vector2>();
        private readonly List<Vector2> bendUvs = new List<Vector2>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<int[]> submeshes = new List<int[]>();
        private readonly List<int> indices = new List<int>();

        public int SubmeshCount => submeshes.Count;

        /// <summary>Adds one tuft at one detail level as the next submesh.</summary>
        public void AddTuft(BushShape shape, uint seed, BushDetail detail)
        {
            if (shape == null) throw new ArgumentNullException(nameof(shape));
            shape.Validate();
            var leaves = PlanLeaves(shape, seed);
            indices.Clear();
            for (var index = 0; index < leaves.Length; index += detail.LeafStep)
                AddLeaf(shape, leaves[index], detail);
            submeshes.Add(indices.ToArray());
        }

        public Mesh Build(string name)
        {
            if (submeshes.Count == 0) throw new InvalidOperationException("Add at least one tuft before building the mesh.");
            var mesh = new Mesh { name = name, indexFormat = positions.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(positions);
            mesh.SetUVs(0, leafUvs);
            mesh.SetUVs(1, bendUvs);
            mesh.SetColors(colors);
            mesh.subMeshCount = submeshes.Count;
            for (var index = 0; index < submeshes.Count; index++)
                mesh.SetTriangles(submeshes[index], index, false);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static LeafPlan[] PlanLeaves(BushShape shape, uint seed)
        {
            var random = new FloraRandom(seed);
            var startYaw = random.Range(0f, FullTurn);
            var leaves = new LeafPlan[shape.leafCount];
            var lastLeaf = Mathf.Max(1, shape.leafCount - 1);
            for (var index = 0; index < leaves.Length; index++)
            {
                var variation = shape.leafVariation;
                leaves[index] = new LeafPlan(
                    yaw: startYaw + index * GoldenAngle + random.Range(-YawJitter, YawJitter) * variation,
                    openness: Mathf.Clamp01((float)index / lastLeaf + random.Range(-variation, variation) / lastLeaf),
                    lengthScale: 1f + random.Range(-LengthJitter, LengthJitter) * variation,
                    widthScale: 1f + random.Range(-WidthJitter, WidthJitter) * variation,
                    twist: random.Range(-TwistJitter, TwistJitter) * variation,
                    leftWavePhase: random.Range(0f, FullTurn),
                    rightWavePhase: random.Range(0f, FullTurn),
                    random: random.Value());
            }

            return leaves;
        }

        private void AddLeaf(BushShape shape, LeafPlan leaf, BushDetail detail)
        {
            var outward = new Vector3(Mathf.Cos(leaf.Yaw), 0f, Mathf.Sin(leaf.Yaw));
            var flatSide = new Vector3(-outward.z, 0f, outward.x);
            var open = leaf.Openness;
            var length = Mathf.Lerp(InnerLengthShare, 1f, open) * leaf.LengthScale;
            var reach = Mathf.Lerp(InnerReachShare, 1f, open) * shape.spread * length;
            var tipHeight = shape.height * length * Mathf.Lerp(1f, OuterTipHeight * (1f - shape.droop), open * open);
            var start = outward * (shape.spread * BaseRingShare);
            var control = outward * (reach * Mathf.Lerp(InnerControlReach, OuterControlReach, open))
                          + Vector3.up * (shape.height * length * Mathf.Lerp(InnerControlHeight, OuterControlHeight, open));
            var tip = outward * reach + Vector3.up * tipHeight;
            var width = shape.leafWidth * leaf.WidthScale * detail.WidthBoost;
            var firstVertex = positions.Count;

            for (var row = 0; row < detail.Rows; row++)
            {
                var along = row / (float)(detail.Rows - 1);
                var spine = Bezier(start, control, tip, along);
                var forward = BezierTangent(start, control, tip, along).normalized;
                var side = (flatSide * Mathf.Cos(leaf.Twist) + Vector3.up * Mathf.Sin(leaf.Twist)).normalized;
                var face = Vector3.Cross(side, forward).normalized;
                side = Vector3.Cross(forward, face);
                var halfWidth = 0.5f * width * WidthAt(along, shape.widestAt);
                var envelope = Mathf.Sin(along * Mathf.PI);
                var shade = Mathf.Lerp(BaseShade, 1f, Mathf.Sqrt(along)) * Mathf.Lerp(InnerShade, 1f, open);

                for (var column = 0; column < detail.Columns; column++)
                {
                    var across = column / (float)(detail.Columns - 1);
                    var signedAcross = 2f * across - 1f;
                    var edge = Mathf.Abs(signedAcross);
                    var phase = signedAcross < 0f ? leaf.LeftWavePhase : leaf.RightWavePhase;
                    var wave = shape.edgeWaveHeight * Mathf.Lerp(InnerWaveShare, 1f, open) * Mathf.Pow(edge, WaveEdgePower) * envelope
                               * Mathf.Sin(FullTurn * shape.edgeWaves * along + phase);
                    var lift = shape.cup * 2f * halfWidth * edge * edge + wave;
                    positions.Add(spine + side * (signedAcross * halfWidth) + face * lift);
                    leafUvs.Add(new Vector2(across, along));
                    bendUvs.Add(new Vector2(along, leaf.Random));
                    colors.Add(new Color(leaf.Random, shade, open, 1f));
                }
            }

            AddQuads(firstVertex, detail.Rows, detail.Columns);
        }

        private void AddQuads(int firstVertex, int rows, int columns)
        {
            indices.Capacity = Math.Max(indices.Capacity, indices.Count + (rows - 1) * (columns - 1) * TrianglesPerQuad * CornersPerTriangle);
            for (var row = 0; row < rows - 1; row++)
            for (var column = 0; column < columns - 1; column++)
            {
                var corner = firstVertex + row * columns + column;
                var nextRow = corner + columns;
                // Clockwise seen from the leaf's upper face, so Unity's normals point out of it.
                indices.Add(corner);
                indices.Add(corner + 1);
                indices.Add(nextRow);
                indices.Add(corner + 1);
                indices.Add(nextRow + 1);
                indices.Add(nextRow);
            }
        }

        /// <summary>Leaf width at a point along it, share of the widest: a long taper to the base, a pointed tip.</summary>
        internal static float WidthAt(float along, float widestAt)
        {
            if (along <= widestAt)
            {
                var rise = along / widestAt;
                return Mathf.Lerp(BaseWidthShare, 1f, rise * rise * (3f - 2f * rise));
            }

            var fall = (along - widestAt) / (1f - widestAt);
            return Mathf.Cos(fall * HalfPi);
        }

        private static Vector3 Bezier(Vector3 start, Vector3 control, Vector3 end, float along)
        {
            var rest = 1f - along;
            return rest * rest * start + 2f * rest * along * control + along * along * end;
        }

        private static Vector3 BezierTangent(Vector3 start, Vector3 control, Vector3 end, float along) =>
            2f * (1f - along) * (control - start) + 2f * along * (end - control);

        private readonly struct LeafPlan
        {
            public LeafPlan(float yaw, float openness, float lengthScale, float widthScale, float twist,
                float leftWavePhase, float rightWavePhase, float random)
            {
                Yaw = yaw;
                Openness = openness;
                LengthScale = lengthScale;
                WidthScale = widthScale;
                Twist = twist;
                LeftWavePhase = leftWavePhase;
                RightWavePhase = rightWavePhase;
                Random = random;
            }

            public float Yaw { get; }

            /// <summary>0 - a young leaf standing up in the middle, 1 - an old one spread out at the rim.</summary>
            public float Openness { get; }

            public float LengthScale { get; }
            public float WidthScale { get; }
            public float Twist { get; }
            public float LeftWavePhase { get; }
            public float RightWavePhase { get; }
            public float Random { get; }
        }
    }
}
