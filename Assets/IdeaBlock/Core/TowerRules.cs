using System.Linq;

namespace IdeaBlock.Core
{
    /// <summary>
    /// What the tower means. A plan needs ten things, one per layer, and three blocks hold up each of them.
    /// What is left in a layer has to be in the right place (the middle, or both sides) and has to add up
    /// to enough: a pure guess counts 1, something well supported counts 5.
    /// </summary>
    public static class TowerRules
    {
        public const int Layers = 10;
        public const int BlocksPerLayer = 3;
        public const int StrengthToHold = 5;

        static readonly string[] Words = { "", "a pure guess", "shaky", "fair", "solid", "well supported" };
        public static string Describe(int strength) => Words[strength];

        /// <summary>A row is the strength of the left, middle and right block, with 0 for a gap.</summary>
        public static bool Holds(int[] row) => (row[1] > 0 || (row[0] > 0 && row[2] > 0)) && row.Sum() >= StrengthToHold;

        /// <summary>True when the layer cannot spare the block in this slot.</summary>
        public static bool IsTight(int[] row, int slot)
        {
            var without = (int[])row.Clone();
            without[slot] = 0;
            return !Holds(without);
        }

        /// <summary>
        /// Which slot breaks when a layer cannot hold: the middle one, or the weaker of two sides.
        /// -1 when one side is all there is, because that tips over by itself.
        /// </summary>
        public static int SlotThatBreaks(int[] row)
        {
            if (row[1] > 0) return 1;
            if (row[0] > 0 && row[2] > 0) return row[0] <= row[2] ? 0 : 2;
            return -1;
        }

        /// <summary>The strongest of the three goes in the middle, where it can carry a layer alone.</summary>
        public static Assumption[] Arrange(Assumption[] three)
        {
            int m = 1;
            for (int i = 0; i < 3; i++) if (three[i].Strength > three[m].Strength) m = i;
            var sides = three.Where((_, i) => i != m).ToArray();
            return new[] { sides[0], three[m], sides[1] };
        }
    }
}
