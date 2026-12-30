using System.Linq;

namespace IdeaBlock.Core
{
    /// <summary>The weakest and strongest thing a plan needs, and the block that says most about each.</summary>
    public sealed class Verdict
    {
        public int WeakLayer { get; private set; }
        public int StrongLayer { get; private set; }
        public Assumption WeakBlock { get; private set; }
        public Assumption StrongBlock { get; private set; }

        public static Verdict Of(TowerPlan plan)
        {
            var sums = plan.Layers.Select(l => l.Blocks.Sum(b => b.Strength)).ToArray();
            int weak = 0;
            for (int i = 1; i < sums.Length; i++) if (sums[i] < sums[weak]) weak = i;
            int strong = weak == 0 ? 1 : 0;
            for (int i = 0; i < sums.Length; i++) if (i != weak && sums[i] > sums[strong]) strong = i;

            return new Verdict
            {
                WeakLayer = weak,
                StrongLayer = strong,
                WeakBlock = plan.Layers[weak].Blocks.Aggregate((p, q) => q.Strength < p.Strength ? q : p),
                StrongBlock = plan.Layers[strong].Blocks.Aggregate((p, q) => q.Strength > p.Strength ? q : p),
            };
        }
    }
}
