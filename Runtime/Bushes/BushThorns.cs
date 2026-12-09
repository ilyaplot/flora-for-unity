using UnityEngine;

namespace Flora
{
    /// <summary>
    /// Small hooked teeth along the edges of a leaf and a hard spine going on from its tip, as on Agave. They are
    /// built only close up: further away they are smaller than a pixel and would flicker.
    /// </summary>
    internal static class BushThorns
    {
        // Teeth stand along this stretch of the blade: none at the narrow base, none just below the spine.
        private const float FirstToothAlong = 0.1f;
        private const float LastToothAlong = 0.92f;
        // Teeth near the base are bigger than those near the tip by this much.
        private const float BaseToothGrowth = 0.6f;
        // A tooth's base along the edge, share of its height; its point hooks towards the leaf tip by this share.
        private const float ToothBaseShare = 1.1f;
        private const float ToothHookShare = 0.55f;
        private const float HalfShare = 0.5f;
        private const float MiddleAcross = 0.5f;
        private const int SpineSides = 3;
        private const float FullTurn = 2f * Mathf.PI;
        // The spine grows out of the blade a little below its very tip, where the blade still has some width.
        private const float SpineFromAlong = 0.985f;

        public static void Add(BushShape shape, LeafPlan leaf, BushLeafSpine spine, BushMeshBuilder mesh)
        {
            if (shape.teeth > 0 && shape.toothSize > 0f)
                for (var tooth = 0; tooth < shape.teeth; tooth++)
                {
                    var bladeAlong = Mathf.Lerp(FirstToothAlong, LastToothAlong, (tooth + HalfShare) / shape.teeth);
                    AddTooth(shape, leaf, spine, mesh, bladeAlong, -1f);
                    AddTooth(shape, leaf, spine, mesh, bladeAlong, 1f);
                }

            if (shape.spine > 0f) AddSpine(shape, leaf, spine, mesh);
        }

        private static float AlongOfBlade(BushShape shape, float bladeAlong) =>
            shape.stalk > 0f ? shape.stalk + bladeAlong * (1f - shape.stalk) : bladeAlong;

        /// <param name="sign">-1 the left edge, 1 the right one.</param>
        private static void AddTooth(BushShape shape, LeafPlan leaf, BushLeafSpine spine, BushMeshBuilder mesh, float bladeAlong, float sign)
        {
            var along = AlongOfBlade(shape, bladeAlong);
            var row = BushLeafRow.At(shape, leaf, spine, along, 1f);
            var edge = row.PointAcross(shape, leaf, sign);
            var forward = row.Forward.normalized;
            var size = shape.toothSize * Mathf.Lerp(1f + BaseToothGrowth, 1f, bladeAlong);
            var halfBase = forward * (size * ToothBaseShare * HalfShare);
            var point = edge + row.OutOfEdge(shape, sign) * size + forward * (size * ToothHookShare);
            var uv = new Vector2(sign < 0f ? 0f : 1f, bladeAlong);
            // A tooth moves out with its edge when a far leaf is widened.
            var fromMidrib = edge - row.PointAcross(shape, leaf, 0f);
            var back = mesh.AddVertex(edge - halfBase, fromMidrib, uv, along, leaf, BushMeshBuilder.ThornPart);
            var front = mesh.AddVertex(edge + halfBase, fromMidrib, uv, along, leaf, BushMeshBuilder.ThornPart);
            var tip = mesh.AddVertex(point, fromMidrib, uv, along, leaf, BushMeshBuilder.ThornPart);
            // Wound like the blade, so the tooth's normal points the way the leaf's upper face does.
            if (sign > 0f) mesh.AddTriangle(back, tip, front);
            else mesh.AddTriangle(back, front, tip);
        }

        /// <summary>A thin three-sided cone from just below the leaf tip, on in the tip's direction.</summary>
        private static void AddSpine(BushShape shape, LeafPlan leaf, BushLeafSpine spine, BushMeshBuilder mesh)
        {
            var bladeFrom = SpineFromAlong;
            var along = AlongOfBlade(shape, bladeFrom);
            var row = BushLeafRow.At(shape, leaf, spine, along, 1f);
            var forward = row.Forward.normalized;
            var face = row.Face;
            var side = Vector3.Cross(forward, face);
            var baseCentre = row.PointAcross(shape, leaf, 0f) - face * (row.Thickness * HalfShare);
            var tipPoint = spine.PointAt(1f) + forward * shape.spine;
            var radius = shape.spineWidth * HalfShare;
            var uv = new Vector2(MiddleAcross, 1f);
            var corners = new Vector3[SpineSides];
            for (var corner = 0; corner < SpineSides; corner++)
            {
                var angle = FullTurn * corner / SpineSides;
                corners[corner] = baseCentre + (face * Mathf.Cos(angle) + side * Mathf.Sin(angle)) * radius;
            }

            for (var corner = 0; corner < SpineSides; corner++)
            {
                var next = (corner + 1) % SpineSides;
                var first = mesh.AddVertex(corners[corner], Vector3.zero, uv, along, leaf, BushMeshBuilder.ThornPart);
                var second = mesh.AddVertex(corners[next], Vector3.zero, uv, along, leaf, BushMeshBuilder.ThornPart);
                var apex = mesh.AddVertex(tipPoint, Vector3.zero, uv, 1f, leaf, BushMeshBuilder.ThornPart);
                mesh.AddTriangle(first, apex, second);
            }
        }
    }
}
