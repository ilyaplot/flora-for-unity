using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Flora
{
    /// <summary>How finely one tuft is built: rows along a leaf, vertices across it, and how many leaves are kept.</summary>
    public readonly struct BushDetail
    {
        public BushDetail(int rows, int columns, int leafStep, float widthBoost, bool spikes = true, float keep = 1f)
        {
            if (keep <= 0f || keep > 1f) throw new ArgumentOutOfRangeException(nameof(keep), keep, "Keep is above 0, at most 1.");
            if (rows < 2) throw new ArgumentOutOfRangeException(nameof(rows), rows, "A leaf needs at least two rows.");
            if (columns < 2) throw new ArgumentOutOfRangeException(nameof(columns), columns, "A leaf needs at least two columns.");
            if (leafStep < 1) throw new ArgumentOutOfRangeException(nameof(leafStep), leafStep, "Leaf step starts at one.");
            Rows = rows;
            Columns = columns;
            LeafStep = leafStep;
            WidthBoost = widthBoost;
            Spikes = spikes;
            Keep = keep;
        }

        public int Rows { get; }
        public int Columns { get; }

        /// <summary>1 keeps every leaf, 2 every other one.</summary>
        public int LeafStep { get; }

        /// <summary>Leaves are this much wider, so a tuft with fewer leaves covers the same ground from afar.</summary>
        public float WidthBoost { get; }

        /// <summary>Whether a tuft's flower spikes are drawn at this level: far away their thin stems only flicker.</summary>
        public bool Spikes { get; }

        /// <summary>Share of the leaves held, the first ones in the order far tufts drop leaves in (FloraLod.hlsl).</summary>
        public float Keep { get; }

        /// <summary>How many of a tuft's leaves this level holds; as FloraLodKeeps, at least one.</summary>
        public int KeptOf(int count) => Math.Max(1, Mathf.CeilToInt(count * Keep));
    }

    /// <summary>
    /// Builds tufts of one kind into a single mesh, each tuft at each detail level as its own submesh, so one mesh
    /// and one material draw every tuft of the kind. All detail levels of one seed share the same leaves, so a tuft
    /// does not change its look when it switches level.
    /// Vertex data the bush shader reads: uv0.x - across the leaf, uv0.y - along the blade, 0 at its base and 1 at its
    /// tip, below 0 on the stalk; uv1.x - along the whole leaf, uv1.y - the leaf's own random number; colour r - the
    /// same random number, g - how open to the sky, b - how old the leaf is, a - 1 on a leaf, 0.5 on a fallen blade, 0 on a flower spike.
    /// </summary>
    public sealed class BushMeshBuilder
    {
        private const float HalfPi = 0.5f * Mathf.PI;
        private const float BaseWidthShare = 0.12f;
        private const float BaseShade = 0.35f;
        private const float InnerShade = 0.8f;
        // A straight stalk needs fewer rows than the curved blade: it gets this share of rows for its share of length.
        private const float StalkRowShare = 0.5f;
        // With a stalk the blade keeps at least two segments, so it has a widest middle at every detail level.
        private const int MinBladeSegments = 2;
        private const int TrianglesPerQuad = 2;
        private const int CornersPerTriangle = 3;
        private const float LitterMark = 0.5f;

        private readonly List<Vector3> positions = new List<Vector3>();
        private readonly List<Vector2> leafUvs = new List<Vector2>();
        private readonly List<Vector2> bendUvs = new List<Vector2>();
        // xyz - from the leaf's midrib to the vertex, along which far leaves are widened; w - the leaf's place in the
        // order far tufts drop leaves in (FloraLod.hlsl).
        private readonly List<Vector4> lodData = new List<Vector4>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<int[]> submeshes = new List<int[]>();
        private readonly List<int> indices = new List<int>();
        // Every detail level of a tuft has the same leaves; they are laid out once per seed.
        private readonly Dictionary<uint, LeafPlan[]> plans = new Dictionary<uint, LeafPlan[]>();

        public int SubmeshCount => submeshes.Count;

        /// <summary>Adds one tuft at one detail level as the next submesh.</summary>
        public void AddTuft(BushShape shape, uint seed, BushDetail detail)
        {
            if (shape == null) throw new ArgumentNullException(nameof(shape));
            shape.Validate();
            if (!plans.TryGetValue(seed, out var leaves))
            {
                leaves = BushLeafLayout.Plan(shape, seed);
                plans.Add(seed, leaves);
            }

            indices.Clear();
            var spikeShape = shape.HasSpikes ? shape.spikes.StemShape(shape) : null;
            var litterShape = shape.HasLitter ? shape.litter.LyingShape(shape) : null;
            var ranks = BushLodOrder.Ranks(leaves.Length);
            var kept = detail.KeptOf(leaves.Length);
            for (var index = 0; index < leaves.Length; index += detail.LeafStep)
            {
                if (ranks[index] >= kept) continue;
                var leaf = leaves[index];
                if (leaf.Kind == LeafKind.Leaf) AddLeaf(shape, leaf, detail, ranks[index]);
                else if (leaf.Kind == LeafKind.Litter) AddLeaf(litterShape, leaf, detail, ranks[index]);
                else if (detail.Spikes) AddLeaf(spikeShape, leaf, detail, ranks[index]);
            }
            submeshes.Add(indices.ToArray());
        }

        public Mesh Build(string name)
        {
            if (submeshes.Count == 0) throw new InvalidOperationException("Add at least one tuft before building the mesh.");
            var mesh = new Mesh { name = name, indexFormat = positions.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(positions);
            mesh.SetUVs(0, leafUvs);
            mesh.SetUVs(1, bendUvs);
            mesh.SetUVs(2, lodData);
            mesh.SetColors(colors);
            mesh.subMeshCount = submeshes.Count;
            for (var index = 0; index < submeshes.Count; index++)
                mesh.SetTriangles(submeshes[index], index, false);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void AddLeaf(BushShape shape, LeafPlan leaf, BushDetail detail, float lodRank)
        {
            var outward = new Vector3(Mathf.Cos(leaf.Yaw), 0f, Mathf.Sin(leaf.Yaw));
            var open = leaf.Openness;
            var spine = BushLeafSpine.Plan(shape, outward, open, BushLeafLayout.LengthAt(open, leaf.LengthScale), leaf.Side);
            var firstVertex = positions.Count;
            var stalkSegments = StalkSegments(shape.stalk, detail.Rows - 1);

            for (var row = 0; row < detail.Rows; row++)
            {
                var along = AlongAt(row, detail.Rows - 1, stalkSegments, shape.stalk);
                var leafRow = BushLeafRow.At(shape, leaf, spine, along, detail.WidthBoost);
                var shade = Mathf.Lerp(BaseShade, 1f, Mathf.Sqrt(along)) * Mathf.Lerp(InnerShade, 1f, open);
                for (var column = 0; column < detail.Columns; column++)
                {
                    var across = column / (float)(detail.Columns - 1);
                    var point = leafRow.PointAcross(shape, leaf, 2f * across - 1f);
                    positions.Add(point);
                    var fromMidrib = point - leafRow.PointAcross(shape, leaf, 0f);
                    lodData.Add(new Vector4(fromMidrib.x, fromMidrib.y, fromMidrib.z, lodRank));
                    leafUvs.Add(new Vector2(across, leafRow.BladeAlong));
                    bendUvs.Add(new Vector2(along, leaf.Random));
                    colors.Add(new Color(leaf.Random, shade, open, KindMark(leaf.Kind)));
                }
            }

            AddQuads(firstVertex, detail.Rows, detail.Columns);
        }

        /// <summary>Vertex colour alpha the shader tells the parts apart by: 1 a leaf, 0.5 a fallen blade, 0 a flower spike.</summary>
        private static float KindMark(LeafKind kind) => kind == LeafKind.Leaf ? 1f : kind == LeafKind.Litter ? LitterMark : 0f;

        /// <summary>How many of a leaf's segments go to its stalk: none without one, else at least one, leaving the blade two.</summary>
        private static int StalkSegments(float stalk, int segments)
        {
            if (stalk <= 0f) return 0;
            var wanted = Mathf.RoundToInt(segments * stalk * StalkRowShare);
            return Mathf.Max(1, Mathf.Min(wanted, segments - MinBladeSegments));
        }

        /// <summary>Where a row sits along the whole leaf: the stalk's rows share its length, the blade's rows the rest.</summary>
        private static float AlongAt(int row, int segments, int stalkSegments, float stalk)
        {
            if (stalkSegments == 0) return row / (float)segments;
            if (row <= stalkSegments) return stalk * row / stalkSegments;
            return stalk + (1f - stalk) * (row - stalkSegments) / (segments - stalkSegments);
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

        /// <summary>
        /// Leaf width at a point along it, share of the widest. roundness 0 - a long taper to the base and a pointed
        /// tip; 1 - an oval, full from near the base almost to the tip, which ends in a short point.
        /// </summary>
        internal static float WidthAt(float along, float widestAt, float roundness)
        {
            if (along <= widestAt)
            {
                var rise = along / widestAt;
                var taper = rise * rise * (3f - 2f * rise);
                var oval = Mathf.Sqrt(1f - (1f - rise) * (1f - rise));
                return Mathf.Lerp(BaseWidthShare, 1f, Mathf.Lerp(taper, oval, roundness));
            }

            var fall = (along - widestAt) / (1f - widestAt);
            return Mathf.Lerp(Mathf.Cos(fall * HalfPi), Mathf.Sqrt(Mathf.Max(0f, 1f - fall * fall)), roundness);
        }
    }
}
