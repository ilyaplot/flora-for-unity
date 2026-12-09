using System;
using UnityEngine;

namespace Flora
{
    /// <summary>How finely one detail level of a tuft is built; see <see cref="BushDetail"/>.</summary>
    [Serializable]
    public sealed class BushLevel
    {
        private const float MinKeep = 0.02f;

        private const int MinRows = 2;
        private const int MinColumns = 2;

        /// <summary>For Unity's serializer, which fills the fields itself.</summary>
        public BushLevel()
        {
        }

        public BushLevel(int rows, int columns, int leafStep, float widthBoost, bool spikes, bool thick = false, bool thorns = false)
        {
            this.rows = rows;
            this.columns = columns;
            this.leafStep = leafStep;
            this.widthBoost = widthBoost;
            this.spikes = spikes;
            this.thick = thick;
            this.thorns = thorns;
        }

        [Tooltip("Rows along a leaf.")]
        [Min(MinRows)] public int rows;

        [Tooltip("Vertices across a leaf: 2 a flat strip, 3 folded along the midrib.")]
        [Min(MinColumns)] public int columns;

        [Tooltip("1 keeps every leaf, 2 every other one.")]
        [Min(1)] public int leafStep;

        [Tooltip("Leaves are this much wider, so a tuft with fewer leaves covers the same ground from afar.")]
        [Min(1f)] public float widthBoost;

        [Tooltip("Whether flower spikes are drawn at this level.")]
        public bool spikes;

        [Tooltip("Whether thick leaves get their underside at this level; without it they are drawn as two-sided sheets.")]
        public bool thick;

        [Tooltip("Whether teeth along the leaf edges and the tip spine are built at this level; far away they are smaller than a pixel.")]
        public bool thorns;

        [Tooltip("Share of the leaves this level holds, the first ones in the order far tufts drop leaves in. Set it no lower than the share the material's levels of detail draw where this level starts, or leaves pop out.")]
        [Range(MinKeep, 1f)] public float keep = 1f;

        public BushDetail ToDetail() => new BushDetail(rows, columns, leafStep, widthBoost, thick, thorns, spikes, keep);
    }

    /// <summary>
    /// The four detail levels of one kind of tuft, from near to far. A rosette of twenty broad leaves needs many rows
    /// for its wavy edges; a grass tuft of hundreds of thin blades needs few rows and drops most blades far away.
    /// </summary>
    [Serializable]
    public sealed class BushLevels
    {
        public const int Count = 4;

        // Edge waves show only with three or four rows to a wave.
        private const int FineRows = 20;
        private const int FineColumns = 5;
        private const int MediumRows = 10;
        private const int MediumColumns = 3;
        private const int CoarseRows = 4;
        private const int CoarseColumns = 3;
        private const int CoarseLeafStep = 2;
        private const float CoarseWidthBoost = 1.35f;
        // Far away every second leaf is left, wider, as a flat diamond: three rows keep the arch and the widest middle,
        // two rows would lay a zero-width leaf flat on the ground. A leaf with a stalk spends one row on it.
        private const int FarRows = 4;
        private const int FarColumns = 2;
        private const int FarLeafStep = 2;
        private const float FarWidthBoost = 1.8f;

        public BushLevel fine = new BushLevel(FineRows, FineColumns, 1, 1f, true, thick: true, thorns: true);
        public BushLevel medium = new BushLevel(MediumRows, MediumColumns, 1, 1f, true, thick: true);
        public BushLevel coarse = new BushLevel(CoarseRows, CoarseColumns, CoarseLeafStep, CoarseWidthBoost, true);
        public BushLevel far = new BushLevel(FarRows, FarColumns, FarLeafStep, FarWidthBoost, true);

        public BushDetail[] ToDetails() => new[] { fine.ToDetail(), medium.ToDetail(), coarse.ToDetail(), far.ToDetail() };
    }
}
