using UnityEngine;

namespace Flora
{
    /// <summary>
    /// Where the surface of one leaf is: the same points for the mesh and for the check that leaves do not pass
    /// through each other.
    /// </summary>
    internal readonly struct BushLeafRow
    {
        private const float FullTurn = 2f * Mathf.PI;
        // Young leaves in the middle are smoother than the old ones at the rim.
        private const float InnerWaveShare = 0.35f;
        private const float WaveEdgePower = 1.5f;

        private readonly Vector3 centre;
        private readonly Vector3 side;
        private readonly Vector3 face;
        private readonly float halfWidth;
        private readonly float waveHeight;
        private readonly float wavePhase;

        private BushLeafRow(Vector3 centre, Vector3 side, Vector3 face, float halfWidth, float bladeAlong, float waveHeight, float wavePhase)
        {
            this.centre = centre;
            this.side = side;
            this.face = face;
            this.halfWidth = halfWidth;
            BladeAlong = bladeAlong;
            this.waveHeight = waveHeight;
            this.wavePhase = wavePhase;
        }

        /// <summary>0 at the blade's base, 1 at its tip, below 0 on the stalk.</summary>
        public float BladeAlong { get; }

        /// <param name="along">0 at the leaf's base, 1 at its tip.</param>
        public static BushLeafRow At(BushShape shape, LeafPlan leaf, BushLeafSpine spine, float along, float widthBoost)
        {
            var outward = new Vector3(Mathf.Cos(leaf.Yaw), 0f, Mathf.Sin(leaf.Yaw));
            var flatSide = new Vector3(-outward.z, 0f, outward.x);
            var bladeAlong = shape.stalk > 0f ? (along - shape.stalk) / (1f - shape.stalk) : along;
            var forward = spine.TangentAt(along).normalized;
            var side = (flatSide * Mathf.Cos(leaf.Twist) + Vector3.up * Mathf.Sin(leaf.Twist)).normalized;
            var face = Vector3.Cross(side, forward).normalized;
            side = Vector3.Cross(forward, face);
            var envelope = bladeAlong >= 0f ? Mathf.Sin(bladeAlong * Mathf.PI) : 0f;
            var waveHeight = shape.edgeWaveHeight * Mathf.Lerp(InnerWaveShare, 1f, leaf.Openness) * envelope;
            return new BushLeafRow(spine.PointAt(along), side, face, BushLeafLayout.HalfWidthAt(shape, leaf, along, widthBoost),
                bladeAlong, waveHeight, FullTurn * shape.edgeWaves * bladeAlong);
        }

        /// <param name="signedAcross">-1 at the left edge, 0 on the midrib, 1 at the right edge.</param>
        public Vector3 PointAcross(BushShape shape, LeafPlan leaf, float signedAcross)
        {
            var edge = Mathf.Abs(signedAcross);
            var phase = signedAcross < 0f ? leaf.LeftWavePhase : leaf.RightWavePhase;
            var wave = waveHeight * Mathf.Pow(edge, WaveEdgePower) * Mathf.Sin(wavePhase + phase);
            var lift = shape.cup * 2f * halfWidth * edge * edge + wave;
            return centre + side * (signedAcross * halfWidth) + face * lift;
        }
    }

    /// <summary>Whether two leaves, each a strip of points rows by three across, pass through each other.</summary>
    internal static class BushLeafCrossing
    {
        private const int Columns = 3;
        private const float ParallelLimit = 1e-12f;

        public static bool Cross(Vector3[] first, Vector3[] second) => EdgesHit(first, second) || EdgesHit(second, first);

        private static bool EdgesHit(Vector3[] edges, Vector3[] faces)
        {
            for (var row = 0; row + Columns < edges.Length; row += Columns)
            for (var column = 0; column < Columns - 1; column++)
            {
                var corner = row + column;
                if (StripHit(edges[corner], edges[corner + 1], faces) || StripHit(edges[corner], edges[corner + Columns], faces)
                    || StripHit(edges[corner + 1], edges[corner + Columns], faces)) return true;
            }

            return false;
        }

        private static bool StripHit(Vector3 from, Vector3 to, Vector3[] strip)
        {
            for (var row = 0; row + Columns < strip.Length; row += Columns)
            for (var column = 0; column < Columns - 1; column++)
            {
                var corner = row + column;
                var nextRow = corner + Columns;
                if (SegmentHitsTriangle(from, to, strip[corner], strip[corner + 1], strip[nextRow])
                    || SegmentHitsTriangle(from, to, strip[corner + 1], strip[nextRow + 1], strip[nextRow])) return true;
            }

            return false;
        }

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
    }
}
