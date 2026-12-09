using System;

namespace Flora
{
    /// <summary>
    /// A small random sequence that gives the same numbers for the same seed on every machine and Unity version,
    /// unlike UnityEngine.Random, which is shared by the whole game. Xorshift32.
    /// </summary>
    public struct FloraRandom
    {
        private const uint FallbackSeed = 0x9E3779B9u;
        private const int ShiftLeftFirst = 13;
        private const int ShiftRight = 17;
        private const int ShiftLeftSecond = 5;
        private const int MantissaBits = 24;
        private const float ToUnit = 1f / (1 << MantissaBits);
        private const int DropBits = 32 - MantissaBits;

        private uint state;

        public FloraRandom(uint seed) => state = seed == 0 ? FallbackSeed : seed;

        public uint NextUInt()
        {
            state ^= state << ShiftLeftFirst;
            state ^= state >> ShiftRight;
            state ^= state << ShiftLeftSecond;
            return state;
        }

        /// <summary>A number from 0 up to, not including, 1.</summary>
        public float Value() => (NextUInt() >> DropBits) * ToUnit;

        public float Range(float from, float to) => from + (to - from) * Value();

        /// <summary>A whole number from 0 up to, not including, <paramref name="count"/>.</summary>
        public int Index(int count)
        {
            if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count), count, "Nothing to pick from.");
            return (int)(NextUInt() % (uint)count);
        }
    }
}
