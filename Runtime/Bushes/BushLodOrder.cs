using System;

namespace Flora
{
    /// <summary>
    /// The order far tufts drop leaves in (FloraLod.hlsl keeps the first ones). Leaves are laid out from the upright
    /// middle to the spread rim, and this order takes every other one of them, then every fourth, and so on, so the first
    /// leaves alone already cover the whole tuft instead of only its middle.
    /// </summary>
    internal static class BushLodOrder
    {
        private const int IndexBits = 32;

        /// <summary>Each leaf's place in the order, by its place in the layout.</summary>
        public static int[] Ranks(int count)
        {
            var order = new int[count];
            for (var index = 0; index < count; index++) order[index] = index;
            Array.Sort(order, (first, second) => Reversed(first).CompareTo(Reversed(second)));
            var ranks = new int[count];
            for (var rank = 0; rank < count; rank++) ranks[order[rank]] = rank;
            return ranks;
        }

        private static uint Reversed(int index)
        {
            var bits = (uint)index;
            var reversed = 0u;
            for (var bit = 0; bit < IndexBits; bit++)
            {
                reversed = (reversed << 1) | (bits & 1u);
                bits >>= 1;
            }

            return reversed;
        }
    }
}
