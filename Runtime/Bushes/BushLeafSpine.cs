using UnityEngine;

namespace Flora
{
    /// <summary>
    /// The line a leaf is built along, from its base at the tuft's centre to its tip. Without a stalk it is one arc that
    /// rises from the centre and arches out. With a stalk it is a steep stalk, the tuft standing like a vase, and a
    /// blade that leaves the stalk's top in the stalk's direction and arches out to the same tip.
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

        private readonly Vector3 start;
        private readonly Vector3 control;
        private readonly Vector3 tip;
        private readonly Vector3 joint;
        private readonly float stalk;

        private BushLeafSpine(Vector3 start, Vector3 control, Vector3 tip, Vector3 joint, float stalk)
        {
            this.start = start;
            this.control = control;
            this.tip = tip;
            this.joint = joint;
            this.stalk = stalk;
        }

        /// <param name="outward">Level direction the leaf grows in.</param>
        /// <param name="openness">0 - a young leaf standing up in the middle, 1 - an old one spread out at the rim.</param>
        /// <param name="length">The leaf's length against the shape's, with its own variation.</param>
        /// <param name="side">-1..1, which way and how far of <see cref="BushShape.sweep"/> the leaf curves sideways.</param>
        public static BushLeafSpine Plan(BushShape shape, Vector3 outward, float openness, float length, float side = 0f)
        {
            var turn = shape.sweep * side;
            var midway = Quaternion.AngleAxis(turn * HalfTurnShare, Vector3.up) * outward;
            var away = Quaternion.AngleAxis(turn, Vector3.up) * outward;
            var innerReach = shape.stalk > 0f ? StalkedInnerReachShare : InnerReachShare;
            var reach = Mathf.Lerp(innerReach, 1f, openness) * shape.spread * length;
            var tipHeight = shape.height * length * Mathf.Lerp(1f, OuterTipHeight * (1f - shape.droop), openness * openness);
            var start = outward * (shape.spread * Mathf.Lerp(BushShape.DefaultCrown, shape.crown, openness));
            var tip = away * reach + Vector3.up * tipHeight;
            if (shape.stalk <= 0f)
            {
                var control = midway * (reach * Mathf.Lerp(InnerControlReach, OuterControlReach, openness))
                              + Vector3.up * (shape.height * length * Mathf.Lerp(InnerControlHeight, shape.arch, openness));
                return new BushLeafSpine(start, control, tip, start, 0f);
            }

            var joint = start + outward * (reach * shape.stalk * JointReachShare)
                              + Vector3.up * (shape.height * length * shape.stalk * Mathf.Lerp(1f, OuterJointHeight, openness));
            var bladeControl = joint + (joint - start).normalized * (Vector3.Distance(joint, tip) * BladeArch);
            return new BushLeafSpine(start, bladeControl, tip, joint, shape.stalk);
        }

        /// <param name="along">0 at the leaf's base, the stalk share at the stalk's top, 1 at the tip.</param>
        public Vector3 PointAt(float along)
        {
            if (stalk <= 0f) return Bezier(start, control, tip, along);
            if (along <= stalk) return Vector3.Lerp(start, joint, along / stalk);
            return Bezier(joint, control, tip, (along - stalk) / (1f - stalk));
        }

        /// <summary>Direction of the leaf at a point; at the stalk's top the blade goes on the way the stalk went.</summary>
        public Vector3 TangentAt(float along)
        {
            if (stalk <= 0f) return BezierTangent(start, control, tip, along);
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
    }
}
