using System;
using System.Collections.Generic;
using UnityEngine;

namespace Flora
{
    /// <summary>
    /// Tells which draws of a <see cref="FloraGpuRenderer"/> can hold a plant this frame, so the empty ones are never
    /// sent: only the GPU knows how many plants a draw has, and an empty draw still costs a draw call in the picture and
    /// in every shadow cascade. Plants are sorted once into a few clusters for each variant. Every frame a cluster's
    /// box takes the same tests the cull shader gives its plants, never stricter, so a draw the plan leaves out is
    /// always empty.
    /// </summary>
    internal sealed class FloraDrawPlan
    {
        // A variant's plants are split over a grid this many cells a side, so a wide stand is not one loose box.
        private const int CellsPerSide = 4;
        // The CPU and the GPU round a distance differently; the plan gives way by this much, metres.
        private const float Slack = 0.01f;
        private const int MediumLevel = 1;
        private const int CoarseLevel = 2;
        private const int FarLevel = 3;

        private readonly int levelCount;
        private readonly Cluster[] clusters;
        private readonly bool[] possible;

        /// <param name="plants">Every plant the renderer draws.</param>
        public FloraDrawPlan(IReadOnlyList<FloraInstance> plants, int variantCount, int levelCount)
        {
            if (plants == null) throw new ArgumentNullException(nameof(plants));
            if (variantCount <= 0) throw new ArgumentOutOfRangeException(nameof(variantCount), variantCount, "A plan needs a variant.");
            if (levelCount <= 0) throw new ArgumentOutOfRangeException(nameof(levelCount), levelCount, "A plan needs a detail level.");
            this.levelCount = levelCount;
            possible = new bool[variantCount * levelCount];
            clusters = Group(plants, variantCount);
        }

        /// <summary>How many boxes the plants were sorted into.</summary>
        public int ClusterCount => clusters.Length;

        /// <summary>Works out the draws for this view; false when no draw can hold a plant.</summary>
        /// <param name="planes">The six planes of the view, each a normal and a distance, as the cull shader takes them.</param>
        public bool Update(Vector3 eye, IReadOnlyList<Vector4> planes, in FloraDrawSettings settings)
        {
            if (planes == null) throw new ArgumentNullException(nameof(planes));
            Array.Clear(possible, 0, possible.Length);
            var any = false;
            for (var index = 0; index < clusters.Length; index++)
            {
                ref readonly var cluster = ref clusters[index];
                var nearest = cluster.NearestTo(eye) - Slack;
                if (nearest > settings.MaxDistance || cluster.IsOutside(planes, settings)) continue;
                var last = LevelAt(cluster.FarthestFrom(eye) + Slack, settings);
                for (var level = LevelAt(nearest, settings); level <= last; level++)
                    possible[cluster.Variant * levelCount + level] = true;
                any = true;
            }

            return any;
        }

        /// <summary>Whether the last <see cref="Update"/> found that this variant can have a plant at this detail level.</summary>
        public bool CanHold(int variant, int level) => possible[variant * levelCount + level];

        /// <summary>
        /// Whether a plant of this variant grows within <paramref name="range"/> of the eye, wherever the eye looks: a
        /// shadow layer asks this, because a plant behind the camera still throws its shadow into the picture.
        /// </summary>
        public bool HasPlantsWithin(int variant, Vector3 eye, float range)
        {
            for (var index = 0; index < clusters.Length; index++)
                if (clusters[index].Variant == variant && clusters[index].NearestTo(eye) - Slack <= range)
                    return true;
            return false;
        }

        // The detail level the cull shader gives a plant this far from the eye.
        private int LevelAt(float distance, in FloraDrawSettings settings)
        {
            var level = distance < settings.FineDistance ? 0
                : distance < settings.MediumDistance ? MediumLevel
                : distance < settings.CoarseDistance ? CoarseLevel
                : FarLevel;
            return Math.Min(level, levelCount - 1);
        }

        private static Cluster[] Group(IReadOnlyList<FloraInstance> plants, int variantCount)
        {
            if (plants.Count == 0) return Array.Empty<Cluster>();
            var low = plants[0].Position;
            var high = plants[0].Position;
            foreach (var plant in plants)
            {
                low = Vector3.Min(low, plant.Position);
                high = Vector3.Max(high, plant.Position);
            }

            var builders = new Dictionary<int, ClusterBuilder>();
            foreach (var plant in plants)
            {
                if (plant.Variant >= variantCount) throw new ArgumentException($"Plant variant {plant.Variant} is outside {variantCount} variants.");
                var key = ((int)plant.Variant * CellsPerSide + Cell(plant.Position.x, low.x, high.x)) * CellsPerSide
                    + Cell(plant.Position.z, low.z, high.z);
                if (!builders.TryGetValue(key, out var builder)) builders[key] = builder = new ClusterBuilder((int)plant.Variant, plant);
                builder.Add(plant);
            }

            var result = new Cluster[builders.Count];
            var next = 0;
            foreach (var builder in builders.Values) result[next++] = builder.Build();
            return result;
        }

        private static int Cell(float value, float low, float high)
        {
            if (high <= low) return 0;
            return Mathf.Clamp((int)((value - low) / (high - low) * CellsPerSide), 0, CellsPerSide - 1);
        }

        private sealed class ClusterBuilder
        {
            private readonly int variant;
            private Vector3 low;
            private Vector3 high;
            private float lowestLift;
            private float highestLift;
            private float widestReach;

            public ClusterBuilder(int variant, FloraInstance first)
            {
                this.variant = variant;
                low = first.Position;
                high = first.Position;
                lowestLift = Lift(first);
                highestLift = lowestLift;
            }

            public void Add(FloraInstance plant)
            {
                low = Vector3.Min(low, plant.Position);
                high = Vector3.Max(high, plant.Position);
                lowestLift = Mathf.Min(lowestLift, Lift(plant));
                highestLift = Mathf.Max(highestLift, Lift(plant));
                widestReach = Mathf.Max(widestReach, plant.Scale * Mathf.Max(1f, plant.HeightScale));
            }

            public Cluster Build() => new Cluster(variant, low, high, lowestLift, highestLift, widestReach);

            private static float Lift(FloraInstance plant) => plant.Scale * plant.HeightScale;
        }

        /// <summary>The plants of one variant in one cell: a box round where they grow and the largest of their sizes.</summary>
        private readonly struct Cluster
        {
            private readonly Vector3 low;
            private readonly Vector3 high;
            // A plant's middle sits its lift times the kind's middle height above where it grows.
            private readonly float lowestLift;
            private readonly float highestLift;
            // A plant reaches this many times the kind's reach from its middle.
            private readonly float widestReach;

            public Cluster(int variant, Vector3 low, Vector3 high, float lowestLift, float highestLift, float widestReach)
            {
                Variant = variant;
                this.low = low;
                this.high = high;
                this.lowestLift = lowestLift;
                this.highestLift = highestLift;
                this.widestReach = widestReach;
            }

            public int Variant { get; }

            public float NearestTo(Vector3 point) => Vector3.Distance(point, Vector3.Max(low, Vector3.Min(point, high)));

            public float FarthestFrom(Vector3 point) =>
                Vector3.Distance(point, new Vector3(Farther(point.x, low.x, high.x), Farther(point.y, low.y, high.y), Farther(point.z, low.z, high.z)));

            /// <summary>True when every plant of the cluster, with its reach and the shadow margin, is behind one plane of the view.</summary>
            public bool IsOutside(IReadOnlyList<Vector4> planes, in FloraDrawSettings settings)
            {
                var radius = settings.PlantReach * widestReach + settings.ShadowMargin + Slack;
                var lowLift = settings.PlantMiddle * lowestLift;
                var highLift = settings.PlantMiddle * highestLift;
                var bottom = low.y + Mathf.Min(lowLift, highLift);
                var top = high.y + Mathf.Max(lowLift, highLift);
                for (var index = 0; index < planes.Count; index++)
                {
                    var plane = planes[index];
                    // The corner of the box furthest along the plane's normal: if even it is behind, the whole box is.
                    var corner = new Vector3(plane.x >= 0f ? high.x : low.x, plane.y >= 0f ? top : bottom, plane.z >= 0f ? high.z : low.z);
                    if (plane.x * corner.x + plane.y * corner.y + plane.z * corner.z + plane.w < -radius) return true;
                }

                return false;
            }

            private static float Farther(float value, float from, float to) => Mathf.Abs(value - from) > Mathf.Abs(value - to) ? from : to;
        }
    }
}
