using System;
using System.Collections.Generic;
using System.Linq;

namespace IdeaBlock.Core
{
    public enum BlockStatus { InTower, InHand, Down, Broken }

    /// <summary>Where one block is right now, as far as the rules care. Its physics body lives elsewhere.</summary>
    public sealed class TowerBlock
    {
        public int Id;
        public int HomeLayer, HomeSlot;
        public int Layer, Slot;
        public BlockStatus Status;
        public Assumption Data;
        public string Need;
    }

    public readonly struct Place
    {
        public readonly int Layer, Slot;
        public Place(int layer, int slot) { Layer = layer; Slot = slot; }
    }

    /// <summary>One game: which blocks are where, which can be pulled, and whether the tower still stands.</summary>
    public sealed class TowerState
    {
        public TowerPlan Plan { get; }
        public IReadOnlyList<TowerBlock> Blocks => blocks;
        /// <summary>Blocks the player has pulled, in order.</summary>
        public IReadOnlyList<TowerBlock> Pulled => pulled;
        public bool HasFallen { get; private set; }
        /// <summary>In words, why the tower fell.</summary>
        public string Cause { get; private set; } = "";

        readonly List<TowerBlock> blocks = new List<TowerBlock>();
        readonly List<TowerBlock> pulled = new List<TowerBlock>();

        public TowerState(TowerPlan plan)
        {
            if (!plan.IsComplete) throw new ArgumentException("A tower needs " + TowerRules.Layers + " layers.");
            Plan = plan;
            for (int l = 0; l < TowerRules.Layers; l++)
                for (int s = 0; s < TowerRules.BlocksPerLayer; s++)
                    blocks.Add(new TowerBlock { Id = blocks.Count, HomeLayer = l, HomeSlot = s, Data = plan.Layers[l].Blocks[s], Need = plan.Layers[l].Need });
            Rebuild();
        }

        public void Rebuild()
        {
            foreach (var b in blocks) { b.Layer = b.HomeLayer; b.Slot = b.HomeSlot; b.Status = BlockStatus.InTower; }
            pulled.Clear();
            HasFallen = false;
            Cause = "";
        }

        public int Top => blocks.Where(b => b.Status == BlockStatus.InTower).Select(b => b.Layer).DefaultIfEmpty(-1).Max();

        public TowerBlock[] Row(int layer)
        {
            var row = new TowerBlock[TowerRules.BlocksPerLayer];
            foreach (var b in blocks) if (b.Status == BlockStatus.InTower && b.Layer == layer) row[b.Slot] = b;
            return row;
        }

        public int[] Strengths(int layer) => Row(layer).Select(b => b == null ? 0 : b.Data.Strength).ToArray();

        /// <summary>Layers the player builds on top carry no meaning, so only the ten plan layers can fail.</summary>
        public bool LayerHolds(int layer) => layer >= TowerRules.Layers || TowerRules.Holds(Strengths(layer));

        /// <summary>A block can be pulled once, and only from below the last finished layer.</summary>
        public bool CanPull(TowerBlock b)
        {
            if (HasFallen || b.Status != BlockStatus.InTower || pulled.Contains(b)) return false;
            int top = Top;
            return b.Layer < (Row(top).All(x => x != null) ? top : top - 1);
        }

        /// <summary>True when the layer needs this block, so pulling it brings the tower down.</summary>
        public bool IsTight(TowerBlock b) =>
            b.Status == BlockStatus.InTower && b.Layer < TowerRules.Layers && TowerRules.IsTight(Strengths(b.Layer), b.Slot);

        /// <summary>Takes a block out. Returns false when its layer can no longer hold, and records why.</summary>
        public bool Pull(TowerBlock b)
        {
            if (!CanPull(b)) throw new InvalidOperationException("Block " + b.Id + " can't be pulled now.");
            b.Status = BlockStatus.InHand;
            pulled.Add(b);
            if (LayerHolds(b.Layer)) return true;
            Cause = Narrator.Blame(this, b.Layer);
            return false;
        }

        /// <summary>Where a pulled block goes: the middle of the top layer first, then its sides.</summary>
        public Place NextPlace()
        {
            int top = Top;
            var row = Row(top);
            if (row.All(b => b != null)) return new Place(top + 1, 1);
            foreach (int slot in new[] { 1, 0, 2 }) if (row[slot] == null) return new Place(top, slot);
            throw new InvalidOperationException();
        }

        public void PlaceOnTop(TowerBlock b, Place at)
        {
            b.Layer = at.Layer; b.Slot = at.Slot; b.Status = BlockStatus.InTower;
        }

        /// <summary>A block that slipped off by itself. Returns false when that leaves its layer unable to hold.</summary>
        public bool Slip(TowerBlock b)
        {
            int layer = b.Layer;
            b.Status = BlockStatus.Down;
            if (LayerHolds(layer) || Top <= layer) return true;
            if (Cause == "") Cause = Narrator.Blame(this, layer);
            return false;
        }

        /// <summary>The block that gives way in a failed layer, or null if the layer simply tips over.</summary>
        public TowerBlock BreakLayer(int layer)
        {
            int slot = TowerRules.SlotThatBreaks(Strengths(layer));
            if (slot < 0) return null;
            var b = Row(layer)[slot];
            b.Status = BlockStatus.Broken;
            return b;
        }

        public void Collapse()
        {
            if (HasFallen) return;
            HasFallen = true;
            if (Cause == "") Cause = Narrator.Gravity;
            foreach (var b in blocks) if (b.Status != BlockStatus.Broken) b.Status = BlockStatus.Down;
        }
    }
}
