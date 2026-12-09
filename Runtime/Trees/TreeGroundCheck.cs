using System;
using UnityEngine;

namespace Flora
{
    /// <summary>
    /// Keeps every branch and leaf of a tree above the ground it stands on. On a slope a low limb can reach into the
    /// hill: such a tree is turned until it clears the ground, and left out when no turn does.
    /// </summary>
    internal static class TreeGroundCheck
    {
        // A branch keeps at least this far above the ground, metres.
        public const float Clearance = 0.3f;
        // A low tree, a seedling, keeps its branches and leaf clusters this share of its height above the ground instead.
        private const float LowTreeClearance = 0.03f;
        private const int Turns = 8;
        private const float FullTurn = 2f * Mathf.PI;

        /// <summary>The tree turned so that nothing of it is in the ground; false when no turn clears it.</summary>
        public static bool TryClear(FloraInstance tree, TreeSkeleton skeleton, TreeShape shape, Func<Vector2, float> heightAt,
            out FloraInstance cleared)
        {
            for (var turn = 0; turn < Turns; turn++)
            {
                cleared = new FloraInstance(tree.Position, tree.Yaw + turn * FullTurn / Turns, tree.Scale, tree.HeightScale, tree.Tint,
                    (int)tree.Variant);
                if (Clears(cleared, skeleton, shape, heightAt)) return true;
            }

            cleared = tree;
            return false;
        }

        /// <summary>Whether every branch above the stem and every leaf cluster stays above the ground.</summary>
        public static bool Clears(FloraInstance tree, TreeSkeleton skeleton, TreeShape shape, Func<Vector2, float> heightAt)
        {
            var low = shape.height * tree.HeightScale * tree.Scale * LowTreeClearance;
            var clearance = Mathf.Min(Clearance, low);
            var clusterReach = Mathf.Min(shape.clusterRadius, low);
            foreach (var axis in skeleton.Axes)
            {
                if (axis.Order == 0) continue;
                foreach (var node in axis.Nodes)
                    if (!Above(tree, node.Position, node.Radius, heightAt, clearance)) return false;
            }

            foreach (var cluster in skeleton.Clusters)
                if (!Above(tree, cluster.Node.Position, clusterReach, heightAt, clearance)) return false;
            return true;
        }

        // Where the tree's shader puts a point of the tree: turned by the yaw, scaled, standing on the tree's base.
        public static Vector3 WorldOf(FloraInstance tree, Vector3 point)
        {
            var cosine = Mathf.Cos(tree.Yaw);
            var sine = Mathf.Sin(tree.Yaw);
            var height = tree.Scale * tree.HeightScale;
            return tree.Position + new Vector3((cosine * point.x + sine * point.z) * tree.Scale, point.y * height,
                (cosine * point.z - sine * point.x) * tree.Scale);
        }

        private static bool Above(FloraInstance tree, Vector3 point, float reach, Func<Vector2, float> heightAt, float clearance)
        {
            var world = WorldOf(tree, point);
            return world.y - reach * tree.Scale >= heightAt(new Vector2(world.x, world.z)) + clearance;
        }
    }
}
