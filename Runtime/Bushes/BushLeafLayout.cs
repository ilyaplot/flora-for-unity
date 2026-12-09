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
        // A thick leaf is checked by a ring round it: edge, upper midrib, edge, keel below, and back to the first edge.
        private static readonly float[] RingAcross = { -1f, 0f, 1f, 0f, -1f };
        private static readonly bool[] RingBelow = { false, false, false, true, false };
        private const float CheckedFromAlong = 0.18f;
        // Thick leaves sit packed into a solid heart at the base, as on Agave, and part only further out.
        private const float ThickCheckedFromAlong = 0.35f;
        // Leaves that pass through each other are turned apart by this much a pass, half each, until none do.
        private const float TurnStep = 0.05f;
        private const int Passes = 40;
        // At full Outward the share of upright leaves falls as the fourth power: most leaves arch out.
        private const float FountainPower = 3f;
        // Young leaves standing packed in the heart may find no room by turning: then the younger of a pair still
        // passing through each other is made this much smaller a pass, as it is nested inside the older one.
        private const float NestShare = 0.9f;
        // Dead leaves: share of a full turn they may stray from even spacing, and how short a broken one may be.
        private const float DeadYawJitter = 0.3f;
        private const float DeadShortest = 0.35f;
        private const float DeadLongest = 0.6f;
        // A dead leaf has dried and shrunk across.
        private const float DeadWidthShare = 0.5f;

        public static float LengthAt(float openness, float lengthScale) => Mathf.Lerp(InnerLengthShare, 1f, openness) * lengthScale;

        public static LeafPlan[] Plan(BushShape shape, uint seed)
        {
            var random = new FloraRandom(seed);
            var startYaw = random.Range(0f, FullTurn);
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

            BreakLeaves(shape, leaves, ref random);
            if (shape.untangle && !TurnApart(shape, leaves)) NestApart(shape, leaves);
            return AddSpikes(shape, AddDeadLeaves(shape, leaves, ref random), ref random);
        }

        /// <summary>
        /// Breaks a few of the outer, older leaves, spread over the outer half; they are turned apart with the rest, so a
        /// broken leaf bent down does not pass through the leaves below it.
        /// </summary>
        private static void BreakLeaves(BushShape shape, LeafPlan[] leaves, ref FloraRandom random)
        {
            if (shape.brokenLeaves == 0) return;
            var outerHalf = leaves.Length / 2;
            var step = Mathf.Max(1, outerHalf / shape.brokenLeaves);
            for (var broken = 0; broken < shape.brokenLeaves && broken * step < outerHalf; broken++)
            {
                var index = leaves.Length - 1 - broken * step - (int)(random.Value() * (step - 1));
                leaves[index] = leaves[index].Broken();
            }
        }

        /// <summary>
        /// Dead leaves hang from the base down to the ground and lie on it under the living ones, shorter than them,
        /// evenly spaced with some jitter; they are not turned apart, since nothing lies below them.
        /// </summary>
        private static LeafPlan[] AddDeadLeaves(BushShape shape, LeafPlan[] living, ref FloraRandom random)
        {
            if (shape.deadLeaves == 0) return living;
            var leaves = new LeafPlan[living.Length + shape.deadLeaves];
            living.CopyTo(leaves, 0);
            var startYaw = random.Range(0f, FullTurn);
            for (var index = 0; index < shape.deadLeaves; index++)
            {
                var yaw = startYaw + FullTurn * (index + random.Range(-DeadYawJitter, DeadYawJitter)) / shape.deadLeaves;
                leaves[living.Length + index] = new LeafPlan(yaw, 1f, random.Range(DeadShortest, DeadLongest), DeadWidthShare,
                    random.Range(-TwistJitter, TwistJitter), random.Range(0f, FullTurn), random.Range(0f, FullTurn), random.Value(),
                    LeafKind.Dead);
            }

            return leaves;
        }

        /// <summary>Flower spikes come after the leaves, each on its stem, leaning out no further than the spikes may.</summary>
        private static LeafPlan[] AddSpikes(BushShape shape, LeafPlan[] leaves, ref FloraRandom random)
        {
            if (!shape.HasSpikes) return leaves;
            var all = new LeafPlan[leaves.Length + shape.spikes.count];
            leaves.CopyTo(all, 0);
            var variation = shape.leafVariation;
            for (var index = 0; index < shape.spikes.count; index++)
                all[leaves.Length + index] = new LeafPlan(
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

        /// <summary>Turns leaves that pass through each other apart; false when some still do after the last pass.</summary>
        private static bool TurnApart(BushShape shape, LeafPlan[] leaves)
        {
            var columns = ColumnsOf(shape);
            var strips = new Vector3[leaves.Length][];
            var lows = new Vector3[leaves.Length];
            var highs = new Vector3[leaves.Length];
            for (var leaf = 0; leaf < leaves.Length; leaf++) Outline(shape, leaves[leaf], out strips[leaf], out lows[leaf], out highs[leaf]);

            // A pair is checked again only if one of its leaves turned since the pair was last found clear: the
            // result is the same as checking every pair every pass, but leaves that cannot get clear of each other
            // no longer cost a full check of the tuft on every pass.
            var turnedLastPass = new bool[leaves.Length];
            var turnedThisPass = new bool[leaves.Length];
            for (var leaf = 0; leaf < leaves.Length; leaf++) turnedLastPass[leaf] = true;
            for (var pass = 0; pass < Passes; pass++)
            {
                var turned = false;
                for (var first = 0; first < leaves.Length; first++)
                for (var second = first + 1; second < leaves.Length; second++)
                {
                    if (!turnedLastPass[first] && !turnedLastPass[second] && !turnedThisPass[first] && !turnedThisPass[second]) continue;
                    if (!Overlap(lows[first], highs[first], lows[second], highs[second])) continue;
                    if (!BushLeafCrossing.Cross(strips[first], strips[second], columns)) continue;
                    var apart = Mathf.DeltaAngle(leaves[first].Yaw * Mathf.Rad2Deg, leaves[second].Yaw * Mathf.Rad2Deg);
                    var direction = apart >= 0f ? 1f : -1f;
                    leaves[first] = leaves[first].WithYaw(leaves[first].Yaw - 0.5f * TurnStep * direction);
                    leaves[second] = leaves[second].WithYaw(leaves[second].Yaw + 0.5f * TurnStep * direction);
                    Outline(shape, leaves[first], out strips[first], out lows[first], out highs[first]);
                    Outline(shape, leaves[second], out strips[second], out lows[second], out highs[second]);
                    turnedThisPass[first] = true;
                    turnedThisPass[second] = true;
                    turned = true;
                }

                if (!turned) return true;
                (turnedLastPass, turnedThisPass) = (turnedThisPass, turnedLastPass);
                System.Array.Clear(turnedThisPass, 0, turnedThisPass.Length);
            }

            return false;
        }

        /// <summary>Makes the younger leaf of each pair still passing through each other smaller, pass by pass.</summary>
        private static void NestApart(BushShape shape, LeafPlan[] leaves)
        {
            var columns = ColumnsOf(shape);
            var strips = new Vector3[leaves.Length][];
            var lows = new Vector3[leaves.Length];
            var highs = new Vector3[leaves.Length];
            for (var leaf = 0; leaf < leaves.Length; leaf++) Outline(shape, leaves[leaf], out strips[leaf], out lows[leaf], out highs[leaf]);
            for (var pass = 0; pass < Passes; pass++)
            {
                var nested = false;
                for (var first = 0; first < leaves.Length; first++)
                for (var second = first + 1; second < leaves.Length; second++)
                {
                    if (!Overlap(lows[first], highs[first], lows[second], highs[second])) continue;
                    if (!BushLeafCrossing.Cross(strips[first], strips[second], columns)) continue;
                    var younger = leaves[first].Openness <= leaves[second].Openness ? first : second;
                    leaves[younger] = leaves[younger].Smaller(NestShare);
                    Outline(shape, leaves[younger], out strips[younger], out lows[younger], out highs[younger]);
                    nested = true;
                }

                if (!nested) return;
            }
        }

        /// <summary>Points across each row of a leaf's outline: three for a thin leaf, a ring for a thick one.</summary>
        internal static int ColumnsOf(BushShape shape) => shape.thickness > 0f ? RingAcross.Length : CheckColumns;

        /// <summary>A coarse copy of the leaf's surface above its base, rows by <see cref="ColumnsOf"/>, and the box around it.</summary>
        internal static void Outline(BushShape shape, LeafPlan leaf, out Vector3[] strip, out Vector3 low, out Vector3 high)
        {
            var outward = new Vector3(Mathf.Cos(leaf.Yaw), 0f, Mathf.Sin(leaf.Yaw));
            var spine = BushLeafSpine.Plan(shape, leaf, outward);
            var columns = ColumnsOf(shape);
            var thick = shape.thickness > 0f;
            strip = new Vector3[CheckRows * columns];
            low = Vector3.positiveInfinity;
            high = Vector3.negativeInfinity;
            for (var row = 0; row < CheckRows; row++)
            {
                var along = Mathf.Lerp(thick ? ThickCheckedFromAlong : CheckedFromAlong, 1f, row / (CheckRows - 1f));
                var leafRow = BushLeafRow.At(shape, leaf, spine, along, 1f);
                for (var column = 0; column < columns; column++)
                {
                    var point = !thick ? leafRow.PointAcross(shape, leaf, 2f * column / (CheckColumns - 1f) - 1f)
                        : RingBelow[column] ? leafRow.PointBelow(shape, leaf, RingAcross[column])
                        : leafRow.PointAcross(shape, leaf, RingAcross[column]);
                    strip[row * columns + column] = point;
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
        // An old leaf or blade that died and lies on the ground round the base.
        Dead
    }

    internal readonly struct LeafPlan
    {
        private const float SideSalt = 7.31f;

        public LeafPlan(float yaw, float openness, float lengthScale, float widthScale, float twist,
            float leftWavePhase, float rightWavePhase, float random, LeafKind kind = LeafKind.Leaf, bool broken = false)
        {
            Kind = kind;
            IsBroken = broken;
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

        /// <summary>An old leaf that died and lies on the ground.</summary>
        public bool Dead => Kind == LeafKind.Dead;

        /// <summary>A living leaf broken partway and bent down to the ground.</summary>
        public bool IsBroken { get; }

        /// <summary>-1..1, which way and how far the leaf curves sideways; drawn from its random apart from its colour.</summary>
        public float Side => Mathf.Repeat(Random * SideSalt, 1f) * 2f - 1f;

        public LeafPlan WithYaw(float yaw) =>
            new LeafPlan(yaw, Openness, LengthScale, WidthScale, Twist, LeftWavePhase, RightWavePhase, Random, Kind, IsBroken);

        /// <summary>The same leaf, shorter and narrower by this share.</summary>
        public LeafPlan Smaller(float share) =>
            new LeafPlan(Yaw, Openness, LengthScale * share, WidthScale * share, Twist, LeftWavePhase, RightWavePhase, Random, Kind, IsBroken);

        public LeafPlan Broken() =>
            new LeafPlan(Yaw, Openness, LengthScale, WidthScale, Twist, LeftWavePhase, RightWavePhase, Random, Kind, true);
    }
}
