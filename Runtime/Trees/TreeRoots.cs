using System.Collections.Generic;
using UnityEngine;

namespace Flora
{
    /// <summary>
    /// The foot of a stem: it widens towards the ground into root ridges and goes on below the ground, so on a slope
    /// the tree grows out of the ground instead of standing on it like a post.
    /// </summary>
    internal static class TreeRoots
    {
        // The stem goes on this far below the ground, metres, so no gap shows on the low side of a slope.
        private const float SinkDepth = 0.6f;
        // Extra rings at the foot, as shares of the root height, so the swelling is smooth.
        private static readonly float[] FootRings = { 0.1f, 0.25f, 0.45f, 0.7f };
        // Between two roots the foot keeps this share of the root swelling.
        private const float BetweenRoots = 0.25f;
        private const float RootSharpness = 3f;
        // A stem with a foot gets this many times more sides, so root ridges are not cut into facets.
        private const int FootSideFactor = 2;

        public static bool HasFoot(TreeAxis axis, TreeShape shape) => axis.Order == 0 && shape.rootFlare > 0f;

        public static int SidesOf(TreeAxis axis, TreeShape shape, int sides) => HasFoot(axis, shape) ? sides * FootSideFactor : sides;

        /// <summary>The stem's nodes with one sunk below the ground and extra ones up the foot.</summary>
        public static List<TreeNode> WithFoot(List<TreeNode> nodes, TreeShape shape)
        {
            var first = nodes[0];
            var result = new List<TreeNode>
            {
                new TreeNode(first.Position + Vector3.down * SinkDepth, first.Radius, first.LimbDistance, first.TwigDistance),
                first
            };
            for (var index = 1; index < nodes.Count; index++)
            {
                var lower = nodes[index - 1];
                var upper = nodes[index];
                foreach (var share in FootRings)
                {
                    var height = share * shape.rootHeight;
                    if (height <= lower.Position.y || height >= upper.Position.y) continue;
                    var blend = (height - lower.Position.y) / (upper.Position.y - lower.Position.y);
                    result.Add(new TreeNode(Vector3.Lerp(lower.Position, upper.Position, blend), Mathf.Lerp(lower.Radius, upper.Radius, blend),
                        lower.LimbDistance, lower.TwigDistance));
                }

                result.Add(upper);
            }

            return result;
        }

        /// <summary>How many times wider the stem is at this height and this turn round it (0..1); 1 above the foot.</summary>
        public static float Flare(TreeShape shape, float height, float turnShare)
        {
            var below = Mathf.Clamp01(1f - height / shape.rootHeight);
            var root = shape.roots > 0
                ? Mathf.Lerp(BetweenRoots, 1f, Mathf.Pow(Mathf.Abs(Mathf.Cos(turnShare * Mathf.PI * shape.roots)), RootSharpness))
                : 1f;
            return 1f + shape.rootFlare * below * below * root;
        }
    }
}
