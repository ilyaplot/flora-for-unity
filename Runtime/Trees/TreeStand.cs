using System;
using System.Collections.Generic;
using UnityEngine;

namespace Flora
{
    /// <summary>
    /// A stand of one kind whose trees have their own ages. Each tree is grown at the nearest of a few age classes, one
    /// grove per class, and scaled by how much taller or shorter its own age makes it than its class.
    /// </summary>
    public static class TreeStand
    {
        /// <summary>Splits laid-out trees between age classes; result[k] holds the trees of classes[k].</summary>
        public static List<FloraInstance>[] ByAge(IReadOnlyList<FloraInstance> trees, IReadOnlyList<float> ages,
            IReadOnlyList<float> classes, TreeGrowth growth)
        {
            if (trees == null) throw new ArgumentNullException(nameof(trees));
            if (ages == null) throw new ArgumentNullException(nameof(ages));
            if (classes == null) throw new ArgumentNullException(nameof(classes));
            if (growth == null) throw new ArgumentNullException(nameof(growth));
            if (ages.Count != trees.Count) throw new ArgumentException("One age per tree.", nameof(ages));
            if (classes.Count == 0) throw new ArgumentException("At least one age class.", nameof(classes));

            var groves = new List<FloraInstance>[classes.Count];
            for (var index = 0; index < groves.Length; index++) groves[index] = new List<FloraInstance>();
            for (var index = 0; index < trees.Count; index++)
            {
                var tree = trees[index];
                var age = ages[index];
                var nearest = NearestClass(age, classes);
                var taller = growth.HeightShare(age) / growth.HeightShare(classes[nearest]);
                groves[nearest].Add(new FloraInstance(tree.Position, tree.Yaw, tree.Scale * taller, tree.HeightScale, tree.Tint,
                    (int)tree.Variant));
            }

            return groves;
        }

        // Nearest by ratio, not by years: 5 is nearer to 1 than to 15 for a tree.
        public static int NearestClass(float age, IReadOnlyList<float> classes)
        {
            if (age <= 0f) throw new ArgumentOutOfRangeException(nameof(age), age, "A tree has an age above zero.");
            var nearest = 0;
            var closest = float.MaxValue;
            for (var index = 0; index < classes.Count; index++)
            {
                var apart = Mathf.Abs(Mathf.Log(age / classes[index]));
                if (apart >= closest) continue;
                closest = apart;
                nearest = index;
            }

            return nearest;
        }
    }
}
