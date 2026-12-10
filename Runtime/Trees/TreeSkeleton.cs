using System.Collections.Generic;
using UnityEngine;

namespace Flora
{
    /// <summary>One point of a stem or branch: where it is, how thick, how far wind swings it.</summary>
    internal readonly struct TreeNode
    {
        public TreeNode(Vector3 position, float radius, float limbDistance, float twigDistance)
        {
            Position = position;
            Radius = radius;
            LimbDistance = limbDistance;
            TwigDistance = twigDistance;
        }

        public Vector3 Position { get; }
        public float Radius { get; }
        /// <summary>Metres along the branches from where this limb leaves the stem; 0 on the stem.</summary>
        public float LimbDistance { get; }
        /// <summary>Metres along the branches from where this twig leaves its limb; 0 on stems and limbs.</summary>
        public float TwigDistance { get; }
    }

    /// <summary>A stem (order 0) or a branch of some order, as a chain of nodes from its base to its tip.</summary>
    internal sealed class TreeAxis
    {
        public TreeAxis(int order, float limbPhase, float twigPhase)
        {
            Order = order;
            LimbPhase = limbPhase;
            TwigPhase = twigPhase;
        }

        public int Order { get; }
        /// <summary>0..1, the swing phase of the limb this axis belongs to.</summary>
        public float LimbPhase { get; }
        /// <summary>0..1, the swing phase of the twig this axis belongs to.</summary>
        public float TwigPhase { get; }
        public List<TreeNode> Nodes { get; } = new List<TreeNode>();
    }

    /// <summary>A bunch of leaves at a point of an outer branch.</summary>
    internal readonly struct TreeCluster
    {
        public TreeCluster(TreeNode node, Vector3 direction, TreeAxis axis)
        {
            Node = node;
            Direction = direction;
            Axis = axis;
        }

        public TreeNode Node { get; }
        public Vector3 Direction { get; }
        public TreeAxis Axis { get; }
    }

    /// <summary>
    /// Grows the stems, branches and leaf clusters of one tree from a <see cref="TreeShape"/> and a seed. Order 1
    /// limbs reach out to the crown, an ellipsoid set by the height and crown width; higher orders grow as shares of
    /// their parents. Everything is worked out once, when the tree is built.
    /// </summary>
    internal sealed class TreeSkeleton
    {
        private const float GoldenAngle = 137.50776f;
        private const float StemSpreadPerStem = 0.6f;
        private const float StemLeanJitter = 0.35f;
        private const float StemLengthJitter = 0.15f;
        private const float AngleJitter = 0.25f;
        private const float LengthJitter = 0.25f;
        private const float AzimuthJitter = 30f;
        private const float MinRadius = 0.006f;
        // A tucked branch keeps at least this share of its length even where the crown's outline is close.
        private const float ShortestTucked = 0.1f;
        private const float CrookStep = 0.35f;
        // A child higher up its parent is shorter and stands steeper, so the crown closes at the top.
        private const float HigherChildShorter = 0.45f;
        private const float HigherChildSteeper = 0.35f;
        private const float ClusterSpacing = 1.1f;
        private const int StemSegments = 8;
        private const int LimbSegments = 6;
        private const int BranchSegments = 4;
        private const int TwigSegments = 3;
        private const float MinLimbReach = 0.3f;
        // Even a drooping branch stops going down this high above the ground, metres.
        private const float GroundClearance = 1.5f;

        private readonly TreeShape shape;
        private FloraRandom random;
        private readonly float crownBase;
        private readonly Vector3 crownCentre;
        private readonly Vector3 crownRadii;

        public TreeSkeleton(TreeShape shape, uint seed)
        {
            this.shape = shape;
            random = new FloraRandom(seed);
            crownBase = shape.height * shape.childStart;
            var halfHeight = Mathf.Max((shape.height - crownBase) * 0.5f, shape.clusterRadius);
            crownCentre = new Vector3(0f, shape.height - halfHeight, 0f);
            crownRadii = new Vector3(shape.height * shape.crownWidth * 0.5f, halfHeight, shape.height * shape.crownWidth * 0.5f);
            for (var stem = 0; stem < shape.stems; stem++) GrowStem(stem);
        }

        public List<TreeAxis> Axes { get; } = new List<TreeAxis>();
        public List<TreeCluster> Clusters { get; } = new List<TreeCluster>();
        public Vector3 CrownCentre => crownCentre;
        public Vector3 CrownRadii => crownRadii;

        /// <summary>0 at the crown's centre, 1 on its surface: how open a point is to the sky.</summary>
        public float Openness(Vector3 point)
        {
            var local = point - crownCentre;
            var scaled = new Vector3(local.x / crownRadii.x, local.y / crownRadii.y, local.z / crownRadii.z);
            return Mathf.Clamp01(scaled.magnitude);
        }

        private void GrowStem(int stem)
        {
            var azimuth = (360f * stem / shape.stems + random.Range(-AzimuthJitter, AzimuthJitter)) * Mathf.Deg2Rad;
            var outward = new Vector3(Mathf.Sin(azimuth), 0f, Mathf.Cos(azimuth));
            var basePoint = shape.stems > 1 ? outward * (shape.stemRadius * StemSpreadPerStem * shape.stems) : Vector3.zero;
            var lean = shape.stemLean * (1f + random.Range(-StemLeanJitter, StemLeanJitter)) * Mathf.Deg2Rad;
            var direction = (Vector3.up * Mathf.Cos(lean) + outward * Mathf.Sin(lean)).normalized;
            var length = shape.height * shape.stemShare * (1f - random.Range(0f, StemLengthJitter) * (shape.stems > 1 ? 1f : 0f));
            var axis = new TreeAxis(0, random.Value(), random.Value());
            Grow(axis, basePoint, direction, length, shape.stemRadius, 0f, 0f, StemSegments);
        }

        private void Grow(TreeAxis axis, Vector3 start, Vector3 direction, float length, float radius, float limbStart, float twigStart, int segments)
        {
            Axes.Add(axis);
            var position = start;
            var heading = direction;
            var step = length / segments;
            var limb = limbStart;
            var twig = twigStart;
            axis.Nodes.Add(new TreeNode(position, radius, limb, twig));
            for (var segment = 1; segment <= segments; segment++)
            {
                var bend = new Vector3(random.Range(-1f, 1f), random.Range(-1f, 1f), random.Range(-1f, 1f)) * (shape.crooked * CrookStep);
                if (axis.Order > 0) heading = KeepOffGround((heading + Vector3.up * (shape.rise * CrookStep) + bend).normalized, position, step);
                else heading = (heading + bend * CrookStep).normalized;
                position += heading * step;
                if (axis.Order >= 1) limb += step;
                if (axis.Order >= 2) twig += step;
                var along = segment / (float)segments;
                axis.Nodes.Add(new TreeNode(position, Mathf.Max(radius * (1f - shape.taper * along), Mathf.Min(MinRadius, shape.stemRadius)), limb, twig));
            }

            if (axis.Order < shape.orders) GrowChildren(axis, length);
            else AddClusters(axis, length);
        }

        // Branches grow up and out, the low ones too. A drooping kind may hang its branches, but never down to the ground.
        private Vector3 KeepOffGround(Vector3 heading, Vector3 position, float step)
        {
            var lowest = shape.rise >= 0f ? 0f : -1f;
            if (position.y + heading.y * step < GroundClearance) lowest = 0f;
            if (heading.y >= lowest) return heading;
            var level = new Vector3(heading.x, 0f, heading.z);
            if (level.sqrMagnitude < Mathf.Epsilon) return Vector3.up;
            return (level.normalized + Vector3.up * lowest).normalized;
        }

        private void GrowChildren(TreeAxis parent, float parentLength)
        {
            var firstShare = parent.Order == 0 ? Mathf.Clamp01(crownBase / Mathf.Max(parentLength, Mathf.Epsilon)) : shape.childStart;
            var startAzimuth = random.Range(0f, 360f);
            var count = parent.Order == 0 && shape.limbs > 0 ? shape.limbs : shape.children;
            for (var child = 0; child < count; child++)
            {
                var spread = count > 1 ? child / (float)(count - 1) : 1f;
                var share = Mathf.Lerp(Mathf.Lerp(firstShare, 1f, spread), 1f, shape.forkAtTip);
                var node = NodeAt(parent, share, out var heading);
                var azimuth = startAzimuth + GoldenAngle * child + random.Range(-AzimuthJitter, AzimuthJitter);
                var angle = shape.childAngle * (1f - HigherChildSteeper * spread * (1f - shape.forkAtTip))
                            * (1f + random.Range(-AngleJitter, AngleJitter));
                var direction = Turn(heading, angle, azimuth);
                var length = ChildLength(parent, parentLength, node.Position, direction, spread) * (1f + random.Range(-LengthJitter, LengthJitter));
                var order = parent.Order + 1;
                var axis = new TreeAxis(order, order == 1 ? random.Value() : parent.LimbPhase, order == 2 ? random.Value() : parent.TwigPhase);
                var segments = order == 1 ? LimbSegments : order == 2 ? BranchSegments : TwigSegments;
                Grow(axis, node.Position, direction, length, node.Radius * shape.childRadius, node.LimbDistance,
                    order == 2 ? 0f : node.TwigDistance, segments);
            }

            if (shape.forkAtTip < 1f && parent.Order == shape.orders - 1) AddClusters(parent, parentLength);
        }

        private float ChildLength(TreeAxis parent, float parentLength, Vector3 start, Vector3 direction, float spread)
        {
            var shorter = 1f - HigherChildShorter * spread * (1f - shape.forkAtTip);
            if (parent.Order > 0)
            {
                // A tucked crown keeps its branches and twigs inside its outline: no rods poking out of the dome.
                var length = parentLength * shape.childLength * shorter;
                var inside = Mathf.Max(DistanceToCrown(start, direction), length * ShortestTucked);
                return Mathf.Lerp(length, Mathf.Min(length, inside), shape.crownTuck);
            }

            // A limb reaches out towards the crown's surface; a tucked crown's limb never past it.
            var reach = DistanceToCrown(start, direction);
            var share = shape.limbReach > 0f ? shape.limbReach : shape.childLength;
            var limb = Mathf.Max(reach * share * shorter, shape.height * MinLimbReach * share);
            return Mathf.Lerp(limb, Mathf.Min(limb, Mathf.Max(reach, limb * ShortestTucked)), shape.crownTuck);
        }

        private float DistanceToCrown(Vector3 start, Vector3 direction)
        {
            var origin = start - crownCentre;
            var scaledOrigin = new Vector3(origin.x / crownRadii.x, origin.y / crownRadii.y, origin.z / crownRadii.z);
            var scaledDirection = new Vector3(direction.x / crownRadii.x, direction.y / crownRadii.y, direction.z / crownRadii.z);
            // Where the ray meets the unit sphere: squared * t^2 + 2 * linear * t + constant = 0.
            var squared = Vector3.Dot(scaledDirection, scaledDirection);
            var linear = Vector3.Dot(scaledOrigin, scaledDirection);
            var constant = Vector3.Dot(scaledOrigin, scaledOrigin) - 1f;
            var discriminant = linear * linear - squared * constant;
            if (discriminant <= 0f) return 0f;
            return Mathf.Max(0f, (-linear + Mathf.Sqrt(discriminant)) / squared);
        }

        private void AddClusters(TreeAxis axis, float length)
        {
            var leafy = length * shape.leafyShare;
            var count = Mathf.Max(1, Mathf.CeilToInt(leafy / (shape.clusterRadius * ClusterSpacing)));
            for (var cluster = 0; cluster < count; cluster++)
            {
                var share = count == 1 ? 1f : 1f - shape.leafyShare * cluster / (count - 1f) * (1f - shape.forkAtTip);
                var node = NodeAt(axis, share, out var heading);
                Clusters.Add(new TreeCluster(node, heading, axis));
            }
        }

        private static TreeNode NodeAt(TreeAxis axis, float share, out Vector3 heading)
        {
            var nodes = axis.Nodes;
            var place = Mathf.Clamp01(share) * (nodes.Count - 1);
            var index = Mathf.Min(Mathf.FloorToInt(place), nodes.Count - 2);
            var blend = place - index;
            var from = nodes[index];
            var to = nodes[index + 1];
            heading = (to.Position - from.Position).normalized;
            return new TreeNode(Vector3.Lerp(from.Position, to.Position, blend), Mathf.Lerp(from.Radius, to.Radius, blend),
                Mathf.Lerp(from.LimbDistance, to.LimbDistance, blend), Mathf.Lerp(from.TwigDistance, to.TwigDistance, blend));
        }

        /// <summary>Turns <paramref name="heading"/> away from itself by <paramref name="angle"/>, towards <paramref name="azimuth"/>.</summary>
        internal static Vector3 Turn(Vector3 heading, float angle, float azimuth)
        {
            var side = Vector3.Cross(heading, Mathf.Abs(heading.y) < 0.99f ? Vector3.up : Vector3.right).normalized;
            var axis = Quaternion.AngleAxis(azimuth, heading) * side;
            return (Quaternion.AngleAxis(angle, axis) * heading).normalized;
        }
    }
}
