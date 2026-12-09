using System.Collections.Generic;
using UnityEngine;

namespace Flora
{
    /// <summary>One corner of a bark ring: where it sits, which way it faces, how far round and along the axis it is.</summary>
    internal readonly struct BarkCorner
    {
        public BarkCorner(Vector3 position, Vector3 outward, Vector3 tangent, float share, float along)
        {
            Position = position;
            Outward = outward;
            Tangent = tangent;
            Share = share;
            Along = along;
        }

        public Vector3 Position { get; }
        public Vector3 Outward { get; }
        public Vector3 Tangent { get; }
        /// <summary>0..1 round the axis.</summary>
        public float Share { get; }
        /// <summary>Metres along the axis from its base.</summary>
        public float Along { get; }
    }

    /// <summary>
    /// The rings of an axis's bark, with its root foot or branch collar and the lumps on it. The bark mesh is built on them,
    /// and so is a stem's collider: whoever walks into a stem stops at the very bark they see.
    /// </summary>
    internal static class TreeBarkRings
    {
        private const float FullTurn = 360f;
        private const float Half = 0.5f;
        // Lumps on the stem: two waves round it at different rates, drifting up it.
        private const float LumpWavesLow = 3f;
        private const float LumpWavesHigh = 7f;
        private const float LumpHighShare = 0.4f;
        private const float LumpDriftLow = 1.3f;
        private const float LumpDriftHigh = 2.1f;

        /// <summary>The axis's nodes with the extra rings of its foot or collar.</summary>
        public static List<TreeNode> NodesOf(TreeAxis axis, TreeShape shape)
        {
            if (TreeRoots.HasFoot(axis, shape)) return TreeRoots.WithFoot(axis.Nodes, shape);
            if (TreeCollar.HasCollar(axis)) return TreeCollar.WithCollar(axis.Nodes, TreeCollar.ReachOf(axis.Nodes, shape));
            return axis.Nodes;
        }

        /// <summary>Corners ring after ring, <c>sides + 1</c> to a ring: the last repeats the first, for the texture seam.</summary>
        public static List<BarkCorner> CornersOf(TreeAxis axis, TreeShape shape, List<TreeNode> nodes, int sides)
        {
            var foot = TreeRoots.HasFoot(axis, shape);
            var collar = TreeCollar.HasCollar(axis);
            var collarReach = collar ? TreeCollar.ReachOf(axis.Nodes, shape) : 0f;
            var corners = new List<BarkCorner>(nodes.Count * (sides + 1));
            var side = Vector3.Cross(Direction(nodes, 0), Vector3.forward);
            if (side.sqrMagnitude < Mathf.Epsilon) side = Vector3.right;
            side.Normalize();
            var along = 0f;
            for (var index = 0; index < nodes.Count; index++)
            {
                var node = nodes[index];
                var heading = Direction(nodes, index);
                // Carry the side round the bend, so the bark does not twist from ring to ring.
                side = Vector3.ProjectOnPlane(side, heading).normalized;
                if (index > 0) along += Vector3.Distance(nodes[index - 1].Position, node.Position);
                for (var corner = 0; corner <= sides; corner++)
                {
                    var share = corner / (float)sides;
                    var outward = Quaternion.AngleAxis(share * FullTurn, heading) * side;
                    var radius = node.Radius * Lumps(shape, axis, share, along);
                    if (foot) radius *= TreeRoots.Flare(shape, node.Position.y, share);
                    if (collar) radius *= TreeCollar.Swell(along, collarReach);
                    corners.Add(new BarkCorner(node.Position + outward * radius, outward, Vector3.Cross(heading, outward), share, along));
                }
            }

            return corners;
        }

        // Lumps and hollows on the bark, so a stem or a limb is not a smooth tube.
        private static float Lumps(TreeShape shape, TreeAxis axis, float turnShare, float along)
        {
            if (shape.barkBumps <= 0f) return 1f;
            var angle = turnShare * FullTurn * Mathf.Deg2Rad;
            var phase = axis.LimbPhase * FullTurn * Mathf.Deg2Rad;
            var low = Mathf.Sin(angle * LumpWavesLow + phase + along * LumpDriftLow);
            var high = Mathf.Sin(angle * LumpWavesHigh - phase * Half - along * LumpDriftHigh);
            return 1f + shape.barkBumps * Mathf.Lerp(low, high, LumpHighShare);
        }

        private static Vector3 Direction(List<TreeNode> nodes, int index)
        {
            var from = nodes[Mathf.Max(index - 1, 0)].Position;
            var to = nodes[Mathf.Min(index + 1, nodes.Count - 1)].Position;
            var direction = to - from;
            return direction.sqrMagnitude > Mathf.Epsilon ? direction.normalized : Vector3.up;
        }
    }
}
