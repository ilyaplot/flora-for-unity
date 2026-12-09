using UnityEngine;

namespace Flora
{
    /// <summary>
    /// One leaf: a card showing one leaf of the texture, its stalk at the point it grows from. Near leaves are folded
    /// along the midrib, sides up, and the tip bends down: seen from any side a folded leaf is a narrow leaf or a V, never a
    /// line. The fold costs four triangles instead of two.
    /// </summary>
    internal static class TreeLeafCards
    {
        // A folded leaf is two strips across, one from each side of the midrib; a flat one is a single quad.
        private const int FoldedStrips = 2;
        private const float Half = 0.5f;

        /// <param name="stalk">Where the leaf's stalk meets its twig.</param>
        /// <param name="lengthAxis">From the stalk to the tip.</param>
        /// <param name="widthAxis">Across the leaf, so that its cross with the length axis is <paramref name="normal"/>.</param>
        /// <param name="cell">The leaf in the texture, stalk at the cell's bottom middle.</param>
        public static void Add(TreeMeshPart part, Vector3 stalk, Vector3 lengthAxis, Vector3 widthAxis, Vector3 normal, float length,
            float width, Rect cell, Vector4 wind, float leafRandom, float openness, float arch, float cup, bool curved, float onGround)
        {
            var strips = curved ? FoldedStrips : 1;
            var first = part.VertexCount;
            for (var row = 0; row <= 1; row++)
            for (var column = 0; column <= strips; column++)
            {
                var across = column / (float)strips;
                float along = row;
                var side = across * 2f - 1f;
                // Edges rise across the midrib, the tip curves back along it.
                var lift = cup * width * Half * side * side - arch * length * along * along;
                var position = stalk + lengthAxis * (along * length) + widthAxis * ((across - Half) * width) + normal * lift;
                var acrossSlope = widthAxis * width + normal * (cup * width * 2f * side);
                var alongSlope = lengthAxis * length - normal * (2f * arch * length * along);
                var vertexNormal = Vector3.Cross(acrossSlope, alongSlope).normalized;
                if (Vector3.Dot(vertexNormal, normal) < 0f) vertexNormal = -vertexNormal;
                var tangent = acrossSlope.normalized;
                var uv = new Vector2(cell.x + across * cell.width, cell.y + along * cell.height);
                part.Add(position, vertexNormal, new Vector4(tangent.x, tangent.y, tangent.z, 1f), uv, wind, new Vector2(along, leafRandom),
                    openness, onGround);
            }

            var rowLength = strips + 1;
            for (var column = 0; column < strips; column++)
            {
                var lower = first + column;
                var upper = lower + rowLength;
                part.Quad(lower, upper, upper + 1, lower + 1);
            }
        }
    }
}
