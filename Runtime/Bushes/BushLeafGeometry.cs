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
        // A thick leaf thins towards its tip faster near the base than near the tip, as a fleshy blade does.
        private const float ThicknessTaperPower = 0.7f;
        // The edge rises out of the channel with the cup: its slope there, per unit of lift across the half width.
        private const float CupEdgeSlope = 4f;
        // A dead leaf has dried out flat and thin.
        private const float DeadThicknessShare = 0.25f;
        // A dead leaf is shrivelled: rolled up across, twisted along (radians per radian of its own twist) and
        // wrinkled along its edges.
        private const float DeadCup = 0.45f;
        private const float DeadCurl = 3f;
        private const float DeadWaveHeight = 0.012f;
        private const float DeadWaves = 5f;

        private readonly Vector3 centre;
        private readonly Vector3 side;
        private readonly Vector3 face;
        private readonly float halfWidth;
        private readonly float waveHeight;
        private readonly float wavePhase;
        private readonly float thickness;

        private BushLeafRow(Vector3 centre, Vector3 side, Vector3 face, float halfWidth, float bladeAlong, float waveHeight,
            float wavePhase, float thickness)
        {
            this.centre = centre;
            this.side = side;
            this.face = face;
            this.halfWidth = halfWidth;
            BladeAlong = bladeAlong;
            this.waveHeight = waveHeight;
            this.wavePhase = wavePhase;
            this.thickness = thickness;
        }

        /// <summary>Along the leaf towards its tip.</summary>
        public Vector3 Forward => Vector3.Cross(face, side);

        /// <summary>Out of the leaf's upper face.</summary>
        public Vector3 Face => face;

        public float HalfWidth => halfWidth;

        /// <summary>How thick the leaf is here on its midrib, metres; 0 for a thin sheet.</summary>
        public float Thickness => thickness;

        /// <summary>0 at the blade's base, 1 at its tip, below 0 on the stalk.</summary>
        public float BladeAlong { get; }

        /// <param name="along">0 at the leaf's base, 1 at its tip.</param>
        public static BushLeafRow At(BushShape shape, LeafPlan leaf, BushLeafSpine spine, float along, float widthBoost)
        {
            var outward = new Vector3(Mathf.Cos(leaf.Yaw), 0f, Mathf.Sin(leaf.Yaw));
            var flatSide = new Vector3(-outward.z, 0f, outward.x);
            var bladeAlong = shape.stalk > 0f ? (along - shape.stalk) / (1f - shape.stalk) : along;
            var forward = spine.TangentAt(along).normalized;
            var twist = leaf.Dead ? leaf.Twist * (1f + DeadCurl * along) : leaf.Twist;
            var side = (flatSide * Mathf.Cos(twist) + Vector3.up * Mathf.Sin(twist)).normalized;
            var face = Vector3.Cross(side, forward).normalized;
            side = Vector3.Cross(forward, face);
            var envelope = bladeAlong >= 0f ? Mathf.Sin(bladeAlong * Mathf.PI) : 0f;
            var waveHeight = (leaf.Dead ? DeadWaveHeight : shape.edgeWaveHeight) * Mathf.Lerp(InnerWaveShare, 1f, leaf.Openness) * envelope;
            var waves = leaf.Dead ? DeadWaves : shape.edgeWaves;
            var thickness = bladeAlong >= 0f ? shape.thickness * Mathf.Pow(1f - bladeAlong, ThicknessTaperPower) : 0f;
            if (leaf.Dead) thickness *= DeadThicknessShare;
            return new BushLeafRow(spine.PointAt(along), side, face, BushLeafLayout.HalfWidthAt(shape, leaf, along, widthBoost),
                bladeAlong, waveHeight, FullTurn * waves * bladeAlong, thickness);
        }

        /// <summary>Which way the surface runs out of an edge: sideways and up the channel's wall.</summary>
        /// <param name="sign">-1 the left edge, 1 the right one.</param>
        public Vector3 OutOfEdge(BushShape shape, float sign) => (side * sign + face * (shape.cup * CupEdgeSlope)).normalized;

        /// <summary>
        /// The underside of a thick leaf below <see cref="PointAcross"/>: deepest under the midrib, a rounded keel, and
        /// meeting the upper face at the edges, so the blade is closed.
        /// </summary>
        public Vector3 PointBelow(BushShape shape, LeafPlan leaf, float signedAcross)
        {
            var edge = Mathf.Abs(signedAcross);
            return PointAcross(shape, leaf, signedAcross) - face * (thickness * Mathf.Sqrt(Mathf.Max(0f, 1f - edge * edge)));
        }

        /// <param name="signedAcross">-1 at the left edge, 0 on the midrib, 1 at the right edge.</param>
        public Vector3 PointAcross(BushShape shape, LeafPlan leaf, float signedAcross)
        {
            var edge = Mathf.Abs(signedAcross);
            var phase = signedAcross < 0f ? leaf.LeftWavePhase : leaf.RightWavePhase;
            var wave = waveHeight * Mathf.Pow(edge, WaveEdgePower) * Mathf.Sin(wavePhase + phase);
            var lift = (leaf.Dead ? DeadCup : shape.cup) * 2f * halfWidth * edge * edge + wave;
            return centre + side * (signedAcross * halfWidth) + face * lift;
        }
    }
}
