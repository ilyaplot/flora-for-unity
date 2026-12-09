using System;
using System.Collections.Generic;
using UnityEngine;

namespace Flora
{
    /// <summary>One ribbed column or arm of a cactus: its axis from the base to the top and its radius at the ridges.</summary>
    public sealed class CactusStem
    {
        private readonly Vector3[] axis;
        private readonly float[] lengths;

        /// <param name="axis">Points of the axis from the base up, close enough together to follow its bends.</param>
        /// <param name="neckAt">An arm is thinner where it leaves its column: up to this far along it, metres; 0 for a column.</param>
        /// <param name="bark">Old bark covers the stem up to this height above the cactus's foot, metres; 0 for none.</param>
        public CactusStem(IReadOnlyList<Vector3> axis, float radius, float random, float neckAt, float bark)
        {
            if (axis == null) throw new ArgumentNullException(nameof(axis));
            if (axis.Count < 2) throw new ArgumentException("A stem needs at least two axis points.", nameof(axis));
            this.axis = new Vector3[axis.Count];
            lengths = new float[axis.Count];
            for (var point = 0; point < axis.Count; point++)
            {
                this.axis[point] = axis[point];
                if (point > 0) lengths[point] = lengths[point - 1] + Vector3.Distance(axis[point - 1], axis[point]);
            }

            Radius = radius;
            Random = random;
            NeckAt = neckAt;
            Bark = bark;
        }

        public IReadOnlyList<Vector3> Axis => axis;
        public float Radius { get; }
        /// <summary>0..1, differs from stem to stem.</summary>
        public float Random { get; }
        public float NeckAt { get; }
        public float Bark { get; }
        public float Length => lengths[lengths.Length - 1];
        public Vector3 Base => axis[0];
        public Vector3 Top => axis[axis.Length - 1];

        /// <summary>Distance along the axis from the base to the given axis point, metres.</summary>
        public float LengthAt(int point) => lengths[point];

        /// <summary>Direction of the axis at the given axis point.</summary>
        public Vector3 TangentAt(int point)
        {
            var before = axis[Mathf.Max(0, point - 1)];
            var after = axis[Mathf.Min(axis.Length - 1, point + 1)];
            return (after - before).normalized;
        }
    }
}
