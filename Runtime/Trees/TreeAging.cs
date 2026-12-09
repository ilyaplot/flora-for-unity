using System;
using UnityEngine;

namespace Flora
{
    /// <summary>
    /// Regrows a kind's shape for an age. Youth fades out by about half the shape's age: a young tree keeps its leader
    /// through the crown, branches steeply up, has a narrow crown, a smooth stem and no root buttresses. Past the shape's
    /// age the tree goes on getting old: wider crown, heavier and more level limbs, bigger buttresses, rougher bark.
    /// </summary>
    public static class TreeAging
    {
        // Share of the shape's age by which youth has faded out, and by which old age has fully come.
        private const float YouthEnds = 0.6f;
        private const float OldAgeFull = 2.5f;
        private const float MinRadius = 0.0015f;
        private const float MinSize = 0.05f;

        private const float YoungStemShare = 0.85f;
        // A young tree branches from right above the ground: a sapling is a bush of shoots round its stem.
        private const float YoungChildStart = 0.1f;
        // A young shoot is leafy along most of its length, but not down at the ground.
        private const float YoungLeafyShare = 0.8f;
        private const float YoungChildAngle = 40f;
        private const float YoungCrownWidth = 0.7f;
        private const float YoungRise = 0.4f;
        private const float YoungStraightness = 0.4f;
        private const int YoungChildren = 7;
        // A seedling has only a couple of shoots; it gets all a young tree's shoots by this age, years.
        private const float AllShootsAt = 3f;
        private const int SeedlingLeaves = 3;
        private const float SeedlingLeafShare = 0.4f;
        // A young crown's clusters are as much smaller as the tree is, down to this share of the kind's.
        private const float ClusterShrinkPerHeight = 2f;

        private const float OldCrownWiden = 0.1f;
        // An old stem goes on thickening long after the tree stops growing taller.
        private const float OldStemSwell = 0.6f;
        // An old crown is a dome down to low limbs: limbs start lower and the crown is fuller.
        private const float OldChildStartDrop = 0.4f;
        // A grown crown fills in from its middle years: leaves further in along the twigs and a little larger. Not more
        // twigs or more leaves to a cluster: an old crown would cost several times the triangles.
        private const float FullCrownFrom = 0.5f;
        private const float FullCrownAt = 1.5f;
        private const float FullCrownLeafSize = 0.2f;
        private const float FullCrownLeafyShare = 0.85f;
        // Spray cards come with a grown crown, between these shares of the shape's age; a young open crown has none.
        private const float SpraysFrom = 0.3f;
        private const float SpraysFull = 0.7f;
        private const float OldChildAngle = -6f;
        private const float OldCrooked = 0.2f;
        private const float OldRootFlare = 0.6f;
        private const float OldBarkBumps = 0.5f;
        private const float MaxBarkBumps = 0.5f;

        public static TreeShape Grow(TreeShape adult, TreeGrowth growth, float age)
        {
            if (adult == null) throw new ArgumentNullException(nameof(adult));
            if (growth == null) throw new ArgumentNullException(nameof(growth));
            if (age <= 0f) throw new ArgumentOutOfRangeException(nameof(age), age, "A tree has an age above zero.");
            var shape = adult.Copy();
            var youth = Youth(growth, age);
            var old = OldAge(growth, age);
            var full = FullCrown(growth, age);
            var tall = growth.HeightShare(age);

            shape.height = Mathf.Max(MinSize, adult.height * tall);
            shape.stemRadius = Mathf.Max(MinRadius, adult.stemRadius * Mathf.Pow(tall, growth.stemThickening) * (1f + OldStemSwell * old));
            shape.orders = Mathf.Clamp(Mathf.CeilToInt(adult.orders * Mathf.Log(1f + age) / Mathf.Log(1f + growth.shapeAge)), 1, adult.orders);
            var shoots = Mathf.Lerp(adult.children, Mathf.Max(YoungChildren, adult.children), youth) * Mathf.Min(1f, age / AllShootsAt);
            shape.children = Mathf.Max(1, Mathf.RoundToInt(shoots));
            shape.stemShare = Mathf.Lerp(adult.stemShare, Mathf.Max(adult.stemShare, YoungStemShare), youth);
            shape.childStart = Mathf.Lerp(adult.childStart, YoungChildStart, youth) * (1f - OldChildStartDrop * old);
            shape.childAngle = Mathf.Lerp(adult.childAngle, YoungChildAngle, youth) + OldChildAngle * old;
            shape.crownWidth = Mathf.Lerp(adult.crownWidth, YoungCrownWidth, youth) * (1f + OldCrownWiden * old);
            shape.rise = Mathf.Lerp(adult.rise, YoungRise, youth);
            shape.crooked = Mathf.Clamp01(adult.crooked * Mathf.Lerp(1f, YoungStraightness, youth) + OldCrooked * old);
            shape.stemLean = adult.stemLean * (1f - youth);

            shape.leavesPerCluster = Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(adult.leavesPerCluster, SeedlingLeaves, youth * youth)));
            shape.leafyShare = Mathf.Lerp(Mathf.Lerp(adult.leafyShare, Mathf.Max(adult.leafyShare, YoungLeafyShare), youth),
                Mathf.Max(adult.leafyShare, FullCrownLeafyShare), full);
            // A seedling's few leaves are flat and show their lobes; a crown's leaves fold and droop.
            var flat = youth * youth;
            shape.leafArch = adult.leafArch * (1f - flat);
            shape.leafCup = adult.leafCup * (1f - flat);
            var sprays = Mathf.SmoothStep(0f, 1f, (age / growth.shapeAge - SpraysFrom) / (SpraysFull - SpraysFrom));
            shape.spraysPerCluster = Mathf.RoundToInt(adult.spraysPerCluster * sprays);
            var leafShare = Mathf.Lerp(1f, SeedlingLeafShare, youth * youth) * (1f + FullCrownLeafSize * full);
            shape.leafLength = adult.leafLength * leafShare;
            shape.leafWidth = adult.leafWidth * leafShare;
            shape.clusterRadius = Mathf.Max(MinSize, adult.clusterRadius * Mathf.Min(1f, tall * ClusterShrinkPerHeight));

            var grownUp = 1f - youth;
            shape.rootFlare = adult.rootFlare * grownUp * (1f + OldRootFlare * old);
            shape.rootHeight = Mathf.Max(MinSize, adult.rootHeight * tall);
            shape.barkBumps = Mathf.Min(MaxBarkBumps, adult.barkBumps * grownUp * (1f + OldBarkBumps * old));
            shape.litterLeaves = Mathf.RoundToInt(adult.litterLeaves * tall * tall);
            shape.litterTwigs = Mathf.RoundToInt(adult.litterTwigs * tall * tall);
            shape.Validate();
            return shape;
        }

        /// <summary>1 for a seedling, fading to 0 by about half the shape's age.</summary>
        public static float Youth(TreeGrowth growth, float age) => 1f - Mathf.SmoothStep(0f, 1f, age / growth.shapeAge / YouthEnds);

        /// <summary>0 up to the shape's age, rising to 1 by two and a half times it.</summary>
        public static float OldAge(TreeGrowth growth, float age) =>
            Mathf.SmoothStep(0f, 1f, (age / growth.shapeAge - 1f) / (OldAgeFull - 1f));

        /// <summary>How filled in the crown is past its youth: 0 at half the shape's age, 1 at one and a half times it.</summary>
        public static float FullCrown(TreeGrowth growth, float age) =>
            Mathf.SmoothStep(0f, 1f, (age / growth.shapeAge - FullCrownFrom) / (FullCrownAt - FullCrownFrom));
    }
}
