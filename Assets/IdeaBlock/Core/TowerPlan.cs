using System.Collections.Generic;

namespace IdeaBlock.Core
{
    /// <summary>One wooden block: a single assumption the plan rests on.</summary>
    public sealed class Assumption
    {
        public string Label = "";
        /// <summary>1 pure guess, 2 shaky, 3 fair, 4 solid, 5 well supported.</summary>
        public int Strength;
        public string Claim = "";
        public string Why = "";
        public string IfWrong = "";
        public string Test = "";
    }

    /// <summary>One layer of the tower: something the plan needs, and the three assumptions holding it up.</summary>
    public sealed class Layer
    {
        public string Need = "";
        /// <summary>Always three, in the order left, middle, right.</summary>
        public Assumption[] Blocks = new Assumption[3];
    }

    /// <summary>A whole plan turned into a tower, from the bottom layer up.</summary>
    public sealed class TowerPlan
    {
        public string Plan = "";
        public List<Layer> Layers = new List<Layer>();
        public bool IsComplete => Layers.Count == TowerRules.Layers;
    }
}
