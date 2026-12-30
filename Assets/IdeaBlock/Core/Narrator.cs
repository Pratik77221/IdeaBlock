using System.Collections.Generic;
using System.Linq;

namespace IdeaBlock.Core
{
    /// <summary>Everything the game says about what just happened.</summary>
    public static class Narrator
    {
        public const string Gravity = "It got too tall and too wobbly. That one's on gravity, not on your plan.";
        public const string Opinion = "These are AI opinions, not facts.";

        static string Quote(string t) => "\u201c" + t + "\u201d";
        static string List(IReadOnlyList<string> n) => n.Count < 2 ? string.Concat(n) : string.Join(", ", n.Take(n.Count - 1)) + " and " + n[n.Count - 1];

        /// <summary>Says in words why a layer couldn't hold.</summary>
        public static string Blame(TowerState tower, int layer)
        {
            var left = tower.Row(layer).Where(b => b != null).ToList();
            string need = Quote(tower.Plan.Layers[layer].Need);
            if (left.Count == 0) return "Nothing was left holding up " + need + ".";
            if (left.Count > 1)
                return List(left.Select(b => Quote(b.Data.Label)).ToList()) + (left.All(b => b.Data.Strength < 3) ? " are too shaky to hold up " : " weren't enough to hold up ") + need + ".";
            var one = left[0];
            string why = one.Slot != 1 ? "it was off to one side" : one.Data.Strength < 2 ? "it's a pure guess" : one.Data.Strength < 3 ? "it's shaky" : "that's too much for one block";
            return "Only " + Quote(one.Data.Label) + " was left holding up " + need + ", and " + why + ".";
        }

        public static string Feel(TowerState tower, TowerBlock b)
        {
            if (tower.HasFallen) return "";
            if (tower.Pulled.Contains(b)) return "You already pulled this one out.";
            if (!tower.CanPull(b)) return "Blocks at the top can't be pulled yet.";
            return tower.IsTight(b) ? "It's stuck tight. This layer needs it." : "It's loose. This layer can spare it.";
        }

        public static string Explain(Assumption a) => Quote(a.Label) + " is " + TowerRules.Describe(a.Strength) + ". " + a.Why;

        public static string FallTitle(int pulled) => "It fell after " + pulled + (pulled == 1 ? " block" : " blocks");
    }
}
