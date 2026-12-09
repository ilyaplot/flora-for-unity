using System;
using System.Collections.Generic;
using UnityEngine;

namespace Flora
{
    /// <summary>
    /// How plants of one kind gather on the ground: in groups, big ones in the middle of a group, or one by one far
    /// apart. Low tufts stand in many small groups; a grove is one wide group with wide spacing; large desert plants
    /// stand alone.
    /// </summary>
    [Serializable]
    public sealed class FloraScatterSettings
    {
        private const int DefaultGroupCount = 24;
        private const int DefaultMinTufts = 3;
        private const int DefaultMaxTufts = 8;
        private const float DefaultGroupRadius = 1.2f;
        private const float DefaultSpacing = 0.45f;
        private const float DefaultMinScale = 0.75f;
        private const float DefaultMaxScale = 1.15f;
        private const float DefaultHeightVariation = 0.15f;
        private const float DefaultRimShrink = 0.25f;

        [Tooltip("Plants stand one by one instead of in groups: up to Group Count of them, no two closer than Spacing. The group numbers, Height Variation and Rim Shrink are not used then.")]
        public bool alone;

        [Tooltip("Groups of tufts in the area; plants at most when they stand alone.")]
        [Min(0)] public int groupCount = DefaultGroupCount;

        // The "from" and "to" pairs below are ranges in either order: a slider dragged past its partner just turns
        // the range around instead of breaking the tufts.
        [Tooltip("Fewest tufts in one group.")]
        [Min(1)] public int minTufts = DefaultMinTufts;

        [Tooltip("Most tufts in one group.")]
        [Min(1)] public int maxTufts = DefaultMaxTufts;

        [Tooltip("How far the tufts of a group stand from its middle, metres.")]
        [Min(0f)] public float groupRadius = DefaultGroupRadius;

        [Tooltip("Tufts of one group stand at least this far apart, metres; plants that stand alone, from every other plant.")]
        [Min(0f)] public float spacing = DefaultSpacing;

        [Min(0.01f)] public float minScale = DefaultMinScale;
        [Min(0.01f)] public float maxScale = DefaultMaxScale;

        [Tooltip("Tufts are taller or squatter than the shape by up to this share.")]
        [Range(0f, 0.5f)] public float heightVariation = DefaultHeightVariation;

        [Tooltip("Tufts at the rim of a group are smaller by this share than the one in the middle.")]
        [Range(0f, 0.9f)] public float rimShrink = DefaultRimShrink;

        public float LargestScale => Mathf.Max(minScale, maxScale);
        public int FewestTufts => Mathf.Min(minTufts, maxTufts);
        public int MostTufts => Mathf.Max(minTufts, maxTufts);
    }

    /// <summary>
    /// Lays plants out on the ground in groups or one by one. The same seed and the same ground give the same plants
    /// every time. Ground height and where plants may grow come from outside, so the scatter does not care what the
    /// ground is.
    /// </summary>
    public static class FloraScatter
    {
        /// <summary>
        /// Variant count for a kind that builds every plant on its own instead of picking from prebuilt variants:
        /// <see cref="FloraInstance.Variant"/> is then the plant's own random number to build it from.
        /// </summary>
        public const int EveryPlantItsOwn = 0;

        private const int AttemptsPerGroup = 8;
        private const int AttemptsPerTuft = 6;
        private const int AttemptsPerLonePlant = 40;
        // Tufts gather towards the middle of a group: radius = random ^ this.
        private const float CentreBias = 0.75f;
        private const float FullTurn = 2f * Mathf.PI;

        /// <param name="area">Where groups may start, world X and Z.</param>
        /// <param name="heightAt">Ground height at a point.</param>
        /// <param name="variantCount">Prebuilt variants of the kind, or <see cref="EveryPlantItsOwn"/>.</param>
        /// <param name="chanceAt">0..1, how likely a group or a lone plant grows at a point: 0 never, 1 always.</param>
        public static List<FloraInstance> Scatter(Rect area, FloraScatterSettings settings, int variantCount, uint seed,
            Func<Vector2, float> heightAt, Func<Vector2, float> chanceAt)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (heightAt == null) throw new ArgumentNullException(nameof(heightAt));
            if (chanceAt == null) throw new ArgumentNullException(nameof(chanceAt));
            if (variantCount < EveryPlantItsOwn) throw new ArgumentOutOfRangeException(nameof(variantCount), variantCount, "A variant count cannot be negative.");

            var random = new FloraRandom(seed);
            return settings.alone
                ? ScatterAlone(area, settings, variantCount, ref random, heightAt, chanceAt)
                : ScatterGroups(area, settings, variantCount, ref random, heightAt, chanceAt);
        }

        private static List<FloraInstance> ScatterGroups(Rect area, FloraScatterSettings settings, int variantCount,
            ref FloraRandom random, Func<Vector2, float> heightAt, Func<Vector2, float> chanceAt)
        {
            var tufts = new List<FloraInstance>();
            var group = new List<Vector2>();
            for (var groupIndex = 0; groupIndex < settings.groupCount; groupIndex++)
            {
                if (!TryPickGroupCentre(area, chanceAt, ref random, out var centre)) continue;
                group.Clear();
                var tuftCount = settings.FewestTufts + random.Index(settings.MostTufts - settings.FewestTufts + 1);
                for (var tuftIndex = 0; tuftIndex < tuftCount; tuftIndex++)
                {
                    if (!TryPlaceTuft(centre, settings, group, ref random, out var spot)) continue;
                    group.Add(spot);
                    var rim = settings.groupRadius > 0f ? Vector2.Distance(spot, centre) / settings.groupRadius : 0f;
                    var scale = random.Range(settings.minScale, settings.maxScale) * (1f - settings.rimShrink * rim);
                    var heightScale = 1f + random.Range(-settings.heightVariation, settings.heightVariation);
                    tufts.Add(new FloraInstance(
                        new Vector3(spot.x, heightAt(spot), spot.y),
                        random.Range(0f, FullTurn),
                        scale,
                        heightScale,
                        random.Value(),
                        VariantOf(random.NextUInt(), variantCount)));
                }
            }

            return tufts;
        }

        private static List<FloraInstance> ScatterAlone(Rect area, FloraScatterSettings settings, int variantCount,
            ref FloraRandom random, Func<Vector2, float> heightAt, Func<Vector2, float> chanceAt)
        {
            var plants = new List<FloraInstance>();
            var spots = new List<Vector2>();
            var spacingSquared = settings.spacing * settings.spacing;
            var attempts = settings.groupCount * AttemptsPerLonePlant;
            for (var attempt = 0; attempt < attempts && plants.Count < settings.groupCount; attempt++)
            {
                // Every attempt draws the same five numbers, kept or not: the spot, the turn, the size and the plant's own
                // number. Tint and the chance roll come from the plant's own number and draw nothing more.
                var spot = new Vector2(random.Range(area.xMin, area.xMax), random.Range(area.yMin, area.yMax));
                var yaw = random.Range(0f, FullTurn);
                var scale = random.Range(settings.minScale, settings.maxScale);
                var own = random.NextUInt();
                var ownRandom = new FloraRandom(own);
                var tint = ownRandom.Value();
                if (ownRandom.Value() >= chanceAt(spot) || !IsClear(spot, spots, spacingSquared)) continue;
                spots.Add(spot);
                plants.Add(new FloraInstance(new Vector3(spot.x, heightAt(spot), spot.y), yaw, scale, 1f, tint,
                    VariantOf(own, variantCount)));
            }

            return plants;
        }

        private static int VariantOf(uint draw, int variantCount) =>
            variantCount == EveryPlantItsOwn ? unchecked((int)draw) : (int)(draw % (uint)variantCount);

        private static bool TryPickGroupCentre(Rect area, Func<Vector2, float> chanceAt, ref FloraRandom random, out Vector2 centre)
        {
            for (var attempt = 0; attempt < AttemptsPerGroup; attempt++)
            {
                centre = new Vector2(random.Range(area.xMin, area.xMax), random.Range(area.yMin, area.yMax));
                if (random.Value() < chanceAt(centre)) return true;
            }

            centre = default;
            return false;
        }

        private static bool TryPlaceTuft(Vector2 centre, FloraScatterSettings settings, List<Vector2> group,
            ref FloraRandom random, out Vector2 spot)
        {
            var spacingSquared = settings.spacing * settings.spacing;
            for (var attempt = 0; attempt < AttemptsPerTuft; attempt++)
            {
                var angle = random.Range(0f, FullTurn);
                var distance = settings.groupRadius * Mathf.Pow(random.Value(), CentreBias);
                spot = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
                if (IsClear(spot, group, spacingSquared)) return true;
            }

            spot = default;
            return false;
        }

        private static bool IsClear(Vector2 spot, List<Vector2> group, float spacingSquared)
        {
            foreach (var other in group)
                if ((other - spot).sqrMagnitude < spacingSquared) return false;
            return true;
        }
    }
}
