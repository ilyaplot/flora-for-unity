using System.Collections.Generic;
using UnityEngine;

namespace Flora
{
    /// <summary>
    /// Grows the stems of one cactus from its shape: the columns rise from the ground, leaning ones turn up along an
    /// arc; arms leave the first column sideways, rising a little, go out and turn up. Lower cacti are thinner and
    /// have fewer arms; only grown ones have them at all.
    /// </summary>
    public static class CactusGrowth
    {
        // Axis points this far apart follow the tightest arm bend smoothly.
        private const float AxisStep = 0.05f;
        // Columns start this deep below the foot, so a slope leaves no gap under them.
        private const float GroundSink = 0.3f;
        private const float YoungRadiusShare = 0.75f;
        private const float MinLeanShare = 0.4f;
        private const float ArmAngleJitter = 0.35f;
        // An arm's own arm leaves it 30-60 % of the way up its upright part, turned up to 100° to a side, thinner and
        // shorter.
        private const float BranchLowest = 0.3f;
        private const float BranchHighest = 0.6f;
        private const float BranchTurn = 1.75f;
        private const float BranchThickness = 0.8f;
        private const float BranchReach = 0.6f;
        private const float BranchTopLowest = 0.6f;
        // A crooked axis wanders through half to one and a half waves along its length, settling in over its first 30 %.
        private const float CrookWavesLowest = 0.5f;
        private const float CrookWavesHighest = 1.5f;
        private const float CrookSettle = 0.3f;
        private const float Half = 0.5f;
        // An arm needs room above where it leaves the column to turn up and end in a dome.
        private const float ArmRoomInRadii = 3f;
        private const float StepsSafety = 4f;
        private const float FullTurn = 2f * Mathf.PI;

        /// <param name="height">This cactus's height, metres; a full-grown one is <see cref="CactusShape.height"/>.</param>
        public static List<CactusStem> Grow(CactusShape shape, float height, uint seed)
        {
            shape.Validate();
            var random = new FloraRandom(seed);
            var grown = Mathf.Clamp01(height / shape.height);
            var radius = shape.radius * Mathf.Lerp(YoungRadiusShare, 1f, grown) * Thicker(shape, ref random);
            var bark = shape.bark * height * Mathf.InverseLerp(shape.armsFromHeight, shape.height, height);
            var stems = new List<CactusStem>();
            AddColumns(stems, shape, height, radius, bark, ref random);
            AddArms(stems, shape, height, radius, ref random);
            return stems;
        }

        private static void AddColumns(List<CactusStem> stems, CactusShape shape, float height, float radius, float bark,
            ref FloraRandom random)
        {
            var spread = shape.columnSpread * Mathf.Clamp01(height / shape.height);
            var firstAngle = random.Value() * FullTurn;
            for (var column = 0; column < shape.columns; column++)
            {
                var single = shape.columns == 1;
                var angle = firstAngle + (column + random.Value() * ArmAngleJitter) * FullTurn / shape.columns;
                var out2D = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var foot = single ? Vector3.zero : out2D * (spread * Mathf.Sqrt(random.Value()));
                // A lone column leans anywhere from upright to the full lean; a cluster's columns all lean out.
                var lean = shape.columnLean * random.Range(single ? 0f : MinLeanShare, 1f) * Mathf.Deg2Rad;
                var direction = Vector3.up * Mathf.Cos(lean) + out2D * Mathf.Sin(lean);
                var top = column == 0 ? height : height * random.Range(shape.shortestColumn, 1f);
                var axis = Crook(Walk(foot + Vector3.down * GroundSink, direction, 0f, shape.columnBend, top), shape, ref random);
                var columnRadius = single ? radius : radius * Thicker(shape, ref random);
                stems.Add(new CactusStem(axis, columnRadius, random.Value(), 0f, bark));
            }
        }

        private static void AddArms(List<CactusStem> stems, CactusShape shape, float height, float radius, ref FloraRandom random)
        {
            if (shape.arms == 0 || height < shape.armsFromHeight) return;
            var grown = Mathf.InverseLerp(shape.armsFromHeight, shape.height, height);
            var count = Mathf.RoundToInt(random.Range(shape.fewestArms, Mathf.Lerp(shape.fewestArms, shape.arms, grown)));
            var column = stems[0];
            var firstAngle = random.Value() * FullTurn;
            for (var arm = 0; arm < count; arm++)
            {
                var angle = firstAngle + (arm + random.Range(-ArmAngleJitter, ArmAngleJitter)) * FullTurn / count;
                var from = height * random.Range(shape.armLowest, shape.armHighest);
                var top = height * random.Range(shape.armTopLowest, shape.armTopHighest);
                // Arms differ in thickness too, but never outgrow the set share of the column.
                var armRadius = radius * shape.armThickness * random.Range(1f - shape.armVariety * Half, 1f);
                var stem = GrowArm(stems, shape, column, radius, armRadius, angle, from, top, 1f, ref random);
                if (random.Value() >= shape.armBranching * grown) continue;

                // An old arm grows one of its own from its upright part, out to another side.
                var upright = from + shape.armBend + armRadius * ArmRoomInRadii;
                var branchFrom = Mathf.Lerp(upright, stem.Top.y, random.Range(BranchLowest, BranchHighest));
                var branchAngle = angle + random.Range(-1f, 1f) * BranchTurn;
                GrowArm(stems, shape, stem, armRadius, armRadius * BranchThickness, branchAngle, branchFrom,
                    Mathf.Lerp(branchFrom, stem.Top.y, random.Range(BranchTopLowest, 1f)), BranchReach, ref random);
            }
        }

        private static CactusStem GrowArm(List<CactusStem> stems, CactusShape shape, CactusStem parent, float parentRadius,
            float armRadius, float angle, float from, float top, float reachShare, ref FloraRandom random)
        {
            var out2D = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            var start = AxisAtHeight(parent, from);
            var bend = shape.armBend * Varied(shape, ref random);
            var reach = shape.armReach * reachShare * Varied(shape, ref random);
            var rise = shape.armRise * Varied(shape, ref random) * Mathf.Deg2Rad;
            top = Mathf.Max(top, start.y + bend + armRadius * ArmRoomInRadii);
            var direction = out2D * Mathf.Cos(rise) + Vector3.up * Mathf.Sin(rise);
            var axis = Crook(Walk(start, direction, Mathf.Max(0f, reach - bend), bend, top), shape, ref random);
            var stem = new CactusStem(axis, armRadius, random.Value(), parentRadius, 0f);
            stems.Add(stem);
            return stem;
        }

        /// <summary>A random share round 1 that makes one arm unlike the others.</summary>
        private static float Varied(CactusShape shape, ref FloraRandom random) =>
            random.Range(1f - shape.armVariety, 1f + shape.armVariety);

        /// <summary>
        /// Bends an axis gently sideways along its length, so no stem is a ruled line. Its start stays put: an arm
        /// stays on its column, a column on its foot.
        /// </summary>
        private static List<Vector3> Crook(List<Vector3> axis, CactusShape shape, ref FloraRandom random)
        {
            if (shape.crooked <= 0f || axis.Count < 2) return axis;
            var length = 0f;
            for (var point = 1; point < axis.Count; point++) length += Vector3.Distance(axis[point - 1], axis[point]);
            var amplitude = shape.crooked * length;
            var waveX = FullTurn / length * random.Range(CrookWavesLowest, CrookWavesHighest);
            var waveZ = FullTurn / length * random.Range(CrookWavesLowest, CrookWavesHighest);
            var phaseX = random.Value() * FullTurn;
            var phaseZ = random.Value() * FullTurn;
            var crooked = new List<Vector3>(axis.Count) { axis[0] };
            var along = 0f;
            for (var point = 1; point < axis.Count; point++)
            {
                along += Vector3.Distance(axis[point - 1], axis[point]);
                var settled = Mathf.SmoothStep(0f, 1f, along / (length * CrookSettle));
                var offsetX = Mathf.Sin(along * waveX + phaseX) - Mathf.Sin(phaseX);
                var offsetZ = Mathf.Sin(along * waveZ + phaseZ) - Mathf.Sin(phaseZ);
                crooked.Add(axis[point] + new Vector3(offsetX, 0f, offsetZ) * (amplitude * settled * Half));
            }

            return crooked;
        }

        private static float Thicker(CactusShape shape, ref FloraRandom random) =>
            random.Range(1f - shape.thicknessVariation, 1f + shape.thicknessVariation);

        /// <summary>The first point of the stem's axis at or above <paramref name="height"/>: arms grow from a leaning column too.</summary>
        private static Vector3 AxisAtHeight(CactusStem stem, float height)
        {
            foreach (var point in stem.Axis)
                if (point.y >= height) return point;
            return stem.Top;
        }

        /// <summary>
        /// Axis that goes along <paramref name="direction"/> until it is <paramref name="turnAfter"/> metres out
        /// sideways, then turns up along an arc of <paramref name="bend"/> metres and rises to <paramref name="top"/>.
        /// </summary>
        public static List<Vector3> Walk(Vector3 start, Vector3 direction, float turnAfter, float bend, float top)
        {
            var axis = new List<Vector3> { start };
            var position = start;
            var heading = direction.normalized;
            var turnPerStep = AxisStep / bend;
            var maxSteps = Mathf.CeilToInt((Mathf.Abs(top - start.y) + turnAfter + bend) * StepsSafety / AxisStep) + 1;
            for (var step = 0; step < maxSteps && position.y < top; step++)
            {
                var sideways = new Vector2(position.x - start.x, position.z - start.z).magnitude;
                if (sideways >= turnAfter) heading = Vector3.RotateTowards(heading, Vector3.up, turnPerStep, 0f);
                position += heading * AxisStep;
                axis.Add(position);
            }

            return axis;
        }
    }
}
