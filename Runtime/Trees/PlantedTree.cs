using System;
using System.Collections.Generic;
using UnityEngine;

namespace Flora
{
    /// <summary>A tree stood by hand, in a form the scene can keep: <see cref="FloraInstance"/> is read-only.</summary>
    [Serializable]
    internal struct PlantedTree
    {
        public Vector3 position;
        public float yaw;
        public float scale;
        public float heightScale;
        public float tint;
        public int variant;

        public static List<PlantedTree> Pack(IReadOnlyList<FloraInstance> trees)
        {
            var packed = new List<PlantedTree>(trees.Count);
            foreach (var tree in trees)
                packed.Add(new PlantedTree
                {
                    position = tree.Position, yaw = tree.Yaw, scale = tree.Scale, heightScale = tree.HeightScale, tint = tree.Tint,
                    variant = (int)tree.Variant,
                });
            return packed;
        }

        // Variants past the grove's count wrap round, so a stand laid out for more variants still draws.
        public static IEnumerable<FloraInstance> Unpack(List<PlantedTree> planted, int variants)
        {
            foreach (var tree in planted)
                yield return new FloraInstance(tree.position, tree.yaw, tree.scale, tree.heightScale, tree.tint, tree.variant % variants);
        }
    }
}
