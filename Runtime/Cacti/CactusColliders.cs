using System;
using System.Collections.Generic;
using UnityEngine;

namespace Flora
{
    /// <summary>
    /// Makes a cactus solid. Capsules follow every column and arm in short straight pieces, so a walker bumps into the
    /// cactus where it is seen. The low part of each stem is wrapped in an invisible convex hull that reaches higher than a
    /// walker's feet can get, so nobody jumps onto a low arm, a leaning base or the fork between two arms.
    /// </summary>
    internal static class CactusColliders
    {
        private const string PartName = "Collider";
        // A bent stem is followed in straight pieces this long, metres: short enough to stay inside an arm's bend.
        private const float Piece = 0.6f;
        private const int HullSides = 8;
        // A running walker takes off a few metres from the cactus; on a slope that ground is higher than the foot.
        private const float ApproachDistance = 3f;
        private const float Half = 0.5f;

        private static readonly Vector2[] Around =
        {
            Vector2.zero, Vector2.right, Vector2.left, Vector2.up, Vector2.down,
            new Vector2(Half, Half), new Vector2(-Half, Half), new Vector2(Half, -Half), new Vector2(-Half, -Half)
        };

        /// <param name="solidUpTo">The hulls reach this high over the ground beside them, metres.</param>
        /// <param name="groundUnder">The ground under a point given in the cactus's space, metres above its foot.</param>
        /// <param name="createPart">Makes an empty child of the cactus for one collider.</param>
        /// <returns>The hull meshes, for the caller to destroy with the cactus.</returns>
        public static List<Mesh> Add(IReadOnlyList<CactusStem> stems, float solidUpTo, Func<Vector3, float> groundUnder,
            Func<string, GameObject> createPart)
        {
            if (stems == null) throw new ArgumentNullException(nameof(stems));
            if (groundUnder == null) throw new ArgumentNullException(nameof(groundUnder));
            if (createPart == null) throw new ArgumentNullException(nameof(createPart));
            var hulls = new List<Mesh>();
            foreach (var stem in stems)
            {
                AddPieces(stem, createPart);
                var hull = LowHull(stem, solidUpTo, groundUnder);
                if (hull == null) continue;
                hull.hideFlags = HideFlags.HideAndDontSave;
                var collider = createPart(PartName).AddComponent<MeshCollider>();
                collider.convex = true;
                collider.sharedMesh = hull;
                hulls.Add(hull);
            }

            return hulls;
        }

        private static void AddPieces(CactusStem stem, Func<string, GameObject> createPart)
        {
            var axis = stem.Axis;
            var start = 0;
            while (start < axis.Count - 1)
            {
                var end = start + 1;
                while (end < axis.Count - 1 && Vector3.Distance(axis[start], axis[end + 1]) <= Piece) end++;
                var part = createPart(PartName);
                part.transform.localPosition = (axis[start] + axis[end]) * Half;
                part.transform.localRotation = Quaternion.FromToRotation(Vector3.up, axis[end] - axis[start]);
                var capsule = part.AddComponent<CapsuleCollider>();
                capsule.radius = stem.Radius;
                // A capsule's height counts its round ends, so the pieces overlap by a radius at each joint.
                capsule.height = Vector3.Distance(axis[start], axis[end]) + stem.Radius + stem.Radius;
                start = end;
            }
        }

        /// <returns>The stem's axis below the reach, widened by its radius and stretched up to the reach; null if the stem is all above it.</returns>
        private static Mesh LowHull(CactusStem stem, float solidUpTo, Func<Vector3, float> groundUnder)
        {
            var low = new List<Vector3>();
            var top = float.MinValue;
            foreach (var point in stem.Axis)
            {
                var reach = HighestGroundNear(point, groundUnder) + solidUpTo;
                if (point.y - stem.Radius >= reach) continue;
                low.Add(point);
                top = Mathf.Max(top, reach);
            }

            if (low.Count == 0) return null;
            var vertices = new List<Vector3>();
            foreach (var point in low)
            {
                for (var side = 0; side < HullSides; side++)
                {
                    var angle = side * Mathf.PI * 2f / HullSides;
                    var offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * stem.Radius;
                    vertices.Add(point + offset);
                    vertices.Add(new Vector3(point.x + offset.x, top, point.z + offset.z));
                }
            }

            // A convex collider is cooked from the points alone; the fan only makes the mesh valid.
            var triangles = new List<int>();
            for (var vertex = 1; vertex < vertices.Count - 1; vertex++)
            {
                triangles.Add(0);
                triangles.Add(vertex);
                triangles.Add(vertex + 1);
            }

            var mesh = new Mesh { name = "Cactus low hull" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }

        private static float HighestGroundNear(Vector3 point, Func<Vector3, float> groundUnder)
        {
            var highest = float.MinValue;
            foreach (var step in Around)
            {
                var near = point + new Vector3(step.x, 0f, step.y) * ApproachDistance;
                highest = Mathf.Max(highest, groundUnder(near));
            }

            return highest;
        }
    }
}
