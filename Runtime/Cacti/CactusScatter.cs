using System;
using System.Collections.Generic;
using UnityEngine;

namespace Flora
{
    /// <summary>One cactus on the ground.</summary>
    public readonly struct CactusPlant
    {
        public CactusPlant(Vector3 position, float yawDegrees, float height, uint seed)
        {
            Position = position;
            YawDegrees = yawDegrees;
            Height = height;
            Seed = seed;
        }

        public Vector3 Position { get; }
        public float YawDegrees { get; }
        public float Height { get; }
        public uint Seed { get; }
    }

    /// <summary>Where cacti stand: one by one, far apart, each its own height.</summary>
    [Serializable]
    public sealed class CactusScatterSettings
    {
        [Tooltip("Cacti in the area at most; fewer fit if they must keep far apart.")]
        [Range(0, 200)] public int count = 12;
        [Tooltip("No two cacti closer than this, metres.")]
        [Min(0f)] public float spacing = 20f;
        [Tooltip("Height of the lowest and the highest cactus, metres.")]
        [Min(0.1f)] public float minHeight = 3f;
        [Min(0.1f)] public float maxHeight = 8f;
    }

    public static class CactusScatter
    {
        private const int TriesPerCactus = 40;
        private const float FullTurnDegrees = 360f;

        /// <param name="keepAway">Points other plants already stand on; new cacti keep the spacing from them too.</param>
        /// <param name="clearing">A circle, xz centre and radius, left free of cacti.</param>
        public static List<CactusPlant> Scatter(Rect area, CactusScatterSettings settings, uint seed, Func<Vector2, float> heightAt,
            IReadOnlyList<Vector3> keepAway, Vector3 clearing)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (heightAt == null) throw new ArgumentNullException(nameof(heightAt));
            if (settings.minHeight > settings.maxHeight) throw new InvalidOperationException("The lowest cactus is set above the highest.");
            var random = new FloraRandom(seed);
            var plants = new List<CactusPlant>();
            var tries = settings.count * TriesPerCactus;
            for (var attempt = 0; attempt < tries && plants.Count < settings.count; attempt++)
            {
                var spot = new Vector2(random.Range(area.xMin, area.xMax), random.Range(area.yMin, area.yMax));
                var yaw = random.Value() * FullTurnDegrees;
                var height = random.Range(settings.minHeight, settings.maxHeight);
                var plantSeed = random.NextUInt();
                if (Vector2.Distance(spot, new Vector2(clearing.x, clearing.y)) < clearing.z) continue;
                if (TooClose(spot, plants, keepAway, settings.spacing)) continue;
                plants.Add(new CactusPlant(new Vector3(spot.x, heightAt(spot), spot.y), yaw, height, plantSeed));
            }

            return plants;
        }

        private static bool TooClose(Vector2 spot, List<CactusPlant> plants, IReadOnlyList<Vector3> keepAway, float spacing)
        {
            foreach (var plant in plants)
                if (Vector2.Distance(spot, new Vector2(plant.Position.x, plant.Position.z)) < spacing) return true;
            if (keepAway == null) return false;
            foreach (var point in keepAway)
                if (Vector2.Distance(spot, new Vector2(point.x, point.z)) < spacing) return true;
            return false;
        }
    }
}
