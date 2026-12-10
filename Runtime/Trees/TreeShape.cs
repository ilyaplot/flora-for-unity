using System;
using UnityEngine;

namespace Flora
{
    /// <summary>
    /// What one kind of tree or branchy bush looks like. Stems rise from the ground; every axis grows child axes along
    /// its upper part, for a few orders; the last axes end in clusters of leaves. The same numbers build a broad oak
    /// (one stem, side limbs, leaf cards), a dense bush (many leaning stems, low) and a Joshua tree (children only at
    /// the tip, so axes fork; stiff blades radiating from each tip). Every tree of a kind is grown from these numbers
    /// with its own seed.
    /// </summary>
    [Serializable]
    public sealed class TreeShape
    {
        private const float DefaultHeight = 11f;
        private const float DefaultStemShare = 0.4f;
        private const float DefaultStemRadius = 0.32f;
        private const float DefaultStemLean = 4f;
        private const int DefaultOrders = 3;
        private const int DefaultChildren = 6;
        private const float DefaultChildStart = 0.3f;
        private const float DefaultChildLength = 0.6f;
        private const float DefaultChildAngle = 55f;
        private const float DefaultChildRadius = 0.55f;
        private const float DefaultTaper = 0.75f;
        private const float DefaultRise = 0.15f;
        private const float DefaultCrooked = 0.35f;
        private const float DefaultCrownWidth = 0.75f;
        private const float DefaultClusterRadius = 0.7f;
        private const int DefaultLeavesPerCluster = 9;
        private const float DefaultLeafLength = 0.55f;
        private const float DefaultLeafWidth = 0.55f;
        private const float DefaultLeafFacing = 1f;
        private const float DefaultClusterCone = 180f;
        private const float DefaultLeafyShare = 0.45f;
        private const float MinSize = 0.05f;
        private const float MinRadius = 0.001f;
        internal const int MaxSprays = 8;
        private static readonly Rect WholeTexture = new Rect(0f, 0f, 1f, 1f);
        private const int MaxStems = 12;
        private const int MaxOrders = 4;
        internal const int MaxChildren = 12;
        // A tall conifer carries far more limbs along its leader than a branch carries twigs.
        internal const int MaxLimbs = 48;
        private const float MaxLimbReach = 1.5f;
        private const int MaxLeavesPerCluster = 64;
        private const float MaxAngle = 120f;
        private const float MaxLean = 80f;
        private const float MaxCone = 360f;
        private const float DefaultRootHeight = 1f;
        private const float DefaultLitterReach = 0.9f;
        private const float MaxRootFlare = 3f;
        private const int MaxRoots = 12;
        private const int MaxLitterLeaves = 4000;
        private const int MaxLitterTwigs = 400;
        private const int MaxAtlasCells = 8;
        private const float MaxBarkBumps = 0.5f;
        private const float MaxLeafBend = 1f;

        [Tooltip("Height of the tallest stem's top, metres, before branches spread it.")]
        [Min(MinSize)] public float height = DefaultHeight;

        [Tooltip("Stems from the ground: 1 for a tree, several for a bush.")]
        [Range(1, MaxStems)] public int stems = 1;

        [Tooltip("How far stems lean out from vertical, degrees; every stem leans its own way.")]
        [Range(0f, MaxLean)] public float stemLean = DefaultStemLean;

        [Tooltip("Share of the height where the bare stem ends and the first children may start.")]
        [Range(0f, 1f)] public float childStart = DefaultChildStart;

        [Tooltip("Share of the height the stem keeps going as the leader; 1 - straight to the top, low - it splits into limbs.")]
        [Range(MinSize, 1f)] public float stemShare = DefaultStemShare;

        [Tooltip("Stem radius at the ground, metres.")]
        [Min(MinRadius)] public float stemRadius = DefaultStemRadius;

        [Tooltip("Orders of branches: 1 - limbs off the stem only, 3 - limbs, branches and twigs.")]
        [Range(1, MaxOrders)] public int orders = DefaultOrders;

        [Tooltip("Children grown by every axis.")]
        [Range(1, MaxChildren)] public int children = DefaultChildren;

        [Tooltip("Limbs off the stem, if not as many as children; 0 grows children limbs.")]
        [Range(0, MaxLimbs)] public int limbs;

        [Tooltip("How far a limb reaches towards the crown's outline, share of the way; 0 uses the child length. A conifer's limbs reach the outline while their branches stay short.")]
        [Range(0f, MaxLimbReach)] public float limbReach;

        [Tooltip("Children only at the axis tip (1) - a fork, as in a Joshua tree; 0 - spread along the whole axis.")]
        [Range(0f, 1f)] public float forkAtTip;

        [Tooltip("Child length as a share of the parent axis length.")]
        [Range(MinSize, 1.5f)] public float childLength = DefaultChildLength;

        [Tooltip("Angle between a child and its parent, degrees.")]
        [Range(0f, MaxAngle)] public float childAngle = DefaultChildAngle;

        [Tooltip("Child radius at its base as a share of the parent radius where it starts.")]
        [Range(MinSize, 1f)] public float childRadius = DefaultChildRadius;

        [Tooltip("How much thinner an axis is at its tip than at its base: 0 not at all, 1 to a point.")]
        [Range(0f, 1f)] public float taper = DefaultTaper;

        [Tooltip("How far axes curve towards the sky (above 0) or droop under their weight (below 0) along their length.")]
        [Range(-1f, 1f)] public float rise = DefaultRise;

        [Tooltip("How crooked axes are: 0 straight, 1 gnarled.")]
        [Range(0f, 1f)] public float crooked = DefaultCrooked;

        [Tooltip("Crown width against the height: limbs are trimmed or stretched to fit it.")]
        [Range(MinSize, 2f)] public float crownWidth = DefaultCrownWidth;

        [Tooltip("Share of the outer axes' length that carries leaf clusters, from the tip back.")]
        [Range(0f, 1f)] public float leafyShare = DefaultLeafyShare;

        [Tooltip("Radius of one leaf cluster, metres.")]
        [Min(MinSize)] public float clusterRadius = DefaultClusterRadius;

        [Tooltip("Leaf cards or blades in one cluster.")]
        [Range(1, MaxLeavesPerCluster)] public int leavesPerCluster = DefaultLeavesPerCluster;

        [Tooltip("Length of one leaf card or blade, metres.")]
        [Min(MinSize * MinSize)] public float leafLength = DefaultLeafLength;

        [Tooltip("Width of one leaf card or blade, metres.")]
        [Min(MinSize * MinSize)] public float leafWidth = DefaultLeafWidth;

        [Tooltip("1 - leaf cards face out of the cluster (broad leaves); 0 - blades point out of it like spikes.")]
        [Range(0f, 1f)] public float leafFacing = DefaultLeafFacing;

        [Tooltip("Around the axis tip, how wide the leaves spread, degrees: 360 a ball, 120 a tuft pointing on.")]
        [Range(0f, MaxCone)] public float clusterCone = DefaultClusterCone;

        [Tooltip("Part of the leaf texture that holds the single leaves, in texture coordinates.")]
        public Rect leafAtlasArea = WholeTexture;
        [Tooltip("The leaf texture holds this many leaves across; each leaf card shows one of them.")]
        [Range(1, MaxAtlasCells)] public int leafAtlasColumns = 1;
        [Tooltip("The leaf texture holds this many leaves up.")]
        [Range(1, MaxAtlasCells)] public int leafAtlasRows = 1;
        [Tooltip("How much a leaf curves back along its midrib, share of its length; a curved leaf is never seen as a line.")]
        [Range(0f, MaxLeafBend)] public float leafArch;
        [Tooltip("How much a leaf's sides rise into a cup across the midrib, share of its width.")]
        [Range(0f, MaxLeafBend)] public float leafCup;
        [Tooltip("How strictly branches and twigs keep inside the crown's outline: 0 lets them reach past it, 1 stops them at it.")]
        [Range(0f, 1f)] public float crownTuck;
        [Tooltip("Cards with a whole spray of leaves on each leaf cluster: they make a crown dense for a few triangles. 0 for none.")]
        [Range(0, MaxSprays)] public int spraysPerCluster;
        [Tooltip("Size of a spray card, metres.")]
        [Min(MinSize)] public float spraySize = 1f;
        [Tooltip("Part of the leaf texture that holds the sprays, in texture coordinates.")]
        public Rect sprayAtlasArea = WholeTexture;
        [Tooltip("The spray part of the texture holds this many sprays across and up.")]
        [Range(1, MaxAtlasCells)] public int sprayAtlasColumns = 1;
        [Range(1, MaxAtlasCells)] public int sprayAtlasRows = 1;
        [Tooltip("Lumps and hollows on the stem and limbs, share of their radius: the stem is not a smooth tube.")]
        [Range(0f, MaxBarkBumps)] public float barkBumps;

        [Header("Ground")]
        [Tooltip("How much wider each stem is where it meets the ground, share of its radius: the tree grows out of the ground instead of standing on it.")]
        [Range(0f, MaxRootFlare)] public float rootFlare;
        [Tooltip("Roots spreading from the stem's foot as ridges; 0 makes the foot round.")]
        [Range(0, MaxRoots)] public int roots;
        [Tooltip("The foot widens below this height, metres.")]
        [Min(MinSize)] public float rootHeight = DefaultRootHeight;
        [Tooltip("Fallen leaves lying on the ground under the crown.")]
        [Range(0, MaxLitterLeaves)] public int litterLeaves;
        [Tooltip("Fallen twigs lying on the ground under the crown.")]
        [Range(0, MaxLitterTwigs)] public int litterTwigs;
        [Tooltip("Litter lies out to this share of the crown's radius.")]
        [Range(0f, 2f)] public float litterReach = DefaultLitterReach;

        /// <summary>Throws when a number cannot make a tree, so a typo shows up at once and not as an empty grove.</summary>
        /// <summary>A separate copy, to change without touching this one.</summary>
        public TreeShape Copy() => (TreeShape)MemberwiseClone();

        public void Validate()
        {
            Require(height >= MinSize, nameof(height), height);
            Require(stems >= 1 && stems <= MaxStems, nameof(stems), stems);
            Require(stemLean >= 0f && stemLean <= MaxLean, nameof(stemLean), stemLean);
            Require(childStart >= 0f && childStart <= 1f, nameof(childStart), childStart);
            Require(stemShare >= MinSize && stemShare <= 1f, nameof(stemShare), stemShare);
            Require(stemRadius >= MinRadius, nameof(stemRadius), stemRadius);
            Require(orders >= 1 && orders <= MaxOrders, nameof(orders), orders);
            Require(children >= 1 && children <= MaxChildren, nameof(children), children);
            Require(limbs >= 0 && limbs <= MaxLimbs, nameof(limbs), limbs);
            Require(limbReach >= 0f && limbReach <= MaxLimbReach, nameof(limbReach), limbReach);
            Require(forkAtTip >= 0f && forkAtTip <= 1f, nameof(forkAtTip), forkAtTip);
            Require(childLength >= MinSize, nameof(childLength), childLength);
            Require(childAngle >= 0f && childAngle <= MaxAngle, nameof(childAngle), childAngle);
            Require(childRadius >= MinSize && childRadius <= 1f, nameof(childRadius), childRadius);
            Require(taper >= 0f && taper <= 1f, nameof(taper), taper);
            Require(rise >= -1f && rise <= 1f, nameof(rise), rise);
            Require(crooked >= 0f && crooked <= 1f, nameof(crooked), crooked);
            Require(crownWidth >= MinSize, nameof(crownWidth), crownWidth);
            Require(leafyShare >= 0f && leafyShare <= 1f, nameof(leafyShare), leafyShare);
            Require(clusterRadius >= MinSize, nameof(clusterRadius), clusterRadius);
            Require(leavesPerCluster >= 1 && leavesPerCluster <= MaxLeavesPerCluster, nameof(leavesPerCluster), leavesPerCluster);
            Require(leafLength > 0f, nameof(leafLength), leafLength);
            Require(leafWidth > 0f, nameof(leafWidth), leafWidth);
            Require(leafFacing >= 0f && leafFacing <= 1f, nameof(leafFacing), leafFacing);
            Require(clusterCone >= 0f && clusterCone <= MaxCone, nameof(clusterCone), clusterCone);
            Require(leafAtlasColumns >= 1 && leafAtlasColumns <= MaxAtlasCells, nameof(leafAtlasColumns), leafAtlasColumns);
            Require(leafAtlasRows >= 1 && leafAtlasRows <= MaxAtlasCells, nameof(leafAtlasRows), leafAtlasRows);
            Require(leafArch >= 0f && leafArch <= MaxLeafBend, nameof(leafArch), leafArch);
            Require(leafCup >= 0f && leafCup <= MaxLeafBend, nameof(leafCup), leafCup);
            Require(barkBumps >= 0f && barkBumps <= MaxBarkBumps, nameof(barkBumps), barkBumps);
            Require(rootFlare >= 0f && rootFlare <= MaxRootFlare, nameof(rootFlare), rootFlare);
            Require(roots >= 0 && roots <= MaxRoots, nameof(roots), roots);
            Require(rootHeight >= MinSize, nameof(rootHeight), rootHeight);
            Require(litterLeaves >= 0 && litterLeaves <= MaxLitterLeaves, nameof(litterLeaves), litterLeaves);
            Require(litterTwigs >= 0 && litterTwigs <= MaxLitterTwigs, nameof(litterTwigs), litterTwigs);
            Require(litterReach >= 0f, nameof(litterReach), litterReach);
            Require(spraysPerCluster >= 0 && spraysPerCluster <= MaxSprays, nameof(spraysPerCluster), spraysPerCluster);
            Require(spraySize >= MinSize, nameof(spraySize), spraySize);
            Require(crownTuck >= 0f && crownTuck <= 1f, nameof(crownTuck), crownTuck);
            Require(sprayAtlasColumns >= 1 && sprayAtlasColumns <= MaxAtlasCells, nameof(sprayAtlasColumns), sprayAtlasColumns);
            Require(sprayAtlasRows >= 1 && sprayAtlasRows <= MaxAtlasCells, nameof(sprayAtlasRows), sprayAtlasRows);
        }

        /// <summary>Where leaf <paramref name="index"/> of the texture is, in texture coordinates; leaves count left to
        /// right, top row first.</summary>
        public Rect LeafCell(int index) => Cell(leafAtlasArea, leafAtlasColumns, leafAtlasRows, index);

        /// <summary>Where spray <paramref name="index"/> of the texture is, counted like the leaves.</summary>
        public Rect SprayCell(int index) => Cell(sprayAtlasArea, sprayAtlasColumns, sprayAtlasRows, index);

        private static Rect Cell(Rect area, int columns, int rows, int index)
        {
            var cells = columns * rows;
            var cell = ((index % cells) + cells) % cells;
            var width = area.width / columns;
            var height = area.height / rows;
            var row = rows - 1 - cell / columns;
            return new Rect(area.x + cell % columns * width, area.y + row * height, width, height);
        }

        /// <summary>How far from the base a tree of this shape reaches at most, for culling.</summary>
        public float BoundingRadius => height * Mathf.Max(1f, crownWidth) + clusterRadius;

        private static void Require(bool valid, string name, object value)
        {
            if (!valid) throw new ArgumentOutOfRangeException(name, value, $"Tree shape: {name} is out of range.");
        }
    }
}
