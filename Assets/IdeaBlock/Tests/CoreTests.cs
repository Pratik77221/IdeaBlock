using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using IdeaBlock.Core;

namespace IdeaBlock.Tests
{
    public class CoreTests
    {
        // Unity runs tests from the project folder. IDEABLOCK_PROJECT lets them run outside Unity too.
        static readonly string Plans = Path.Combine(Environment.GetEnvironmentVariable("IDEABLOCK_PROJECT") ?? ".", "Assets/IdeaBlock/Resources/Plans");
        static string[] Files => Directory.GetFiles(Plans, "*.json").OrderBy(f => f).ToArray();
        static TowerPlan Load(int i) => PlanReader.ReadSaved(File.ReadAllText(Files[i]));

        [TestCase(5, 0, 0, false)] // one side alone tips over, however strong
        [TestCase(0, 5, 0, true)]  // a well supported middle block can carry a layer
        [TestCase(0, 4, 0, false)]
        [TestCase(3, 0, 2, true)]  // both sides, adding up to 5
        [TestCase(2, 0, 2, false)]
        [TestCase(0, 0, 0, false)]
        public void ALayerHoldsWhenItIsBalancedAndStrongEnough(int l, int m, int r, bool holds) =>
            Assert.AreEqual(holds, TowerRules.Holds(new[] { l, m, r }));

        [Test]
        public void TheStrongestBlockGoesInTheMiddle()
        {
            foreach (int i in new[] { 0, 1, 2 })
                foreach (var layer in Load(i).Layers)
                    Assert.AreEqual(layer.Blocks.Max(b => b.Strength), layer.Blocks[1].Strength);
        }

        [Test]
        public void ReadyMadePlansAreCompleteAndStandAtTheStart()
        {
            Assert.AreEqual(3, Files.Length);
            for (int i = 0; i < 3; i++)
            {
                var tower = new TowerState(Load(i));
                Assert.AreEqual(30, tower.Blocks.Count);
                for (int l = 0; l < TowerRules.Layers; l++) Assert.IsTrue(tower.LayerHolds(l), tower.Plan.Layers[l].Need);
                Assert.IsTrue(tower.Blocks.All(b => b.Data.Claim != "" && b.Data.Why != "" && b.Data.IfWrong != "" && b.Data.Test != ""));
            }
        }

        [Test]
        public void SavedPlansReadBackTheSame()
        {
            string once = PlanReader.Write(Load(0));
            Assert.AreEqual(once, PlanReader.Write(PlanReader.ReadSaved(once)));
        }

        [Test]
        public void AReplyIsReadWhileItIsStillArriving()
        {
            var plan = Load(1);
            string reply = "Here you go:\n" + string.Join("\n", plan.Layers.Select(l =>
                Newtonsoft.Json.JsonConvert.SerializeObject(new { need = l.Need, blocks = l.Blocks.Select(b => new { label = b.Label, strength = b.Strength, claim = b.Claim, why = b.Why }) })));
            int before = 0;
            for (int cut = 0; cut <= reply.Length; cut += 97)
            {
                int now = PlanReader.ReadLayers(reply.Substring(0, cut)).Count;
                Assert.GreaterOrEqual(now, before);
                before = now;
            }
            Assert.AreEqual(10, PlanReader.ReadLayers(reply).Count);
            Assert.IsNull(PlanReader.ReadPlan("p", reply.Substring(0, reply.Length / 2)));
        }

        [Test]
        public void BadLayersAreSkipped()
        {
            Assert.AreEqual(0, PlanReader.ReadLayers("{\"need\":\"x\",\"blocks\":[{\"label\":\"a\",\"strength\":9}]} {oops} {").Count);
            Assert.AreEqual(0, PlanReader.ReadLayers("{\"need\":\"x\",\"blocks\":\"no\"} {\"layers\":[1,null]}").Count);
            Assert.IsNull(PlanReader.ReadSaved("not json"));
        }

        [Test]
        public void OnlyBlocksBelowTheLastFullLayerCanBePulled()
        {
            var t = new TowerState(Load(0));
            Assert.IsFalse(t.CanPull(t.Row(9)[0]));
            Assert.IsTrue(t.CanPull(t.Row(8)[0]));
            var b = t.Blocks.First(x => t.CanPull(x) && !t.IsTight(x));
            Assert.IsTrue(t.Pull(b));
            var at = t.NextPlace();
            Assert.AreEqual(10, at.Layer);
            Assert.AreEqual(1, at.Slot);
            t.PlaceOnTop(b, at);
            Assert.IsFalse(t.CanPull(b), "a block is only pulled once");
            Assert.IsFalse(t.CanPull(t.Row(9)[0]), "the layer under an unfinished one stays put");
        }

        [Test]
        public void PullingATightBlockBringsTheTowerDownAndSaysWhy()
        {
            var t = new TowerState(Load(0));
            var row = t.Row(2); // Food gets to the room: 1, 2, 2
            var tight = row.First(b => t.IsTight(b));
            Assert.IsFalse(t.Pull(tight));
            StringAssert.Contains("Food gets to the room", t.Cause);
            t.Collapse();
            Assert.IsTrue(t.HasFallen);
            Assert.IsFalse(t.Blocks.Any(t.CanPull));
            t.Rebuild();
            Assert.IsFalse(t.HasFallen);
            Assert.AreEqual("", t.Cause);
            Assert.AreEqual(0, t.Pulled.Count);
        }

        [Test]
        public void CarefulPlayersAlwaysRunOutOfLooseBlocks()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var random = new Random(seed);
                var t = new TowerState(Load(seed % 3));
                while (true)
                {
                    var loose = t.Blocks.Where(b => t.CanPull(b) && !t.IsTight(b)).ToList();
                    if (loose.Count == 0) break;
                    var b = loose[random.Next(loose.Count)];
                    Assert.IsTrue(t.Pull(b));
                    t.PlaceOnTop(b, t.NextPlace());
                    for (int l = 0; l < TowerRules.Layers; l++) Assert.IsTrue(t.LayerHolds(l));
                    Assert.AreEqual(30, t.Blocks.Count(x => x.Status == BlockStatus.InTower));
                }
                Assert.GreaterOrEqual(t.Pulled.Count, 5);
            }
        }

        [Test]
        public void TheVerdictNamesTheWeakestAndStrongestLayers()
        {
            for (int i = 0; i < 3; i++)
            {
                var plan = Load(i);
                var v = Verdict.Of(plan);
                int Sum(int l) => plan.Layers[l].Blocks.Sum(b => b.Strength);
                Assert.AreNotEqual(v.WeakLayer, v.StrongLayer);
                Assert.AreEqual(Enumerable.Range(0, 10).Min(Sum), Sum(v.WeakLayer));
                Assert.AreEqual(Enumerable.Range(0, 10).Max(Sum), Sum(v.StrongLayer));
            }
        }
    }
}
