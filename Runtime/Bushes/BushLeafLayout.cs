using UnityEngine;

namespace Flora
{
    /// <summary>
    /// Where the leaves of one tuft go: around the centre by the golden angle, young ones in the middle, old ones at
    /// the rim, each a little different. Then leaves that would pass through each other are turned apart, so one lies
    /// beside or over another, as in a real tuft. Done once when the tuft is built; drawing costs nothing more.
    /// </summary>
    internal static class BushLeafLayout
    {
        private const float GoldenAngle = 2.39996323f;
        private const float FullTurn = 2f * Mathf.PI;
        private const float InnerLengthShare = 0.85f;
        private const float LengthJitter = 0.2f;
        private const float WidthJitter = 0.2f;
        private const float YawJitter = 0.35f;
        private const float TwistJitter = 0.5f;
        // Rows along each leaf checked against the other leaves; the base, where all leaves meet, is left out.
        private const int CheckRows = 14;
        private const int CheckColumns = 3;
        private const float CheckedFromAlong = 0.18f;
        // Leaves that pass through each other are turned apart by this much a pass, half each, until none do.
        private const float TurnStep = 0.05f;
        private const int Passes = 40;
        // At full Outward the share of upright leaves falls as the fourth power: most leaves arch out.
        private const float FountainPower = 3f;
        // Fallen blades lie fully open, a few a little less so they do not all reach the same ring.
        private const float LitterLowestOpenness = 0.8f;

        public static float LengthAt(float openness, float lengthScale) => Mathf.Lerp(InnerLengthShare, 1f, openness) * lengthScale;

        public static LeafPlan[] Plan(BushShape shape, uint seed)
        {
            var random = new FloraRandom(seed);
            var startYaw = random.Range(0f, FullTurn);
            var spikeCount = shape.HasSpikes ? shape.spikes.count : 0;
            var litterCount = shape.HasLitter ? shape.litter.count : 0;
            var leaves = new LeafPlan[shape.leafCount];
            var lastLeaf = Mathf.Max(1, shape.leafCount - 1);
            var variation = shape.leafVariation;
            for (var index = 0; index < leaves.Length; index++)
            {
                leaves[index] = new LeafPlan(
                    yaw: startYaw + index * GoldenAngle + random.Range(-YawJitter, YawJitter) * variation,
                    openness: Outward(Mathf.Clamp01((float)index / lastLeaf + random.Range(-variation, variation) / lastLeaf), shape.outward),
                    lengthScale: 1f + random.Range(-LengthJitter, LengthJitter) * variation,
                    widthScale: 1f + random.Range(-WidthJitter, WidthJitter) * variation,
                    twist: random.Range(-TwistJitter, TwistJitter) * variation,
                    leftWavePhase: random.Range(0f, FullTurn),
                    rightWavePhase: random.Range(0f, FullTurn),
                    random: random.Value());
            }

            if (shape.untangle) TurnApart(shape, leaves);
            if (spikeCount + litterCount == 0) return leaves;
            var all = new LeafPlan[leaves.Length + litterCount + spikeCount];
            leaves.CopyTo(all, 0);
            for (var index = 0; index < litterCount; index++)
                all[leaves.Length + index] = new LeafPlan(
                    yaw: random.Range(0f, FullTurn),
                    openness: random.Range(LitterLowestOpenness, 1f),
                    lengthScale: 1f + random.Range(-LengthJitter, LengthJitter) * variation,
                    widthScale: 1f + random.Range(-WidthJitter, WidthJitter) * variation,
                    twist: random.Range(-TwistJitter, TwistJitter) * variation,
                    leftWavePhase: 0f,
                    rightWavePhase: 0f,
                    random: random.Value(),
                    kind: LeafKind.Litter);
            for (var index = 0; index < spikeCount; index++)
                all[leaves.Length + litterCount + index] = new LeafPlan(
                    yaw: random.Range(0f, FullTurn),
                    openness: random.Range(0f, shape.spikes.lean),
                    lengthScale: 1f + random.Range(-LengthJitter, LengthJitter) * variation,
                    widthScale: 1f + random.Range(-WidthJitter, WidthJitter) * variation,
                    twist: 0f,
                    leftWavePhase: 0f,
                    rightWavePhase: 0f,
                    random: random.Value(),
                    kind: LeafKind.Spike);
            return all;
        }

        /// <summary>Spreads the leaves' openness towards the rim: 0 leaves it even, 1 opens most leaves like a fountain.</summary>
        internal static float Outward(float openness, float outward) =>
            1f - Mathf.Pow(1f - openness, 1f + outward * FountainPower);

        /// <summary>Half the width of a leaf at a point along it, on the blade or on the stalk.</summary>
        public static float HalfWidthAt(BushShape shape, LeafPlan leaf, float along, float widthBoost)
        {
            if (shape.stalk > 0f && along < shape.stalk) return 0.5f * shape.stalkWidth;
            var bladeAlong = shape.stalk > 0f ? (along - shape.stalk) / (1f - shape.stalk) : along;
            var width = shape.leafWidth * leaf.WidthScale * Mathf.Lerp(shape.youngLeafWidth, 1f, leaf.Openness) * widthBoost;
            return 0.5f * Mathf.Max(shape.stalk > 0f ? shape.stalkWidth : 0f, width * BushMeshBuilder.WidthAt(bladeAlong, shape.widestAt, shape.roundness));
        }

        private static void TurnApart(BushShape shape, LeafPlan[] leaves)
        {
            var strips = new Vector3[leaves.Length][];
            var lows = new Vector3[leaves.Length];
            var highs = new Vector3[leaves.Length];
            for (var leaf = 0; leaf < leaves.Length; leaf++) Outline(shape, leaves[leaf], out strips[leaf], out lows[leaf], out highs[leaf]);

            for (var pass = 0; pass < Passes; pass++)
            {
                var turned = false;
                for (var first = 0; first < leaves.Length; first++)
                for (var second = first + 1; second < leaves.Length; second++)
                {
                    if (!Overlap(lows[first], highs[first], lows[second], highs[second])) continue;
                    if (!BushLeafCrossing.Cross(strips[first], strips[second])) continue;
                    var apart = Mathf.DeltaAngle(leaves[first].Yaw * Mathf.Rad2Deg, leaves[second].Yaw * Mathf.Rad2Deg);
                    var direction = apart >= 0f ? 1f : -1f;
                    leaves[first] = leaves[first].WithYaw(leaves[first].Yaw - 0.5f * TurnStep * direction);
                    leaves[second] = leaves[second].WithYaw(leaves[second].Yaw + 0.5f * TurnStep * direction);
                    Outline(shape, leaves[first], out strips[first], out lows[first], out highs[first]);
                    Outline(shape, leaves[second], out strips[second], out lows[second], out highs[second]);
                    turned = true;
                }

                if (!turned) return;
            }
        }

        /// <summary>A coarse copy of the leaf's surface above its base, rows by three across, and the box around it.</summary>
        private static void Outline(BushShape shape, LeafPlan leaf, out Vector3[] strip, out Vector3 low, out Vector3 high)
        {
            var outward = new Vector3(Mathf.Cos(leaf.Yaw), 0f, Mathf.Sin(leaf.Yaw));
            var spine = BushLeafSpine.Plan(shape, outward, leaf.Openness, LengthAt(leaf.Openness, leaf.LengthScale), leaf.Side);
            strip = new Vector3[CheckRows * CheckColumns];
            low = Vector3.positiveInfinity;
            high = Vector3.negativeInfinity;
            for (var row = 0; row < CheckRows; row++)
            {
                var along = Mathf.Lerp(CheckedFromAlong, 1f, row / (CheckRows - 1f));
                var leafRow = BushLeafRow.At(shape, leaf, spine, along, 1f);
                for (var column = 0; column < CheckColumns; column++)
                {
                    var point = leafRow.PointAcross(shape, leaf, 2f * column / (CheckColumns - 1f) - 1f);
                    strip[row * CheckColumns + column] = point;
                    low = Vector3.Min(low, point);
                    high = Vector3.Max(high, point);
                }
            }
        }

        private static bool Overlap(Vector3 firstLow, Vector3 firstHigh, Vector3 secondLow, Vector3 secondHigh) =>
            firstLow.x <= secondHigh.x && secondLow.x <= firstHigh.x && firstLow.y <= secondHigh.y && secondLow.y <= firstHigh.y
            && firstLow.z <= secondHigh.z && secondLow.z <= firstHigh.z;
    }

    internal enum LeafKind
    {
        Leaf,
        Spike,
        // An old blade fallen around the base.
        Litter
    }

    internal readonly struct LeafPlan
    {
        private const float SideSalt = 7.31f;

        public LeafPlan(float yaw, float openness, float lengthScale, float widthScale, float twist,
            float leftWavePhase, float rightWavePhase, float random, LeafKind kind = LeafKind.Leaf)
        {
            Kind = kind;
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

        public LeafKind Kind { get; }

        /// <summary>A flower spike on its stem, not a leaf.</summary>
        public bool IsSpike => Kind == LeafKind.Spike;

        /// <summary>-1..1, which way and how far the leaf curves sideways; drawn from its random apart from its colour.</summary>
        public float Side => Mathf.Repeat(Random * SideSalt, 1f) * 2f - 1f;

        public LeafPlan WithYaw(float yaw) =>
            new LeafPlan(yaw, Openness, LengthScale, WidthScale, Twist, LeftWavePhase, RightWavePhase, Random, Kind);
    }
}
