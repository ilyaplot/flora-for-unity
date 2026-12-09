using UnityEngine;

namespace Flora
{
    /// <summary>
    /// Fallen leaves and twigs on the ground under the crown. They lie flat a little above the ground; the shader lays
    /// them onto the terrain where they are and keeps them still, and gives fallen leaves their dry colour.
    /// </summary>
    internal static class TreeLitter
    {
        private const float FullTurn = 360f;
        private const float LeafLift = 0.03f;
        // Leaves on top of each other lie a little higher, so they do not flicker through one another.
        private const float LeafStack = 0.02f;
        private const float LeafTilt = 12f;
        private const float LeafSizeShare = 0.7f;
        private const float SizeJitter = 0.3f;
        // Litter is a little darker near the stem, deeper in the crown's shade.
        private const float LitterOpennessAtStem = 0.45f;
        private const float LitterOpennessAtRim = 0.7f;
        // Litter lies evenly under the crown: distance = reach * random ^ this.
        private const float StemGathering = 0.5f;
        private const float TwigShortest = 0.2f;
        private const float TwigLongest = 0.7f;
        private const float TwigThinnest = 0.005f;
        private const float TwigThickest = 0.015f;
        private const int TwigKnees = 3;
        private const float TwigKneeTurn = 35f;
        private const float TwigTipShare = 0.5f;
        private const int TwigSides = 3;
        private const float Half = 0.5f;

        public static void AddLeaves(TreeMeshPart leaves, TreeSkeleton skeleton, TreeShape shape, TreeDetail detail, uint seed)
        {
            var random = new FloraRandom(seed);
            var reach = skeleton.CrownRadii.x * shape.litterReach;
            var cells = shape.leafAtlasColumns * shape.leafAtlasRows;
            for (var leaf = 0; leaf < shape.litterLeaves; leaf++)
            {
                // Draw every number before deciding to keep the leaf, so each level keeps the same leaves where they were.
                var spot = Spot(ref random, reach);
                var turn = random.Range(0f, FullTurn);
                var tilt = random.Range(-LeafTilt, LeafTilt);
                var size = shape.leafLength * LeafSizeShare * (1f + random.Range(-SizeJitter, SizeJitter));
                var lift = LeafLift + random.Value() * LeafStack;
                var cell = random.Index(cells);
                if (leaf % detail.LeafStep != 0) continue;

                size *= detail.LeafScale;
                var lengthAxis = Quaternion.Euler(tilt, turn, 0f) * Vector3.forward;
                var widthAxis = Vector3.Cross(Vector3.up, lengthAxis).normalized;
                var normal = Vector3.Cross(lengthAxis, widthAxis).normalized;
                if (normal.y < 0f) normal = -normal;
                var width = size * shape.leafWidth / shape.leafLength;
                var stalk = new Vector3(spot.x, lift, spot.y) - lengthAxis * (size * Half);
                TreeLeafCards.Add(leaves, stalk, lengthAxis, widthAxis, normal, size, width, shape.LeafCell(cell), Vector4.zero, 0f,
                    OpennessAt(spot, reach), shape.leafArch, shape.leafCup, false, 1f);
            }
        }

        public static void AddTwigs(TreeMeshPart bark, TreeSkeleton skeleton, TreeShape shape, TreeDetail detail, uint seed,
            float barkTileMetres)
        {
            var random = new FloraRandom(seed);
            var reach = skeleton.CrownRadii.x * shape.litterReach;
            for (var twig = 0; twig < shape.litterTwigs; twig++)
            {
                var spot = Spot(ref random, reach);
                var turn = random.Range(0f, FullTurn);
                var length = random.Range(TwigShortest, TwigLongest);
                var radius = random.Range(TwigThinnest, TwigThickest);
                if (radius < detail.MinBarkRadius) continue;

                // A dead twig is crooked: a few knees, each turned a little from the last, thinning to its tip.
                var point = new Vector3(spot.x, radius, spot.y);
                var first = bark.VertexCount;
                var openness = OpennessAt(spot, reach);
                for (var knee = 0; knee <= TwigKnees; knee++)
                {
                    var heading = Quaternion.Euler(0f, turn, 0f) * Vector3.forward;
                    var thickness = radius * Mathf.Lerp(1f, TwigTipShare, knee / (float)TwigKnees);
                    for (var corner = 0; corner <= TwigSides; corner++)
                    {
                        var share = corner / (float)TwigSides;
                        var outward = Quaternion.AngleAxis(share * FullTurn, heading) * Vector3.up;
                        var tangent = Vector3.Cross(heading, outward);
                        var centre = new Vector3(point.x, thickness, point.z);
                        bark.Add(centre + outward * thickness, outward, new Vector4(tangent.x, tangent.y, tangent.z, 1f),
                            new Vector2(share, length * knee / TwigKnees / barkTileMetres), Vector4.zero, Vector2.zero, openness, 1f);
                    }

                    point += heading * (length / TwigKnees);
                    turn += random.Range(-TwigKneeTurn, TwigKneeTurn);
                }

                var ring = TwigSides + 1;
                for (var knee = 0; knee < TwigKnees; knee++)
                for (var corner = 0; corner < TwigSides; corner++)
                {
                    var lower = first + knee * ring + corner;
                    bark.Quad(lower, lower + ring, lower + ring + 1, lower + 1);
                }
            }
        }

        // A point under the crown.
        private static Vector2 Spot(ref FloraRandom random, float reach)
        {
            var angle = random.Range(0f, FullTurn) * Mathf.Deg2Rad;
            var distance = reach * Mathf.Pow(random.Value(), StemGathering);
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
        }

        private static float OpennessAt(Vector2 spot, float reach) =>
            Mathf.Lerp(LitterOpennessAtStem, LitterOpennessAtRim, reach > 0f ? Mathf.Clamp01(spot.magnitude / reach) : 1f);
    }
}
