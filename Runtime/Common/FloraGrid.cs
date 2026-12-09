using System;
using System.Collections.Generic;
using UnityEngine;

namespace Flora
{
    /// <summary>Finds the plants near a point without looking at all of them: plants sorted into square cells on the ground.</summary>
    public sealed class FloraGrid
    {
        private const int CellKeyShift = 32;

        private readonly IReadOnlyList<FloraInstance> tufts;
        private readonly float cellSize;
        private readonly float tuftRadius;
        private readonly Dictionary<long, List<int>> cells = new Dictionary<long, List<int>>();

        /// <param name="tuftRadius">Reach of a tuft at scale 1, metres.</param>
        public FloraGrid(IReadOnlyList<FloraInstance> tufts, float tuftRadius)
        {
            this.tufts = tufts ?? throw new ArgumentNullException(nameof(tufts));
            if (tuftRadius <= 0f) throw new ArgumentOutOfRangeException(nameof(tuftRadius), tuftRadius, "A tuft needs a reach.");
            this.tuftRadius = tuftRadius;
            var largestScale = 0f;
            foreach (var tuft in tufts) largestScale = Mathf.Max(largestScale, tuft.Scale);
            cellSize = Mathf.Max(tuftRadius * largestScale * 2f, tuftRadius);
            for (var index = 0; index < tufts.Count; index++)
            {
                var key = Key(Cell(tufts[index].Position.x), Cell(tufts[index].Position.z));
                if (!cells.TryGetValue(key, out var list)) cells[key] = list = new List<int>();
                list.Add(index);
            }
        }

        /// <summary>Reach of one tuft on the ground, metres.</summary>
        public float RadiusOf(int index) => tuftRadius * tufts[index].Scale;

        /// <summary>Adds to <paramref name="results"/> every tuft whose reach overlaps the circle; returns how many it added.</summary>
        public int Overlap(Vector3 position, float radius, List<int> results)
        {
            if (results == null) throw new ArgumentNullException(nameof(results));
            var added = 0;
            var reach = radius + cellSize;
            var firstX = Cell(position.x - reach);
            var lastX = Cell(position.x + reach);
            var firstZ = Cell(position.z - reach);
            var lastZ = Cell(position.z + reach);
            for (var cellX = firstX; cellX <= lastX; cellX++)
            for (var cellZ = firstZ; cellZ <= lastZ; cellZ++)
            {
                if (!cells.TryGetValue(Key(cellX, cellZ), out var list)) continue;
                foreach (var index in list)
                {
                    var tuft = tufts[index].Position;
                    var touch = radius + RadiusOf(index);
                    var offsetX = tuft.x - position.x;
                    var offsetZ = tuft.z - position.z;
                    if (offsetX * offsetX + offsetZ * offsetZ > touch * touch) continue;
                    results.Add(index);
                    added++;
                }
            }

            return added;
        }

        private int Cell(float coordinate) => Mathf.FloorToInt(coordinate / cellSize);

        private static long Key(int cellX, int cellZ) => ((long)cellX << CellKeyShift) ^ (uint)cellZ;
    }
}
