using System.Collections.Generic;
using UnityEngine;

namespace Flora
{
    /// <summary>
    /// Solid stems: a chain of capsules along each stem from the ground to its top, so whoever walks or jumps into a tree stops at
    /// the trunk and slides down it; there is no ledge at a fork to stand on. The branches have no colliders, so walking
    /// under the crown is free.
    /// </summary>
    internal sealed class TreeColliders
    {
        private const string HolderName = "Tree stems";
        private const string StemName = "Stem";
        private const int UpAxis = 1;
        private const float Half = 0.5f;
        // Length of one capsule along the stem, metres.
        private const float PieceLength = 1f;
        // A stem thinner than this, a seedling's, bends out of the way: nothing to stop at.
        public const float SolidFromRadius = 0.01f;
        private GameObject holder;

        public void Build(Transform parent, IReadOnlyList<FloraInstance> trees, IReadOnlyList<TreeSkeleton> skeletons, TreeShape shape)
        {
            Clear();
            holder = new GameObject(HolderName) { hideFlags = HideFlags.DontSave, layer = parent.gameObject.layer };
            holder.transform.SetParent(parent, true);
            foreach (var tree in trees)
            {
                var stemRadius = 0f;
                foreach (var axis in skeletons[(int)tree.Variant].Axes)
                    if (axis.Order == 0)
                        stemRadius = Mathf.Max(stemRadius, axis.Nodes[0].Radius * tree.Scale);
                if (stemRadius < SolidFromRadius) continue;
                foreach (var axis in skeletons[(int)tree.Variant].Axes)
                    if (axis.Order == 0)
                        AddStem(tree, axis, shape);

                // A pole up the middle fills the fork between stems, where someone could otherwise wedge and stand.
                var crownTop = tree.Position + Vector3.up * (shape.height * tree.Scale * tree.HeightScale);
                AddPiece(tree.Position, crownTop, stemRadius);
            }
        }

        public void Clear()
        {
            if (holder == null) return;
            if (Application.isPlaying) Object.Destroy(holder);
            else Object.DestroyImmediate(holder);
            holder = null;
        }

        // A chain of capsules along the stem, a metre or so each, so the collider follows a crooked stem. All are as thick as
        // the stem at the ground: a thinner capsule over a thicker one would leave a ledge where they meet.
        private void AddStem(FloraInstance tree, TreeAxis axis, TreeShape shape)
        {
            var nodes = axis.Nodes;
            var radius = nodes[0].Radius * tree.Scale;
            var from = 0;
            for (var index = 1; index < nodes.Count; index++)
            {
                var isLast = index == nodes.Count - 1;
                if (!isLast && Vector3.Distance(nodes[from].Position, nodes[index].Position) * tree.Scale < PieceLength) continue;
                AddPiece(TreeGroundCheck.WorldOf(tree, nodes[from].Position), TreeGroundCheck.WorldOf(tree, nodes[index].Position), radius);
                from = index;
            }

            // Where the stem parts into limbs its top would be a ledge to stand on: the collider goes on up to the top of
            // the crown, where nobody can jump.
            var stemTop = TreeGroundCheck.WorldOf(tree, nodes[nodes.Count - 1].Position);
            var crownTop = new Vector3(stemTop.x, tree.Position.y + shape.height * tree.Scale * tree.HeightScale, stemTop.z);
            if (crownTop.y > stemTop.y) AddPiece(stemTop, crownTop, radius);
        }

        private void AddPiece(Vector3 bottom, Vector3 top, float radius)
        {
            var piece = new GameObject(StemName) { hideFlags = HideFlags.DontSave, layer = holder.layer };
            piece.transform.SetParent(holder.transform, false);
            piece.transform.position = (bottom + top) * Half;
            piece.transform.rotation = Quaternion.FromToRotation(Vector3.up, top - bottom);
            var capsule = piece.AddComponent<CapsuleCollider>();
            capsule.direction = UpAxis;
            capsule.radius = radius;
            capsule.height = Vector3.Distance(bottom, top) + radius + radius;
        }
    }
}
