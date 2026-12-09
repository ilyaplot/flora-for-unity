using UnityEngine;

namespace Flora
{
    /// <summary>
    /// The line a leaf is built along, from its base at the tuft's centre to its tip. Without a stalk it is one arc that
    /// rises from the centre and arches out; the more the leaves rise like a sheaf, the more the arc goes straight up
    /// from the base and comes down to its tip from above, like a fountain. With a stalk it is a steep stalk, the tuft
    /// standing like a vase, and a blade that leaves the stalk's top in the stalk's direction and arches out to the same
    /// tip. A broken leaf folds down to the ground; a dead one lies on it.
    /// </summary>
    internal readonly struct BushLeafSpine
    {
        private const float InnerReachShare = 0.18f;
        // Young leaves on stalks already lean out from the middle; in a rosette they stand straight up.
        private const float StalkedInnerReachShare = 0.4f;
        private const float InnerControlReach = 0.08f;
        private const float OuterControlReach = 0.5f;
        private const float InnerControlHeight = 0.8f;
        private const float OuterTipHeight = 0.55f;
        // The stalk's top: out from the centre by this share of the leaf's reach times the stalk share, and up by the
        // stalk share of the tuft's height, a little lower on the outer leaves.
        private const float JointReachShare = 0.5f;
        private const float OuterJointHeight = 0.9f;
        // How far the blade keeps the stalk's direction before it bends to its tip, share of the way to the tip.
        private const float BladeArch = 0.35f;
        // A curving leaf is half way round its turn at its bend.
        private const float HalfTurnShare = 0.5f;
        // A cubic arc's handles two thirds of the way to the one control point trace the same arc as that point does.
        private const float SameArcHandle = 2f / 3f;
        private const float CubicWeight = 3f;
        private const float CubicTangentWeight = 6f;
        private const float HalfWay = 0.5f;
        // A dead leaf hangs from a little way up the base down to the ground and lies on it: its start, middle and tip
        // this share of the tuft's height above the ground, its middle this share of the way out.
        private const float DeadStartHeight = 0.07f;
        private const float DeadControlHeight = 0f;
        private const float DeadControlReach = 0.3f;
        private const float DeadTipHeight = 0.012f;
        // A broken leaf keeps its rise from the base and folds down: its tip lies on the ground at this share of its
        // reach, this share of the tuft's height above it.
        private const float BrokenReachShare = 0.8f;
        private const float BrokenTipHeight = 0.02f;

        private readonly Vector3 start;
        private readonly Vector3 control;
        private readonly Vector3 farControl;
        private readonly Vector3 tip;
        private readonly Vector3 joint;
        private readonly float stalk;

        private BushLeafSpine(Vector3 start, Vector3 control, Vector3 farControl, Vector3 tip, Vector3 joint, float stalk)
        {
            this.start = start;
            this.control = control;
            this.farControl = farControl;
            this.tip = tip;
            this.joint = joint;
            this.stalk = stalk;
        }

        /// <summary>The line of one planned leaf: a living one, one broken and bent down, or a dead one on the ground.</summary>
        public static BushLeafSpine Plan(BushShape shape, LeafPlan leaf, Vector3 outward)
        {
            var length = BushLeafLayout.LengthAt(leaf.Openness, leaf.LengthScale);
            if (!leaf.Dead) return Plan(shape, outward, leaf.Openness, length, leaf.Side, leaf.IsBroken);
            var reach = shape.spread * length;
            var start = outward * (shape.spread * shape.crown) + Vector3.up * (shape.height * DeadStartHeight);
            var control = outward * (reach * DeadControlReach) + Vector3.up * (shape.height * DeadControlHeight);
            var tip = outward * reach + Vector3.up * (shape.height * DeadTipHeight);
            return Arc(start, control, tip, 0f);
        }

        /// <param name="outward">Level direction the leaf grows in.</param>
        /// <param name="openness">0 - a young leaf standing up in the middle, 1 - an old one spread out at the rim.</param>
        /// <param name="length">The leaf's length against the shape's, with its own variation.</param>
        /// <param name="side">-1..1, which way and how far of <see cref="BushShape.sweep"/> the leaf curves sideways.</param>
        /// <param name="broken">The leaf keeps its rise from the base and folds down to the ground.</param>
        public static BushLeafSpine Plan(BushShape shape, Vector3 outward, float openness, float length, float side = 0f,
            bool broken = false)
        {
            var turn = shape.sweep * side;
            var midway = Quaternion.AngleAxis(turn * HalfTurnShare, Vector3.up) * outward;
            var away = Quaternion.AngleAxis(turn, Vector3.up) * outward;
            var innerReach = shape.stalk > 0f ? StalkedInnerReachShare : InnerReachShare;
            var reach = Mathf.Lerp(innerReach, 1f, openness) * shape.spread * length;
            var tipHeight = shape.height * length * Mathf.Lerp(1f, OuterTipHeight * (1f - shape.droop), openness * openness);
            var startReach = shape.spread * Mathf.Lerp(BushShape.DefaultCrown, shape.crown, openness);
            var start = outward * startReach;
            var tip = away * reach + Vector3.up * tipHeight;
            if (shape.stalk <= 0f)
            {
                var archHeight = shape.height * length * Mathf.Lerp(InnerControlHeight, shape.arch, openness);
                var control = midway * (reach * Mathf.Lerp(InnerControlReach, OuterControlReach, openness)) + Vector3.up * archHeight;
                // A straight leaf has its control point halfway along the line from base to tip.
                control = Vector3.Lerp(control, Vector3.Lerp(start, tip, HalfWay), shape.straightness);
                if (broken) tip = BentDown(shape, tip);
                return Arc(start, control, tip, shape.rise, archHeight);
            }

            var joint = start + outward * (reach * shape.stalk * JointReachShare)
                              + Vector3.up * (shape.height * length * shape.stalk * Mathf.Lerp(1f, OuterJointHeight, openness));
            var bladeControl = joint + (joint - start).normalized * (Vector3.Distance(joint, tip) * BladeArch);
            if (broken) tip = BentDown(shape, tip);
            return new BushLeafSpine(start, bladeControl, bladeControl, tip, joint, shape.stalk);
        }

        /// <summary>
        /// One arc from the base to the tip through a control point. Rising like a sheaf, it goes straight up from its
        /// base to the arch's height and comes down to its tip from above; with no rise it is the plain arc.
        /// </summary>
        private static BushLeafSpine Arc(Vector3 start, Vector3 control, Vector3 tip, float rise, float archHeight = 0f)
        {
            var nearHandle = Vector3.Lerp(start + (control - start) * SameArcHandle, start + Vector3.up * archHeight, rise);
            var overTip = new Vector3(tip.x, archHeight, tip.z);
            var farHandle = Vector3.Lerp(tip + (control - tip) * SameArcHandle, overTip, rise);
            return new BushLeafSpine(start, nearHandle, farHandle, tip, start, 0f);
        }

        /// <summary>Where the tip of a leaf broken partway lies: on the ground, a little short of where it reached.</summary>
        private static Vector3 BentDown(BushShape shape, Vector3 tip)
        {
            var level = new Vector3(tip.x, 0f, tip.z);
            return level * BrokenReachShare + Vector3.up * (shape.height * BrokenTipHeight);
        }

        /// <param name="along">0 at the leaf's base, the stalk share at the stalk's top, 1 at the tip.</param>
        public Vector3 PointAt(float along)
        {
            if (stalk <= 0f) return Cubic(start, control, farControl, tip, along);
            if (along <= stalk) return Vector3.Lerp(start, joint, along / stalk);
            return Bezier(joint, control, tip, (along - stalk) / (1f - stalk));
        }

        /// <summary>Direction of the leaf at a point; at the stalk's top the blade goes on the way the stalk went.</summary>
        public Vector3 TangentAt(float along)
        {
            if (stalk <= 0f) return CubicTangent(start, control, farControl, tip, along);
            if (along <= stalk) return joint - start;
            return BezierTangent(joint, control, tip, (along - stalk) / (1f - stalk));
        }

        private static Vector3 Bezier(Vector3 from, Vector3 middle, Vector3 to, float along)
        {
            var rest = 1f - along;
            return rest * rest * from + 2f * rest * along * middle + along * along * to;
        }

        private static Vector3 BezierTangent(Vector3 from, Vector3 middle, Vector3 to, float along) =>
            2f * (1f - along) * (middle - from) + 2f * along * (to - middle);

        private static Vector3 Cubic(Vector3 from, Vector3 near, Vector3 far, Vector3 to, float along)
        {
            var rest = 1f - along;
            return rest * rest * rest * from + CubicWeight * rest * rest * along * near
                   + CubicWeight * rest * along * along * far + along * along * along * to;
        }

        private static Vector3 CubicTangent(Vector3 from, Vector3 near, Vector3 far, Vector3 to, float along)
        {
            var rest = 1f - along;
            return CubicWeight * rest * rest * (near - from) + CubicTangentWeight * rest * along * (far - near)
                   + CubicWeight * along * along * (to - far);
        }
    }
}
