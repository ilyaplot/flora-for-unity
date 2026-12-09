using System;
using UnityEngine;

namespace Flora
{
    /// <summary>
    /// How one kind of columnar cactus is built: ribbed columns rising from the ground and arms that leave a column
    /// sideways and turn up: one tall column with arms, or a cluster of columns from the ground without arms, or
    /// anything between. Lengths are metres on a full-grown cactus; each cactus on the ground is its own height.
    /// </summary>
    [Serializable]
    public sealed class CactusShape
    {
        private const float MinLength = 0.01f;

        [Tooltip("Height of the tallest column of a full-grown cactus, metres.")]
        [Min(0.2f)] public float height = 6f;
        [Tooltip("Radius of a column at its ridges, metres.")]
        [Min(0.02f)] public float radius = 0.28f;
        [Tooltip("Ribs along a column.")]
        [Range(3, 40)] public int ribs = 18;
        [Tooltip("How deep the grooves between the ribs are, share of the radius.")]
        [Range(0f, 0.5f)] public float ribDepth = 0.12f;

        [Header("Columns from the ground")]
        [Range(1, 24)] public int columns = 1;
        [Tooltip("Columns start inside a circle of this radius, metres.")]
        [Min(0f)] public float columnSpread;
        [Tooltip("At the ground the columns lean out by up to this angle, degrees, then turn up.")]
        [Range(0f, 80f)] public float columnLean;
        [Tooltip("Stems differ in thickness by up to this share either way.")]
        [Range(0f, 0.5f)] public float thicknessVariation = 0.15f;
        [Tooltip("A leaning column turns up along an arc of this radius, metres.")]
        [Min(0.1f)] public float columnBend = 1.5f;
        [Tooltip("The shortest column's height, share of the tallest.")]
        [Range(0.1f, 1f)] public float shortestColumn = 1f;

        [Header("Arms")]
        [Tooltip("Arms of a full-grown cactus at most.")]
        [Range(0, 8)] public int arms;
        [Tooltip("Arms of a cactus that has just grown them; older ones have more, up to the most.")]
        [Range(0, 8)] public int fewestArms;
        [Tooltip("A cactus lower than this, metres, has no arms yet.")]
        [Min(0f)] public float armsFromHeight = 3.5f;
        [Tooltip("Arms leave the column between these shares of the cactus height.")]
        [Range(0f, 1f)] public float armLowest = 0.35f;
        [Range(0f, 1f)] public float armHighest = 0.6f;
        [Tooltip("Arms rise at this angle above level where they leave the column, degrees.")]
        [Range(0f, 80f)] public float armRise = 15f;
        [Tooltip("How far out an arm goes before it has turned up, metres from the column's axis.")]
        [Min(0f)] public float armReach = 0.75f;
        [Tooltip("An arm turns up along an arc of this radius, metres.")]
        [Min(0.05f)] public float armBend = 0.35f;
        [Tooltip("Arm radius, share of the column radius.")]
        [Range(0.2f, 1f)] public float armThickness = 0.75f;
        [Tooltip("Arm tops reach between these shares of the cactus height.")]
        [Range(0f, 1.2f)] public float armTopLowest = 0.55f;
        [Range(0f, 1.2f)] public float armTopHighest = 0.85f;
        [Tooltip("Each arm's reach, bend, rise and thickness differ from the others' by up to this share.")]
        [Range(0f, 0.8f)] public float armVariety;
        [Tooltip("Chance an arm grows an arm of its own on a full-grown cactus.")]
        [Range(0f, 1f)] public float armBranching;

        [Header("Irregularity")]
        [Tooltip("Each stem's axis wanders sideways by up to this share of its length.")]
        [Range(0f, 0.15f)] public float crooked;
        [Tooltip("A stem swells and narrows along its length by up to this share of its radius.")]
        [Range(0f, 0.3f)] public float swell;
        [Tooltip("Ribs turn round the stem by this many degrees per metre.")]
        [Range(0f, 30f)] public float ribTwist;
        [Tooltip("Grooves differ in depth by up to this share.")]
        [Range(0f, 0.8f)] public float ribUneven;
        [Tooltip("Stem tops differ in roundness by up to this share.")]
        [Range(0f, 0.6f)] public float topVariation;

        [Header("Age")]
        [Tooltip("Old woody bark at the base of a full-grown cactus, share of its height; less on younger ones.")]
        [Range(0f, 0.5f)] public float bark = 0.08f;

        /// <summary>Farthest any part reaches from the cactus's foot sideways, metres, on a full-grown cactus.</summary>
        public float BoundingRadius => Mathf.Max(columnSpread + height * Mathf.Sin(columnLean * Mathf.Deg2Rad),
                                           arms > 0 ? armReach * (1f + armVariety) * (armBranching > 0f ? 2f : 1f) : 0f)
                                       + radius + height * crooked;

        public void Validate()
        {
            if (height < MinLength) throw new InvalidOperationException($"Cactus height {height} m is too small.");
            if (radius < MinLength) throw new InvalidOperationException($"Cactus radius {radius} m is too small.");
            if (ribs < 3) throw new InvalidOperationException($"A cactus needs at least three ribs, not {ribs}.");
            if (columns < 1) throw new InvalidOperationException($"A cactus needs a column, not {columns}.");
            if (armLowest > armHighest) throw new InvalidOperationException("The lowest arm is set above the highest.");
            if (armTopLowest > armTopHighest) throw new InvalidOperationException("The lowest arm top is set above the highest.");
            if (fewestArms > arms) throw new InvalidOperationException("The fewest arms are set above the most.");
            if (shortestColumn > 1f) throw new InvalidOperationException("The shortest column is set above the tallest.");
        }
    }
}
