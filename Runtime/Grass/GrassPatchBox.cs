using System;
using System.Collections.Generic;
using UnityEngine;

namespace Flora
{
    /// <summary>
    /// The box every blade of a grass patch grows in. Tells whether any blade can be drawn for a view with the tests the
    /// cull shader gives each blade, never stricter, so a patch that is too far or out of view skips its culling pass
    /// and its draws.
    /// </summary>
    internal readonly struct GrassPatchBox
    {
        private const float Half = 0.5f;

        private readonly Vector3 low;
        private readonly Vector3 high;
        private readonly float tallestBlade;

        /// <param name="centre">Middle of the patch on the ground.</param>
        /// <param name="side">Side of the square the blades are laid on, metres.</param>
        /// <param name="strayReach">How far past the square's edge a blade may stand, metres.</param>
        /// <param name="lowestGround">Lowest height the ground under the patch can have.</param>
        /// <param name="highestGround">Highest height the ground under the patch can have.</param>
        public GrassPatchBox(Vector3 centre, float side, float strayReach, float lowestGround, float highestGround, float tallestBlade)
        {
            if (side < 0f) throw new ArgumentOutOfRangeException(nameof(side), side, "A patch cannot have a negative side.");
            if (highestGround < lowestGround)
                throw new ArgumentException($"The ground cannot be highest at {highestGround} and lowest at {lowestGround}.", nameof(highestGround));
            var reach = side * Half + Mathf.Max(0f, strayReach);
            low = new Vector3(centre.x - reach, lowestGround, centre.z - reach);
            high = new Vector3(centre.x + reach, highestGround, centre.z + reach);
            this.tallestBlade = Mathf.Max(0f, tallestBlade);
        }

        /// <summary>False when the shader would cull every blade: all further than the draw distance or all outside the view.</summary>
        public bool CanBeDrawn(Vector3 eye, IReadOnlyList<Plane> planes, float maxDrawDistance)
        {
            if (planes == null) throw new ArgumentNullException(nameof(planes));
            var nearest = Vector3.Max(low, Vector3.Min(eye, high));
            if (Vector3.Distance(eye, nearest) > maxDrawDistance) return false;
            // The shader keeps a blade whose middle is within a blade's height of the view.
            var top = high.y + tallestBlade * Half;
            for (var index = 0; index < planes.Count; index++)
            {
                var normal = planes[index].normal;
                // The corner of the box furthest along the plane's normal: if even it is behind, the whole box is.
                var corner = new Vector3(normal.x >= 0f ? high.x : low.x, normal.y >= 0f ? top : low.y, normal.z >= 0f ? high.z : low.z);
                if (planes[index].GetDistanceToPoint(corner) < -tallestBlade) return false;
            }

            return true;
        }
    }
}
