using System.Collections.Generic;
using UnityEngine;

namespace Flora
{
    /// <summary>
    /// Solid tufts: one upright capsule in the middle of each tuft, as wide as a share of its spread, so whoever walks or
    /// jumps into a stiff, spiny plant stops at it and goes round it. Small tufts get small capsules, as tall as a minimum
    /// height at least, so nobody jumps onto a low tuft and stands on it.
    /// </summary>
    internal sealed class BushColliders
    {
        private const string HolderName = "Tuft colliders";
        private const string TuftName = "Tuft";
        private const int UpAxis = 1;
        private const float Half = 0.5f;
        private GameObject holder;

        public void Build(Transform parent, IReadOnlyList<FloraInstance> tufts, BushShape shape, float solidShare, float solidHeight)
        {
            Clear();
            if (solidShare <= 0f) return;
            holder = new GameObject(HolderName) { hideFlags = HideFlags.DontSave, layer = parent.gameObject.layer };
            holder.transform.SetParent(parent, true);
            foreach (var tuft in tufts)
            {
                var piece = new GameObject(TuftName) { hideFlags = HideFlags.DontSave, layer = holder.layer };
                piece.transform.SetParent(holder.transform, false);
                var height = Mathf.Max(shape.height * tuft.Scale * tuft.HeightScale, solidHeight);
                piece.transform.position = tuft.Position + Vector3.up * (height * Half);
                var capsule = piece.AddComponent<CapsuleCollider>();
                capsule.direction = UpAxis;
                capsule.radius = shape.spread * tuft.Scale * solidShare;
                capsule.height = Mathf.Max(height, capsule.radius + capsule.radius);
            }
        }

        public void Clear()
        {
            if (holder == null) return;
            if (Application.isPlaying) Object.Destroy(holder);
            else Object.DestroyImmediate(holder);
            holder = null;
        }
    }
}
