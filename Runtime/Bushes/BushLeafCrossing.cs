using UnityEngine;

namespace Flora
{
    /// <summary>
    /// Whether two leaves pass through each other. Each leaf is a strip of points, a few across each row: three for a
    /// thin leaf (edge, midrib, edge), or a closed ring round a thick one. Only the bands of a strip whose box an edge
    /// reaches into are tested triangle by triangle: most of a leaf is far from its neighbour, and the answer is the same.
    /// </summary>
    internal static class BushLeafCrossing
    {
        private const float ParallelLimit = 1e-12f;

        public static bool Cross(Vector3[] first, Vector3[] second, int columns)
        {
            var firstBands = new StripBands(first, columns);
            var secondBands = new StripBands(second, columns);
            return EdgesHit(first, second, secondBands, columns) || EdgesHit(second, first, firstBands, columns);
        }

        private static bool EdgesHit(Vector3[] edges, Vector3[] faces, StripBands bands, int columns)
        {
            for (var row = 0; row + columns < edges.Length; row += columns)
            for (var column = 0; column < columns - 1; column++)
            {
                var corner = row + column;
                if (EdgeHit(edges[corner], edges[corner + 1], faces, bands, columns)
                    || EdgeHit(edges[corner], edges[corner + columns], faces, bands, columns)
                    || EdgeHit(edges[corner + 1], edges[corner + columns], faces, bands, columns)) return true;
            }

            return false;
        }

        private static bool EdgeHit(Vector3 from, Vector3 to, Vector3[] faces, StripBands bands, int columns)
        {
            var low = Vector3.Min(from, to);
            var high = Vector3.Max(from, to);
            if (!Touch(low, high, bands.Low, bands.High)) return false;
            for (var band = 0; band < bands.Count; band++)
            {
                if (!Touch(low, high, bands.Lows[band], bands.Highs[band])) continue;
                var row = band * columns;
                for (var column = 0; column < columns - 1; column++)
                {
                    var corner = row + column;
                    var nextRow = corner + columns;
                    if (SegmentHitsTriangle(from, to, faces[corner], faces[corner + 1], faces[nextRow])
                        || SegmentHitsTriangle(from, to, faces[corner + 1], faces[nextRow + 1], faces[nextRow])) return true;
                }
            }

            return false;
        }

        private static bool Touch(Vector3 low, Vector3 high, Vector3 otherLow, Vector3 otherHigh) =>
            low.x <= otherHigh.x && low.y <= otherHigh.y && low.z <= otherHigh.z
            && high.x >= otherLow.x && high.y >= otherLow.y && high.z >= otherLow.z;

        internal static bool SegmentHitsTriangle(Vector3 from, Vector3 to, Vector3 corner, Vector3 second, Vector3 third)
        {
            var direction = to - from;
            var firstEdge = second - corner;
            var secondEdge = third - corner;
            var directionCross = Vector3.Cross(direction, secondEdge);
            var determinant = Vector3.Dot(firstEdge, directionCross);
            if (Mathf.Abs(determinant) < ParallelLimit) return false;
            var inverse = 1f / determinant;
            var offset = from - corner;
            var firstShare = Vector3.Dot(offset, directionCross) * inverse;
            if (firstShare <= 0f || firstShare >= 1f) return false;
            var offsetCross = Vector3.Cross(offset, firstEdge);
            var secondShare = Vector3.Dot(direction, offsetCross) * inverse;
            if (secondShare <= 0f || firstShare + secondShare >= 1f) return false;
            var hit = Vector3.Dot(secondEdge, offsetCross) * inverse;
            return hit > 0f && hit < 1f;
        }

        /// <summary>The box round each band of a strip between two rows of points, and the box round the whole strip.</summary>
        private readonly struct StripBands
        {
            public StripBands(Vector3[] strip, int columns)
            {
                Count = strip.Length / columns - 1;
                Lows = new Vector3[Count];
                Highs = new Vector3[Count];
                Low = Vector3.positiveInfinity;
                High = Vector3.negativeInfinity;
                for (var band = 0; band < Count; band++)
                {
                    var bandLow = Vector3.positiveInfinity;
                    var bandHigh = Vector3.negativeInfinity;
                    for (var point = band * columns; point < (band + 2) * columns; point++)
                    {
                        bandLow = Vector3.Min(bandLow, strip[point]);
                        bandHigh = Vector3.Max(bandHigh, strip[point]);
                    }

                    Lows[band] = bandLow;
                    Highs[band] = bandHigh;
                    Low = Vector3.Min(Low, bandLow);
                    High = Vector3.Max(High, bandHigh);
                }
            }

            public int Count { get; }
            public Vector3[] Lows { get; }
            public Vector3[] Highs { get; }
            public Vector3 Low { get; }
            public Vector3 High { get; }
        }
    }
}
