using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Flora
{
    /// <summary>How finely a cactus is built for one distance.</summary>
    public readonly struct CactusDetail
    {
        /// <param name="sidesPerRib">2 and more keep the ribs in the outline; 0 builds a plain round column of <paramref name="plainSides"/>.</param>
        /// <param name="ringStep">Rings along the axis at most this far apart, metres.</param>
        /// <param name="maxTurnDegrees">A new ring wherever the axis has turned this much since the last one.</param>
        /// <param name="domeRings">Rings over the rounded top.</param>
        public CactusDetail(int sidesPerRib, int plainSides, float ringStep, float maxTurnDegrees, int domeRings)
        {
            SidesPerRib = sidesPerRib;
            PlainSides = plainSides;
            RingStep = ringStep;
            MaxTurnDegrees = maxTurnDegrees;
            DomeRings = domeRings;
        }

        public int SidesPerRib { get; }
        public int PlainSides { get; }
        public float RingStep { get; }
        public float MaxTurnDegrees { get; }
        public int DomeRings { get; }
        public bool Ribbed => SidesPerRib >= 2;
    }

    /// <summary>
    /// Builds cactus meshes from their stems, one part per variant and detail level: each stem a tube along its axis, its cross-section pleated into round
    /// ridges and grooves, its top a low dome. UV: x counts ribs around (the ridge at 0.5), y is metres along
    /// the stem; UV1 holds the plain tube's normal. Colour: r - 1 deep in a groove, g - old bark, b - the stem's random, a - 0 at the base, 1 at the top.
    /// </summary>
    public sealed class CactusMeshBuilder
    {
        // The groove depth follows |sin| raised to this power. Above 1 the ridges and grooves are both round: no sharp edge for the light to catch.
        private const float RibSharpness = 1.5f;
        private const float MinSine = 0.03f;
        private const int MeanSamples = 64;
        // The top dome is this many radii long, a little flatter than a half ball.
        private const float DomeLength = 0.8f;
        // An arm is this much thinner where it leaves its column, and swells to its full radius over this many metres.
        private const float NeckShare = 0.82f;
        private const float NeckLength = 0.35f;
        // Bark fills the grooves: they keep this share of their depth under it.
        private const float BarkGroove = 0.35f;
        private const float BarkEdgeRagged = 0.25f;
        private const float BarkEdgeWaves = 3f;
        private const float BarkEdgeSoftness = 0.15f;
        private const float SlopeStep = 0.01f;
        private const float FullTurn = 2f * Mathf.PI;
        private const float Half = 0.5f;
        private const float BothSides = 2f;
        // Salts and a scale that turn a stem's random and a groove's number into unrelated values.
        private const float TopSalt = 7.31f;
        private const float GrooveSalt = 12.9898f;
        private const float HashScale = 43758.55f;
        // Swelling: a slow wave of about 3 m and a quicker one of about 1 m, the slow one carrying most of it.
        private const float SwellMain = 0.7f;
        private const float SwellWave = 2.1f;
        private const float SwellRipple = 6.3f;

        private readonly List<Vector3> positions = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        // The normal of a plain round tube along the same axis: far away the ribs give way to it.
        private readonly List<Vector3> tubeNormals = new List<Vector3>();
        private readonly List<Vector4> tangents = new List<Vector4>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<Color> colors = new List<Color>();
        // One part (submesh) per cactus variant and detail level, as Flora's GPU renderer draws them.
        private readonly List<List<int>> parts = new List<List<int>>();
        private int ringsInStem;
        private float swell;
        private float ribTwist;
        private float ribUneven;
        private float domeLength = DomeLength;

        /// <summary>Average groove depth over a rib, 0..1: plain far columns are this much thinner and darker.</summary>
        public static float MeanGroove
        {
            get
            {
                var sum = 0f;
                for (var sample = 0; sample < MeanSamples; sample++)
                    sum += Mathf.Pow(Mathf.Sin((sample + Half) / MeanSamples * Mathf.PI), RibSharpness);
                return sum / MeanSamples;
            }
        }

        /// <summary>Starts the next part: the stems added after this go into it.</summary>
        public void NextPart() => parts.Add(new List<int>());

        public void AddStem(CactusStem stem, CactusShape shape, CactusDetail detail)
        {
            if (parts.Count == 0) NextPart();
            var ribs = shape.ribs;
            var ribDepth = shape.ribDepth;
            swell = shape.swell;
            ribTwist = shape.ribTwist * Mathf.Deg2Rad;
            ribUneven = shape.ribUneven;
            domeLength = DomeLength * (1f + shape.topVariation * (Fraction(stem.Random * TopSalt) * BothSides - 1f));
            var around = detail.Ribbed ? ribs * detail.SidesPerRib : detail.PlainSides;
            ringsInStem = 0;
            var meanGroove = MeanGroove;
            var normal = Vector3.Cross(stem.TangentAt(0), Vector3.forward);
            if (normal.sqrMagnitude < Mathf.Epsilon) normal = Vector3.Cross(stem.TangentAt(0), Vector3.right);
            normal = Quaternion.AngleAxis(stem.Random * 360f, stem.TangentAt(0)) * normal.normalized;
            var previousTangent = stem.TangentAt(0);
            var sinceRing = 0f;
            var turned = 0f;
            var domeStart = stem.Length - stem.Radius * domeLength;
            var last = stem.Axis.Count - 1;
            for (var point = 0; point < last; point++)
            {
                var tangent = stem.TangentAt(point);
                normal = Quaternion.FromToRotation(previousTangent, tangent) * normal;
                turned += Vector3.Angle(previousTangent, tangent);
                previousTangent = tangent;
                var along = stem.LengthAt(point);
                if (along > domeStart) break;
                if (point > 0 && sinceRing + Mathf.Epsilon < detail.RingStep && turned < detail.MaxTurnDegrees)
                {
                    sinceRing += stem.LengthAt(point + 1) - along;
                    continue;
                }

                AddRing(stem, stem.Axis[point], tangent, normal, along, ribs, ribDepth, around, detail.Ribbed, meanGroove);
                sinceRing = stem.LengthAt(point + 1) - along;
                turned = 0f;
            }

            AddDome(stem, previousTangent, normal, domeStart, ribs, ribDepth, around, detail, meanGroove);
        }

        private void AddDome(CactusStem stem, Vector3 tangent, Vector3 normal, float domeStart, int ribs, float ribDepth,
            int around, CactusDetail detail, float meanGroove)
        {
            var centre = PointAt(stem, domeStart);
            for (var ring = 0; ring <= detail.DomeRings; ring++)
            {
                var angle = (float)ring / (detail.DomeRings + 1) * Mathf.PI * Half;
                var along = domeStart + Mathf.Sin(angle) * stem.Radius * domeLength;
                AddRing(stem, centre + tangent * (along - domeStart), tangent, normal, along, ribs, ribDepth, around,
                    detail.Ribbed, meanGroove);
            }

            // The very top is one point on the axis, shared by the last ring's triangles.
            var top = positions.Count;
            var topAlong = stem.Length;
            for (var side = 0; side <= around; side++)
            {
                positions.Add(centre + tangent * (topAlong - domeStart));
                normals.Add(tangent);
                tubeNormals.Add(tangent);
                tangents.Add(new Vector4(normal.x, normal.y, normal.z, 1f));
                uvs.Add(new Vector2((float)side / around * ribs + Half, topAlong));
                colors.Add(new Color(0f, 0f, stem.Random, 1f));
            }

            Connect(top - (around + 1), top, around);
        }

        private void AddRing(CactusStem stem, Vector3 centre, Vector3 tangent, Vector3 normal, float along, int ribs,
            float ribDepth, int around, bool ribbed, float meanGroove)
        {
            var binormal = Vector3.Cross(tangent, normal);
            var radius = RadiusAt(stem, along);
            var slope = (RadiusAt(stem, along + SlopeStep) - RadiusAt(stem, along - SlopeStep)) / (SlopeStep + SlopeStep);
            var first = positions.Count;
            var height = centre.y;
            for (var side = 0; side <= around; side++)
            {
                var angle = (float)side / around * FullTurn;
                // The ribs turn slowly round the stem as it rises, and each groove has its own depth.
                var ribAngle = angle + ribTwist * along;
                var bark = BarkAt(stem, height, angle);
                var depth = ribDepth * Mathf.Lerp(1f, BarkGroove, bark) * GrooveDepthShare(ribAngle, ribs, stem.Random);
                float groove, grooveSlope;
                if (ribbed) Groove(ribAngle, ribs, out groove, out grooveSlope);
                else
                {
                    groove = meanGroove;
                    grooveSlope = 0f;
                }

                var profile = radius * (1f - depth * groove);
                var profileSlope = -radius * depth * grooveSlope;
                var cos = Mathf.Cos(angle);
                var sin = Mathf.Sin(angle);
                var outward = normal * cos + binormal * sin;
                var aroundDirection = (normal * (profileSlope * cos - profile * sin) + binormal * (profileSlope * sin + profile * cos)).normalized;
                var flatNormal = normal * (profileSlope * sin + profile * cos) + binormal * (profile * sin - profileSlope * cos);
                var surfaceNormal = (flatNormal.normalized - tangent * (slope * (1f - depth * groove))).normalized;
                var handedness = Vector3.Dot(Vector3.Cross(surfaceNormal, aroundDirection), tangent) >= 0f ? 1f : -1f;
                positions.Add(centre + outward * profile);
                normals.Add(surfaceNormal);
                tubeNormals.Add((outward - tangent * slope).normalized);
                tangents.Add(new Vector4(aroundDirection.x, aroundDirection.y, aroundDirection.z, handedness));
                uvs.Add(new Vector2(ribAngle / FullTurn * ribs + Half, along));
                colors.Add(new Color(groove, bark, stem.Random, along / stem.Length));
            }

            // A stem's first ring opens a new tube; every later ring is joined to the one before it.
            if (ringsInStem > 0) Connect(first - (around + 1), first, around);
            ringsInStem++;
        }

        private void Connect(int lower, int upper, int around)
        {
            var triangles = parts[parts.Count - 1];
            for (var side = 0; side < around; side++)
            {
                var corner = lower + side;
                triangles.Add(corner);
                triangles.Add(corner + 1);
                triangles.Add(upper + side);
                triangles.Add(corner + 1);
                triangles.Add(upper + side + 1);
                triangles.Add(upper + side);
            }
        }

        private static void Groove(float angle, int ribs, out float groove, out float slope)
        {
            var phase = angle * ribs * Half;
            var sine = Mathf.Sin(phase);
            var size = Mathf.Max(MinSine, Mathf.Abs(sine));
            groove = Mathf.Pow(size, RibSharpness);
            slope = RibSharpness * Mathf.Pow(size, RibSharpness - 1f) * Mathf.Cos(phase) * Mathf.Sign(sine) * ribs * Half;
        }

        /// <summary>Share of the set rib depth for the groove at this angle: each groove keeps its own all along.</summary>
        private float GrooveDepthShare(float ribAngle, int ribs, float random)
        {
            if (ribUneven <= 0f) return 1f;
            var groove = Mathf.Floor(ribAngle / FullTurn * ribs);
            return 1f + ribUneven * (Fraction(Mathf.Sin(groove * GrooveSalt + random * TopSalt) * HashScale) * BothSides - 1f);
        }

        private static float Fraction(float value) => value - Mathf.Floor(value);

        private float RadiusAt(CactusStem stem, float along)
        {
            // The stem swells and narrows slowly along its length, by two waves of its own.
            var radius = stem.Radius * (1f + swell * (SwellMain * Mathf.Sin(along * SwellWave + stem.Random * TopSalt)
                                                      + (1f - SwellMain) * Mathf.Sin(along * SwellRipple + stem.Random * GrooveSalt)));
            if (stem.NeckAt > 0f) radius *= Mathf.Lerp(NeckShare, 1f, Mathf.SmoothStep(0f, 1f, (along - stem.NeckAt) / NeckLength));
            var domeSpan = stem.Radius * domeLength;
            var intoDome = (along - (stem.Length - domeSpan)) / domeSpan;
            if (intoDome > 0f) radius *= Mathf.Sqrt(Mathf.Max(0f, 1f - intoDome * intoDome));
            return radius;
        }

        private static float BarkAt(CactusStem stem, float height, float angle)
        {
            if (stem.Bark <= 0f) return 0f;
            var edge = stem.Bark * (1f + BarkEdgeRagged * Mathf.Sin(angle * BarkEdgeWaves + stem.Random * FullTurn));
            return 1f - Mathf.SmoothStep(0f, 1f, (height - edge) / (stem.Bark * BarkEdgeSoftness) + Half);
        }

        private static Vector3 PointAt(CactusStem stem, float along)
        {
            for (var point = 1; point < stem.Axis.Count; point++)
            {
                if (stem.LengthAt(point) < along) continue;
                var span = stem.LengthAt(point) - stem.LengthAt(point - 1);
                var share = span > 0f ? (along - stem.LengthAt(point - 1)) / span : 0f;
                return Vector3.Lerp(stem.Axis[point - 1], stem.Axis[point], share);
            }

            return stem.Top;
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = positions.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetTangents(tangents);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, tubeNormals);
            mesh.SetColors(colors);
            mesh.subMeshCount = parts.Count;
            for (var part = 0; part < parts.Count; part++) mesh.SetTriangles(parts[part], part, false);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
