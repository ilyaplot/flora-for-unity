using System.Collections.Generic;
using UnityEngine;

namespace Flora
{
    /// <summary>
    /// Solid stems. A stem's collider follows its bark and root foot (<see cref="TreeSolidBark"/>), so whoever walks into a
    /// tree stops at the bark or the roots they see and never sinks into them. Above the stem a capsule goes on to the top
    /// of the crown, so there is no fork to stand on. The branches have no colliders, so walking under the crown is free.
    /// </summary>
    internal sealed class TreeColliders
    {
        private const string HolderName = "Tree stems";
        private const string StemName = "Stem";
        private const string BarkName = "Stem bark";
        private const int UpAxis = 1;
        private const float Half = 0.5f;
        // A stem this thin or thinner, a seedling's or a sapling's, bends out of the way: nothing to stop at.
        public const float SolidFromRadius = 0.02f;
        private GameObject holder;
        private readonly List<Mesh> barks = new List<Mesh>();

        public void Build(Transform parent, IReadOnlyList<FloraInstance> trees, IReadOnlyList<TreeSkeleton> skeletons, TreeShape shape,
            int barkSides)
        {
            Clear();
            holder = new GameObject(HolderName) { hideFlags = HideFlags.DontSave, layer = parent.gameObject.layer };
            holder.transform.SetParent(parent, true);
            var barkOf = new Mesh[skeletons.Count];
            foreach (var tree in trees)
            {
                var skeleton = skeletons[(int)tree.Variant];
                var stemRadius = 0f;
                foreach (var axis in skeleton.Axes)
                    if (axis.Order == 0)
                        stemRadius = Mathf.Max(stemRadius, axis.Nodes[0].Radius * tree.Scale);
                if (stemRadius < SolidFromRadius) continue;
                if (barkOf[(int)tree.Variant] == null)
                {
                    barkOf[(int)tree.Variant] = TreeSolidBark.Build(skeleton, shape, barkSides, BarkName);
                    barks.Add(barkOf[(int)tree.Variant]);
                }
                AddBark(tree, barkOf[(int)tree.Variant]);
                foreach (var axis in skeleton.Axes)
                    if (axis.Order == 0)
                        AddAboveStem(tree, axis, shape);

                // Several stems: a pole up the middle fills the fork between them, where someone could wedge and stand.
                if (shape.stems < 2) continue;
                var crownTop = tree.Position + Vector3.up * (shape.height * tree.Scale * tree.HeightScale);
                AddPiece(tree.Position, crownTop, stemRadius);
            }
        }

        public void Clear()
        {
            foreach (var bark in barks) Destroy(bark);
            barks.Clear();
            if (holder == null) return;
            Destroy(holder);
            holder = null;
        }

        private static void Destroy(Object thing)
        {
            if (Application.isPlaying) Object.Destroy(thing);
            else Object.DestroyImmediate(thing);
        }

        private void AddBark(FloraInstance tree, Mesh bark)
        {
            var piece = new GameObject(BarkName) { hideFlags = HideFlags.DontSave, layer = holder.layer };
            piece.transform.SetParent(holder.transform, false);
            piece.transform.SetPositionAndRotation(tree.Position, Quaternion.Euler(0f, tree.Yaw * Mathf.Rad2Deg, 0f));
            piece.transform.localScale = new Vector3(tree.Scale, tree.Scale * tree.HeightScale, tree.Scale);
            piece.AddComponent<MeshCollider>().sharedMesh = bark;
        }

        // Where the stem parts into limbs its top would be a ledge to stand on: a capsule as thick as the stem at the
        // ground goes on from there up to the top of the crown, where nobody can jump.
        private void AddAboveStem(FloraInstance tree, TreeAxis axis, TreeShape shape)
        {
            var nodes = axis.Nodes;
            var radius = nodes[0].Radius * tree.Scale;
            var stemTop = TreeGroundCheck.WorldOf(tree, nodes[nodes.Count - 1].Position);
            var bottom = stemTop + Vector3.up * radius;
            var crownTop = new Vector3(stemTop.x, tree.Position.y + shape.height * tree.Scale * tree.HeightScale, stemTop.z);
            AddPiece(bottom, crownTop.y > bottom.y ? crownTop : bottom, radius);
        }

        private void AddPiece(Vector3 bottom, Vector3 top, float radius)
        {
            var piece = new GameObject(StemName) { hideFlags = HideFlags.DontSave, layer = holder.layer };
            piece.transform.SetParent(holder.transform, false);
            piece.transform.position = (bottom + top) * Half;
            var along = top - bottom;
            piece.transform.rotation = along.sqrMagnitude > Mathf.Epsilon ? Quaternion.FromToRotation(Vector3.up, along) : Quaternion.identity;
            var capsule = piece.AddComponent<CapsuleCollider>();
            capsule.direction = UpAxis;
            capsule.radius = radius;
            capsule.height = Vector3.Distance(bottom, top) + radius + radius;
        }
    }
}
