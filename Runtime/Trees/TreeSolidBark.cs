using System.Collections.Generic;
using UnityEngine;

namespace Flora
{
    /// <summary>
    /// The shape a stem's collider takes, in the tree's own space. Low down it is a wall straight up from the widest outline
    /// of the foot, root ridges and lumps included: whoever walks up stops at the roots and can neither sink into the bark
    /// nor climb the ridges. Above the wall it is the bark itself, as the nearest detail level draws it.
    /// </summary>
    internal static class TreeSolidBark
    {
        /// <summary>How high the wall goes, metres in the tree's own space: above a jump and a step.</summary>
        public const float WallHeight = 2.5f;

        public static Mesh Build(TreeSkeleton skeleton, TreeShape shape, int barkSides, string name)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            foreach (var axis in skeleton.Axes)
                if (axis.Order == 0)
                    AddStem(axis, shape, barkSides, vertices, triangles);

            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddStem(TreeAxis axis, TreeShape shape, int barkSides, List<Vector3> vertices, List<int> triangles)
        {
            var nodes = TreeBarkRings.NodesOf(axis, shape);
            var sides = TreeRoots.SidesOf(axis, shape, barkSides);
            var corners = TreeBarkRings.CornersOf(axis, shape, nodes, sides);
            var ring = sides + 1;
            var foot = axis.Nodes[0].Position;
            var bottom = Mathf.Min(nodes[0].Position.y, foot.y);
            var flat = new Vector3[ring];
            var reach = new float[ring];
            for (var corner = 0; corner < ring; corner++)
            {
                var outward = corners[corner].Outward;
                outward.y = 0f;
                flat[corner] = outward.sqrMagnitude > Mathf.Epsilon ? outward.normalized : Vector3.right;
            }

            // The wall stands on the widest the bark gets below its top, the first ring above it included.
            var above = nodes.Count;
            for (var index = 0; index < nodes.Count; index++)
            {
                for (var corner = 0; corner < ring; corner++)
                    reach[corner] = Mathf.Max(reach[corner], Vector3.Dot(corners[index * ring + corner].Position - foot, flat[corner]));
                if (nodes[index].Position.y <= WallHeight) continue;
                above = index;
                break;
            }

            var first = vertices.Count;
            foreach (var height in new[] { bottom, WallHeight })
                for (var corner = 0; corner < ring; corner++)
                    vertices.Add(new Vector3(foot.x, height, foot.z) + flat[corner] * reach[corner]);
            for (var index = above; index < nodes.Count; index++)
                for (var corner = 0; corner < ring; corner++)
                    vertices.Add(corners[index * ring + corner].Position);

            var rings = (vertices.Count - first) / ring;
            for (var index = 0; index < rings - 1; index++)
            for (var corner = 0; corner < sides; corner++)
            {
                // Wound so the faces look out of the stem: physics only meets a face from its front.
                var lower = first + index * ring + corner;
                var upper = lower + ring;
                triangles.Add(lower);
                triangles.Add(upper + 1);
                triangles.Add(upper);
                triangles.Add(lower);
                triangles.Add(lower + 1);
                triangles.Add(upper + 1);
            }
        }
    }
}
