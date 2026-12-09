using System.Collections.Generic;
using UnityEngine;

namespace Flora
{
    /// <summary>
    /// The collar where a branch leaves its parent: the branch is thicker at its base and narrows to its own thickness
    /// over a few of the parent's radii, so it grows out of the parent instead of being stuck into it.
    /// </summary>
    internal static class TreeCollar
    {
        // At its very base a branch is this much thicker than further out.
        private const float Swelling = 0.45f;
        // The swelling is gone this many parent radii out along the branch.
        private const float ReachInParentRadii = 2.5f;
        // Extra rings over the collar, as shares of its reach, so the swelling is round and not a cone.
        private static readonly float[] CollarRings = { 0.15f, 0.35f, 0.6f, 0.85f };

        public static bool HasCollar(TreeAxis axis) => axis.Order > 0;

        /// <summary>How far along the branch its collar reaches, metres.</summary>
        public static float ReachOf(List<TreeNode> nodes, TreeShape shape) =>
            ReachInParentRadii * nodes[0].Radius / Mathf.Max(shape.childRadius, Mathf.Epsilon);

        /// <summary>The branch's nodes with extra ones over the collar.</summary>
        public static List<TreeNode> WithCollar(List<TreeNode> nodes, float reach)
        {
            var result = new List<TreeNode> { nodes[0] };
            var travelled = 0f;
            for (var index = 1; index < nodes.Count; index++)
            {
                var lower = nodes[index - 1];
                var upper = nodes[index];
                var length = Vector3.Distance(lower.Position, upper.Position);
                foreach (var share in CollarRings)
                {
                    var distance = share * reach - travelled;
                    if (distance <= 0f || distance >= length) continue;
                    var blend = distance / length;
                    result.Add(new TreeNode(Vector3.Lerp(lower.Position, upper.Position, blend), Mathf.Lerp(lower.Radius, upper.Radius, blend),
                        Mathf.Lerp(lower.LimbDistance, upper.LimbDistance, blend), Mathf.Lerp(lower.TwigDistance, upper.TwigDistance, blend)));
                }

                result.Add(upper);
                travelled += length;
            }

            return result;
        }

        /// <summary>How many times thicker the branch is this far along it, metres.</summary>
        public static float Swell(float along, float reach)
        {
            if (reach <= 0f) return 1f;
            var left = 1f - Mathf.SmoothStep(0f, 1f, along / reach);
            return 1f + Swelling * left * left;
        }
    }
}
