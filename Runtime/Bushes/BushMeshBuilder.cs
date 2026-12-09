using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace Flora
{
    /// <summary>
    /// How finely one tuft is built: rows along a leaf, vertices across it, how many leaves are kept, and whether thick
    /// leaves keep their underside and their teeth and spines, which far away are smaller than a pixel.
    /// </summary>
    public readonly struct BushDetail
    {
        public BushDetail(int rows, int columns, int leafStep, float widthBoost, bool thick = false, bool thorns = false,
            bool spikes = true, float keep = 1f)
        {
            if (keep <= 0f || keep > 1f) throw new ArgumentOutOfRangeException(nameof(keep), keep, "Keep is above 0, at most 1.");
            if (rows < 2) throw new ArgumentOutOfRangeException(nameof(rows), rows, "A leaf needs at least two rows.");
            if (columns < 2) throw new ArgumentOutOfRangeException(nameof(columns), columns, "A leaf needs at least two columns.");
            if (leafStep < 1) throw new ArgumentOutOfRangeException(nameof(leafStep), leafStep, "Leaf step starts at one.");
            Rows = rows;
            Columns = columns;
            LeafStep = leafStep;
            WidthBoost = widthBoost;
            Thick = thick;
            Thorns = thorns;
            Spikes = spikes;
            Keep = keep;
        }

        public int Rows { get; }
        public int Columns { get; }

        /// <summary>1 keeps every leaf, 2 every other one.</summary>
        public int LeafStep { get; }

        /// <summary>Leaves are this much wider, so a tuft with fewer leaves covers the same ground from afar.</summary>
        public float WidthBoost { get; }

        /// <summary>A thick leaf gets its underside; otherwise it is drawn as a two-sided sheet.</summary>
        public bool Thick { get; }

        /// <summary>Teeth along the edges and the spine at the tip are built.</summary>
        public bool Thorns { get; }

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
    /// same random number, g - how open to the sky, b - how old the leaf is, a - which part of the tuft the vertex is on
    /// (<see cref="LivingLeafPart"/> and the others); uv2.xyz - from the leaf's midrib to the vertex, along which far
    /// leaves are widened, uv2.w - the leaf's place in the order far tufts drop leaves in (FloraLod.hlsl).
    /// </summary>
    public sealed class BushMeshBuilder
    {
        private const float HalfPi = 0.5f * Mathf.PI;
        private const float BaseWidthShare = 0.12f;
        // Vertex colour alpha, which the shader tells the parts of a tuft apart by (BushCommon.hlsl).
        internal const float LivingLeafPart = 1f;
        internal const float DeadLeafPart = 0.5f;
        internal const float FlowerSpikePart = 0.25f;
        internal const float ThornPart = 0f;
        private const float BaseShade = 0.35f;
        private const float InnerShade = 0.8f;
        // A straight stalk needs fewer rows than the curved blade: it gets this share of rows for its share of length.
        private const float StalkRowShare = 0.5f;
        // With a stalk the blade keeps at least two segments, so it has a widest middle at every detail level.
        private const int MinBladeSegments = 2;
        private const int TrianglesPerQuad = 2;
        private const int CornersPerTriangle = 3;

        private readonly List<Vector3> positions = new List<Vector3>();
        private readonly List<Vector2> leafUvs = new List<Vector2>();
        private readonly List<Vector2> bendUvs = new List<Vector2>();
        // xyz - from the leaf's midrib to the vertex, along which far leaves are widened; w - the leaf's place in the
        // order far tufts drop leaves in (FloraLod.hlsl).
        private readonly List<Vector4> lodData = new List<Vector4>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<int[]> submeshes = new List<int[]>();
        private readonly List<int> indices = new List<int>();
        // The place in the drop order of the leaf being built; its teeth and spine share it.
        private float leafLodRank;
        // Every detail level of a tuft has the same leaves; they are laid out once per seed.
        private readonly Dictionary<uint, LeafPlan[]> plans = new Dictionary<uint, LeafPlan[]>();

        public int SubmeshCount => submeshes.Count;

        /// <summary>
        /// Lays out the leaves of several tufts at once on worker threads. The layout is plain arithmetic and the
        /// slowest step of a rebuild for many thick, wide leaves; tufts added later with these seeds reuse it.
        /// </summary>
        public void PlanLeaves(BushShape shape, IReadOnlyList<uint> seeds)
        {
            if (shape == null) throw new ArgumentNullException(nameof(shape));
            if (seeds == null) throw new ArgumentNullException(nameof(seeds));
            shape.Validate();
            var planned = new LeafPlan[seeds.Count][];
            Parallel.For(0, seeds.Count, index => planned[index] = BushLeafLayout.Plan(shape, seeds[index]));
            for (var index = 0; index < seeds.Count; index++) plans[seeds[index]] = planned[index];
        }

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
            var ranks = BushLodOrder.Ranks(leaves.Length);
            var kept = detail.KeptOf(leaves.Length);
            for (var index = 0; index < leaves.Length; index += detail.LeafStep)
            {
                if (ranks[index] >= kept) continue;
                var leaf = leaves[index];
                if (!leaf.IsSpike) AddLeaf(shape, leaf, detail, ranks[index]);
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
            var spine = BushLeafSpine.Plan(shape, leaf, outward);
            var firstVertex = positions.Count;
            leafLodRank = lodRank;
            var stalkSegments = StalkSegments(shape.stalk, detail.Rows - 1);

            var thick = detail.Thick && shape.thickness > 0f;
            AddSurface(shape, leaf, spine, detail, stalkSegments, false);
            AddQuads(firstVertex, detail.Rows, detail.Columns, false);
            if (thick)
            {
                var underside = positions.Count;
                AddSurface(shape, leaf, spine, detail, stalkSegments, true);
                AddQuads(underside, detail.Rows, detail.Columns, true);
            }

            if (detail.Thorns) BushThorns.Add(shape, leaf, spine, this);
        }

        private void AddSurface(BushShape shape, LeafPlan leaf, BushLeafSpine spine, BushDetail detail, int stalkSegments, bool underside)
        {
            var open = leaf.Openness;
            for (var row = 0; row < detail.Rows; row++)
            {
                var along = AlongAt(row, detail.Rows - 1, stalkSegments, shape.stalk);
                var leafRow = BushLeafRow.At(shape, leaf, spine, along, detail.WidthBoost);
                for (var column = 0; column < detail.Columns; column++)
                {
                    var across = column / (float)(detail.Columns - 1);
                    var signedAcross = 2f * across - 1f;
                    var point = underside ? leafRow.PointBelow(shape, leaf, signedAcross) : leafRow.PointAcross(shape, leaf, signedAcross);
                    var midrib = underside ? leafRow.PointBelow(shape, leaf, 0f) : leafRow.PointAcross(shape, leaf, 0f);
                    AddVertex(point, point - midrib, new Vector2(across, leafRow.BladeAlong), along, leaf, PartOf(leaf));
                }
            }
        }

        /// <summary>Adds one vertex of a leaf, a tooth or a spine and returns its number.</summary>
        /// <param name="fromMidrib">From the leaf's midrib to the vertex: far away the vertex moves out along it as the
        /// leaf widens.</param>
        /// <param name="along">0 at the leaf's base, 1 at its tip.</param>
        /// <param name="part">Vertex alpha: <see cref="LivingLeafPart"/>, <see cref="DeadLeafPart"/>,
        /// <see cref="FlowerSpikePart"/> or <see cref="ThornPart"/>.</param>
        internal int AddVertex(Vector3 position, Vector3 fromMidrib, Vector2 leafUv, float along, LeafPlan leaf, float part)
        {
            var open = leaf.Openness;
            var shade = Mathf.Lerp(BaseShade, 1f, Mathf.Sqrt(Mathf.Clamp01(along))) * Mathf.Lerp(InnerShade, 1f, open);
            positions.Add(position);
            lodData.Add(new Vector4(fromMidrib.x, fromMidrib.y, fromMidrib.z, leafLodRank));
            leafUvs.Add(leafUv);
            bendUvs.Add(new Vector2(along, leaf.Random));
            colors.Add(new Color(leaf.Random, shade, open, part));
            return positions.Count - 1;
        }

        internal void AddTriangle(int first, int second, int third)
        {
            indices.Add(first);
            indices.Add(second);
            indices.Add(third);
        }

        private static float PartOf(LeafPlan leaf) => leaf.Dead ? DeadLeafPart : leaf.IsSpike ? FlowerSpikePart : LivingLeafPart;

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

        /// <param name="underside">Wound the other way, so the underside's normals point down out of the leaf.</param>
        private void AddQuads(int firstVertex, int rows, int columns, bool underside)
        {
            indices.Capacity = Math.Max(indices.Capacity, indices.Count + (rows - 1) * (columns - 1) * TrianglesPerQuad * CornersPerTriangle);
            for (var row = 0; row < rows - 1; row++)
            for (var column = 0; column < columns - 1; column++)
            {
                var corner = firstVertex + row * columns + column;
                var nextRow = corner + columns;
                // Clockwise seen from the leaf's upper face, so Unity's normals point out of it.
                if (underside)
                {
                    AddTriangle(corner, nextRow, corner + 1);
                    AddTriangle(corner + 1, nextRow, nextRow + 1);
                    continue;
                }

                AddTriangle(corner, corner + 1, nextRow);
                AddTriangle(corner + 1, nextRow + 1, nextRow);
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
