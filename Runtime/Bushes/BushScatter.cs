using System;
using System.Collections.Generic;
using UnityEngine;

namespace Flora
{
    /// <summary>How tufts gather on the ground: in groups, never alone, big ones in the middle of a group.</summary>
    [Serializable]
    public sealed class BushScatterSettings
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

        [Tooltip("Groups of tufts in the area.")]
        [Min(0)] public int groupCount = DefaultGroupCount;

        // The "from" and "to" pairs below are ranges in either order: a slider dragged past its partner just turns
        // the range around instead of breaking the tufts.
        [Tooltip("Fewest tufts in one group.")]
        [Min(1)] public int minTufts = DefaultMinTufts;

        [Tooltip("Most tufts in one group.")]
        [Min(1)] public int maxTufts = DefaultMaxTufts;

        [Tooltip("How far the tufts of a group stand from its middle, metres.")]
        [Min(0f)] public float groupRadius = DefaultGroupRadius;

        [Tooltip("Tufts of one group stand at least this far apart, metres.")]
        [Min(0f)] public float spacing = DefaultSpacing;
        [Tooltip("Middles of two groups stand at least this far apart, metres; 0 lets groups meet. Lone plants far apart " +
                 "are groups of one with this spacing.")]
        [Min(0f)] public float groupSpacing;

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
    /// Lays tufts out on the ground in groups. The same seed and the same ground give the same tufts every time.
    /// Ground height and where tufts may grow come from outside, so the scatter does not care what the ground is.
    /// </summary>
    public static class BushScatter
    {
        private const int AttemptsPerGroup = 8;
        private const int AttemptsPerTuft = 6;
        private const int AttemptsPerSpacedGroup = 5;
        // Tufts gather towards the middle of a group: radius = random ^ this.
        private const float CentreBias = 0.75f;
        private const float FullTurn = 2f * Mathf.PI;

        /// <param name="area">Where groups may start, world X and Z.</param>
        /// <param name="heightAt">Ground height at a point.</param>
        /// <param name="chanceAt">0..1, how likely a group grows at a point: 0 never, 1 always.</param>
        public static List<BushInstance> Scatter(Rect area, BushScatterSettings settings, int variantCount, uint seed,
            Func<Vector2, float> heightAt, Func<Vector2, float> chanceAt)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (heightAt == null) throw new ArgumentNullException(nameof(heightAt));
            if (chanceAt == null) throw new ArgumentNullException(nameof(chanceAt));
            if (variantCount <= 0) throw new ArgumentOutOfRangeException(nameof(variantCount), variantCount, "Need at least one tuft variant.");

            var random = new FloraRandom(seed);
            var tufts = new List<BushInstance>();
            var group = new List<Vector2>();
            var centres = new List<Vector2>();
            var groupSpacingSquared = settings.groupSpacing * settings.groupSpacing;
            for (var groupIndex = 0; groupIndex < settings.groupCount; groupIndex++)
            {
                if (!TryPickGroupCentre(area, chanceAt, centres, groupSpacingSquared, ref random, out var centre)) continue;
                centres.Add(centre);
                group.Clear();
                var tuftCount = settings.FewestTufts + random.Index(settings.MostTufts - settings.FewestTufts + 1);
                for (var tuftIndex = 0; tuftIndex < tuftCount; tuftIndex++)
                {
                    if (!TryPlaceTuft(centre, settings, group, ref random, out var spot)) continue;
                    group.Add(spot);
                    var rim = settings.groupRadius > 0f ? Vector2.Distance(spot, centre) / settings.groupRadius : 0f;
                    var scale = random.Range(settings.minScale, settings.maxScale) * (1f - settings.rimShrink * rim);
                    var heightScale = 1f + random.Range(-settings.heightVariation, settings.heightVariation);
                    tufts.Add(new BushInstance(
                        new Vector3(spot.x, heightAt(spot), spot.y),
                        random.Range(0f, FullTurn),
                        scale,
                        heightScale,
                        random.Value(),
                        random.Index(variantCount)));
                }
            }

            return tufts;
        }

        private static bool TryPickGroupCentre(Rect area, Func<Vector2, float> chanceAt, List<Vector2> centres,
            float spacingSquared, ref FloraRandom random, out Vector2 centre)
        {
            // Far-apart groups need more tries to find a free spot; with no group spacing the draws stay as before.
            var attempts = spacingSquared > 0f ? AttemptsPerGroup * AttemptsPerSpacedGroup : AttemptsPerGroup;
            for (var attempt = 0; attempt < attempts; attempt++)
            {
                centre = new Vector2(random.Range(area.xMin, area.xMax), random.Range(area.yMin, area.yMax));
                if (random.Value() < chanceAt(centre) && IsClear(centre, centres, spacingSquared)) return true;
            }

            centre = default;
            return false;
        }

        private static bool TryPlaceTuft(Vector2 centre, BushScatterSettings settings, List<Vector2> group,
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
