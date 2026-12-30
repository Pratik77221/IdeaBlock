using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using IdeaBlock.Core;

namespace IdeaBlock.Game
{
    /// <summary>
    /// Runs the game: choose or type a plan, watch it become a tower, pull blocks out until it falls, then read the
    /// plan's weakest and strongest points. The scene holds only this; everything else is made when it starts.
    /// </summary>
    public sealed class GameDirector : MonoBehaviour
    {
        enum Screen { Home, Building, Playing, Results }

        sealed class Drag
        {
            public BlockBody Block;
            public Vector3 From;
            public float Distance, Start;
            public bool Pulling;
        }

        static readonly string[] Hints =
        {
            "Point at a block and press to read it.",
            "Now hold a block and pull it out of the tower.",
            "Walk round the tower with the turn buttons or a thumbstick.",
            "",
        };

        Transform seat; // turns around the tower, carrying the player and the panels
        PointerRig rig;
        TowerPhysics physics;
        BlockFactory factory;
        SoundKit sound;
        Panel main, side;
        PlanTyper typer;

        Screen screen;
        TowerPlan plan;
        TowerState tower;
        BlockBody open;
        readonly Dictionary<Pointer, Drag> drags = new Dictionary<Pointer, Drag>();
        int run; // goes up whenever what is happening is called off, so older coroutines know to stop
        int hint;
        bool busy;
        int waiting = -1; // while Claude thinks, blocks from this one on circle the table
        string news = "", note = "";
        float newsUntil;
        int shaking = -1;
        float shakingUntil;

        void Start()
        {
            Room.Build(transform);
            seat = new GameObject("Seat").transform;
            rig = new GameObject("Player").AddComponent<PointerRig>();
            rig.transform.SetParent(seat, false);
            physics = new GameObject("Tower").AddComponent<TowerPhysics>();
            sound = new GameObject("Sound").AddComponent<SoundKit>();
            factory = new BlockFactory();
            typer = gameObject.AddComponent<PlanTyper>();
            typer.Entered = () => { if (screen == Screen.Home) BuildTyped(); };

            main = Panel.Make("Main Panel", seat, 640, 920);
            main.Face(new Vector3(.52f, 1.1f, 0), PointerRig.Eye);
            side = Panel.Make("Side Panel", seat, 380, 560);
            side.Face(new Vector3(-.5f, 1.1f, 0), PointerRig.Eye);
            GoHome("");
        }

        void Update()
        {
            rig.Refresh();
            if (rig.TurnPushed != 0) Turn(rig.TurnPushed * 45);
            if (rig.MouseTurn != 0) seat.Rotate(0, rig.MouseTurn, 0);
            foreach (var b in physics.Blocks) b.Hovered = false;
            foreach (var p in rig.Pointers) Handle(p);
            CheckPull();
            Watch();
            Circle();
            Dress();
            if (newsUntil > 0 && Time.time > newsUntil) { newsUntil = 0; news = ""; ShowSide(); }
        }

        /* ---------- Pointing ---------- */

        readonly Dictionary<Pointer, PanelButton> hot = new Dictionary<Pointer, PanelButton>();

        void Handle(Pointer p)
        {
            if (drags.TryGetValue(p, out var drag))
            {
                if (p.Active && p.Pressed) { Follow(p, drag); return; }
                drags.Remove(p);
                LetGo(drag);
            }

            bool hit = false;
            RaycastHit at = default;
            if (p.Active) hit = Physics.Raycast(p.Ray, out at, 6);
            rig.ShowHit(p, hit ? at.distance : 1.5f, hit);

            var button = hit ? at.collider.GetComponent<PanelButton>() : null;
            hot.TryGetValue(p, out var before);
            if (before != button)
            {
                if (before) before.SetHot(false);
                if (button) button.SetHot(true);
                hot[p] = button;
            }
            if (button)
            {
                if (p.Down) { sound.Click(at.point); button.Pressed(); }
                return;
            }

            var block = hit ? at.collider.GetComponent<BlockBody>() : null;
            if (!block || screen == Screen.Building) return;
            block.Hovered = true;
            if (p.Down) drags[p] = new Drag { Block = block, From = at.point, Distance = at.distance, Start = float.NaN };
        }

        /// <summary>How far along the block's length the pointer has moved since it grabbed.</summary>
        static float Along(Pointer p, Drag d)
        {
            var axis = Vector3.ProjectOnPlane(d.Block.transform.right, Vector3.up).normalized;
            if (!p.IsMouse) return Vector3.Dot(p.Ray.GetPoint(d.Distance) - d.From, axis); // a hand can also pull towards itself
            // A mouse only has a direction, so find where that direction passes closest to the line the block slides on.
            var toStart = d.From - p.Ray.origin;
            float both = Vector3.Dot(axis, p.Ray.direction), spread = 1 - both * both;
            return spread < .05f ? 0 : (both * Vector3.Dot(p.Ray.direction, toStart) - Vector3.Dot(axis, toStart)) / spread;
        }

        void Follow(Pointer p, Drag d)
        {
            rig.ShowHit(p, d.Distance, true);
            d.Block.Hovered = true;
            float along = Along(p, d);
            if (float.IsNaN(d.Start)) d.Start = along;
            if (!d.Pulling)
            {
                if (Mathf.Abs(along - d.Start) < .018f || busy || !CanPull(d.Block)) return;
                if (physics.Blocks.Any(b => b.Mode == BodyMode.Held)) return; // one at a time, even with two hands
                d.Pulling = true;
                d.Start = along;
                Take(d.Block);
            }
            if (d.Block.Mode != BodyMode.Held) return;
            float want = along - d.Start;
            if (d.Block.Tight) want = Mathf.Sign(want) * Mathf.Max(0, Mathf.Abs(want) - .03f) * .85f; // a stuck block resists first
            d.Block.Want = Mathf.Clamp(want, -.34f, .34f);
        }

        /// <summary>Nearly out: it finishes on its own. Otherwise it stays where it was left.</summary>
        void LetGo(Drag d)
        {
            var b = d.Block;
            if (!b) return;
            if (!d.Pulling) { Tap(b); return; }
            if (b.Mode != BodyMode.Held) return;
            float reached = b.OutBefore + b.Want;
            if (Mathf.Abs(reached) > .12f) b.Want = Mathf.Sign(reached) * .24f - b.OutBefore;
            else physics.Release(b);
        }

        void Tap(BlockBody b)
        {
            if (screen == Screen.Home) { Play(); return; }
            if (screen == Screen.Building || b.Mode == BodyMode.Away) return;
            sound.Knock(b.State.Data.Strength, b.transform.position);
            b.Nudge = 1;
            open = b;
            Teach(1);
            ShowMain();
        }

        void Turn(float degrees) => seat.Rotate(0, degrees, 0);

        /* ---------- Pulling ---------- */

        bool CanPull(BlockBody b) => screen == Screen.Playing && b.Mode == BodyMode.Resting && tower.CanPull(b.State);

        void Take(BlockBody b)
        {
            bool tight = tower.IsTight(b.State);
            physics.Grab(b, tight);
            if (tight) sound.Creak(b.transform.position, .5f);
            Teach(2);
        }

        /// <summary>For the button. Holding and pulling does the same by hand.</summary>
        IEnumerator PullOut(BlockBody b)
        {
            if (busy || !CanPull(b) || physics.Blocks.Any(x => x.Mode == BodyMode.Held)) yield break;
            int me = run;
            Take(b);
            var toPlayer = Vector3.ProjectOnPlane(rig.Head.transform.position - b.transform.position, Vector3.up);
            float way = Mathf.Abs(b.OutBefore) > .03f ? Mathf.Sign(b.OutBefore) : Vector3.Dot(toPlayer, b.Axis) < 0 ? -1 : 1;
            float length = b.Tight ? 1.3f : .8f;
            for (float t = 0; t < length && me == run && b.Mode == BodyMode.Held; t += Time.deltaTime)
            {
                b.Want = way * .22f * Mathf.SmoothStep(0, 1, t / length) - b.OutBefore;
                yield return null;
            }
            if (me == run && b.Mode == BodyMode.Held) b.Want = way * .22f - b.OutBefore;
        }

        void CheckPull()
        {
            if (busy) return;
            var b = physics.Blocks.FirstOrDefault(x => x.Mode == BodyMode.Held);
            if (!b) return;
            if (b.Tight && Random.value < Time.deltaTime * 2) sound.Creak(b.transform.position, .25f);
            if (Mathf.Abs(b.HowFar) >= TowerPhysics.OutDistance) StartCoroutine(TakeOut(b));
        }

        /// <summary>It's out. Either it goes on top, or its layer can't cope without it.</summary>
        IEnumerator TakeOut(BlockBody b)
        {
            int me = run, layer = b.State.Layer;
            var away = b.Axis * Mathf.Sign(b.HowFar);
            busy = true;
            physics.Away(b);
            sound.Knock(b.State.Data.Strength, b.transform.position, .7f);
            bool holds = tower.Pull(b.State);
            Vector3 from = b.transform.position, clear = from + away * Mathf.Max(0, .32f - Mathf.Abs(b.HowFar)) + Vector3.up * .015f;
            if (!holds)
            {
                ShowSide();
                StartCoroutine(GiveWay(layer));
                yield return Fly(b, 1.1f, b.transform.rotation, from, clear, clear + Vector3.up * .07f);
                yield break;
            }

            news = b.State.Data.Label + " is out. " + b.State.Data.IfWrong;
            newsUntil = Time.time + 9;
            ShowSide();
            var place = tower.NextPlace();
            var (to, turn) = physics.Spot(place);
            if (Quaternion.Angle(b.transform.rotation, turn) > 90) turn *= Quaternion.Euler(0, 180, 0);
            float high = Mathf.Max(to.y + .1f, clear.y);
            var above = Vector3.Lerp(clear, to, .8f);
            yield return Fly(b, 1.25f, turn, from, clear, new Vector3(clear.x, Mathf.Lerp(clear.y, high, .75f), clear.z), new Vector3(above.x, high, above.z), to);
            if (me != run) yield break;
            tower.PlaceOnTop(b.State, place);
            physics.SetDown(b, to, turn);
            sound.Knock(b.State.Data.Strength, to, .8f);
            busy = false;
            ShowMain();
        }

        /// <summary>Carries a block along a smooth path. Stops quietly if the game has moved on.</summary>
        IEnumerator Fly(BlockBody b, float seconds, Quaternion turn, params Vector3[] path)
        {
            int me = run;
            var from = b.transform.rotation;
            for (float t = 0; t < 1;)
            {
                t = Mathf.Min(1, t + Time.deltaTime / seconds);
                b.transform.SetPositionAndRotation(Curve(path, Mathf.SmoothStep(0, 1, t)), Quaternion.Slerp(from, turn, Mathf.SmoothStep(0, 1, (t - .15f) / .7f)));
                yield return null;
                if (me != run) yield break;
            }
        }

        static Vector3 Curve(Vector3[] p, float t)
        {
            float at = t * (p.Length - 1);
            int i = Mathf.Min((int)at, p.Length - 2);
            float k = at - i;
            Vector3 b = p[i], c = p[i + 1], a = i > 0 ? p[i - 1] : b, d = i + 2 < p.Length ? p[i + 2] : c;
            return .5f * (2 * b + (c - a) * k + (2 * a - 5 * b + 4 * c - d) * (k * k) + (3 * b - a - 3 * c + d) * (k * k * k));
        }

        /* ---------- Falling ---------- */

        /// <summary>The layer groans, then breaks, and everything above it comes down.</summary>
        IEnumerator GiveWay(int layer)
        {
            int me = run;
            busy = true;
            shaking = layer;
            shakingUntil = Time.time + .8f;
            sound.Creak(TowerPhysics.Foot + Vector3.up * layer * TowerPhysics.Height, 1);
            yield return new WaitForSeconds(.75f);
            if (me != run) yield break;

            var broken = tower.BreakLayer(layer);
            if (broken != null)
            {
                sound.Crack(physics.Of(broken).transform.position);
                physics.Crumble(physics.Of(broken));
            }
            var left = tower.Row(layer).Where(x => x != null).ToList();
            bool oneSided = left.Count == 1 && left[0].Slot != 1;
            Vector3 way;
            if (oneSided) way = Vector3.ProjectOnPlane(TowerPhysics.Foot - physics.Of(left[0]).transform.position, Vector3.up).normalized;
            else way = seat.rotation * new Vector3(Random.value < .5f ? -.8f : .8f, 0, .6f); // to one side, and away from the player
            physics.Tip(layer, way, oneSided ? .14f : .5f);
            for (int n = 1; n < 5; n++) // if it somehow balances, keep pushing
            {
                yield return new WaitForSeconds(1.1f);
                if (me != run) yield break;
                physics.Tip(layer, way, .3f * n);
            }
        }

        /// <summary>Has anything come off the tower?</summary>
        void Watch()
        {
            if (screen != Screen.Playing) return;
            var off = physics.Blocks.Where(TowerPhysics.HasFallen).ToList();
            if (off.Count > 2) { StartCoroutine(Collapse()); return; }
            foreach (var b in off)
            {
                if ((b.SlippedFor += Time.deltaTime) < 1.3f) continue;
                int layer = b.State.Layer;
                physics.LetFall(b);
                bool alreadyGoing = tower.Cause != "";
                if (!tower.Slip(b.State) && !alreadyGoing) StartCoroutine(GiveWay(layer));
            }
        }

        IEnumerator Collapse()
        {
            var held = physics.Blocks.FirstOrDefault(b => b.Mode == BodyMode.Held);
            if (held && tower.Cause == "" && tower.CanPull(held.State)) tower.Pull(held.State);
            int me = ++run;
            tower.Collapse();
            busy = true;
            screen = Screen.Results;
            open = null;
            drags.Clear();
            foreach (var b in physics.Blocks) physics.LetFall(b);
            physics.Scatter();
            sound.Rumble(TowerPhysics.Foot);
            news = "";
            ShowSide();
            main.gameObject.SetActive(false);
            yield return new WaitForSeconds(2.6f);
            if (me != run) yield break;
            busy = false;
            ShowMain();
            ShowSide();
        }

        /* ---------- Building ---------- */

        void Fresh()
        {
            run++;
            StopAllCoroutines();
            drags.Clear();
            physics.Clear();
            open = null;
            busy = false;
            waiting = shaking = -1;
            news = "";
        }

        BlockBody NewBlock(TowerBlock state)
        {
            var b = factory.Make(physics.transform);
            physics.Adopt(b, state);
            b.Landed = (block, speed) => { if (block.Mode == BodyMode.Loose) sound.Land(block.transform.position, speed); };
            return b;
        }

        void Raise(TowerPlan which)
        {
            Fresh();
            plan = which;
            tower = new TowerState(plan);
            foreach (var state in tower.Blocks)
            {
                var b = NewBlock(state);
                b.Write(state.Data);
                b.transform.SetPositionAndRotation(b.HomePosition + Vector3.up * .6f, b.HomeRotation);
                b.Look.gameObject.SetActive(false);
                StartCoroutine(SendHome(b, .1f + state.Id * .055f, .34f, b.transform.position, b.HomePosition));
            }
            StartCoroutine(ReadyAfter(.1f + 30 * .055f + .4f));
        }

        IEnumerator SendHome(BlockBody b, float wait, float seconds, params Vector3[] path)
        {
            int me = run;
            if (wait > 0) yield return new WaitForSeconds(wait);
            if (me != run) yield break;
            b.Look.gameObject.SetActive(true);
            yield return Fly(b, seconds, b.HomeRotation, path);
            if (me != run) yield break;
            physics.SetDown(b, b.HomePosition, b.HomeRotation);
            sound.Knock(b.State.Data == null ? 3 : b.State.Data.Strength, b.HomePosition, .4f);
        }

        /// <summary>From wherever it is, out and over the others, and back to its place.</summary>
        static Vector3[] WayHome(BlockBody b)
        {
            Vector3 from = b.transform.position, to = b.HomePosition, outward = Vector3.ProjectOnPlane(from, Vector3.up);
            float high = Mathf.Max(from.y, to.y) + .1f;
            if (outward.magnitude > .01f) outward *= Mathf.Max(1, .29f / outward.magnitude);
            return new[] { from, new Vector3(outward.x, Mathf.Lerp(from.y, high, .7f), outward.z), new Vector3(Mathf.Lerp(outward.x, to.x, .75f), high, Mathf.Lerp(outward.z, to.z, .75f)), to };
        }

        IEnumerator ReadyAfter(float seconds)
        {
            int me = run;
            busy = true;
            yield return new WaitForSeconds(seconds);
            if (me != run) yield break;
            busy = false;
            ShowMain();
            ShowSide();
        }

        void Rebuild()
        {
            run++;
            StopAllCoroutines();
            drags.Clear();
            tower.Rebuild();
            physics.Sweep();
            open = null;
            shaking = -1;
            news = "";
            screen = Screen.Playing;
            foreach (var b in physics.Blocks)
            {
                physics.Away(b);
                b.Look.gameObject.SetActive(true);
                b.SlippedFor = 0;
            }
            foreach (var b in physics.Blocks) StartCoroutine(SendHome(b, b.State.Id * .05f, .72f, WayHome(b)));
            StartCoroutine(ReadyAfter(30 * .05f + .8f));
            ShowMain();
            ShowSide();
        }

        void BuildTyped()
        {
            string typed = PlanReader.Tidy(typer.Plan, PlanTyper.Longest);
            if (typed.Length < 4) { note = "Type your plan first. One sentence is enough."; ShowMain(); return; }
            Fresh();
            StartCoroutine(Build(typed));
        }

        IEnumerator Build(string typed)
        {
            int me = run;
            screen = Screen.Building;
            busy = true;
            plan = new TowerPlan { Plan = typed };
            note = "Claude is working out what your plan stands on.";
            for (int i = 0; i < 30; i++) NewBlock(new TowerBlock { Id = i, HomeLayer = i / 3, HomeSlot = i % 3, Layer = i / 3, Slot = i % 3 });
            waiting = 0;
            ShowMain();
            ShowSide();

            var architect = new PlanArchitect();
            asking = architect;
            StartCoroutine(architect.Ask(typed));
            int laid = 0;
            while (laid < TowerRules.Layers)
            {
                if (laid < architect.Layers.Count) // layers go up while Claude is still writing
                {
                    var layer = architect.Layers[laid];
                    note = "Stacking layer " + (laid + 1) + " of " + TowerRules.Layers + ": " + layer.Need;
                    ShowMain();
                    waiting = laid * 3 + 3;
                    for (int s = 0; s < 3; s++)
                    {
                        var b = physics.Blocks[laid * 3 + s];
                        b.State.Data = layer.Blocks[s];
                        b.Write(layer.Blocks[s]);
                        StartCoroutine(SendHome(b, s * .16f, .72f, WayHome(b)));
                    }
                    laid++;
                    yield return new WaitForSeconds(1.15f);
                }
                else if (architect.Done) { GoHome(architect.Problem); yield break; }
                else yield return null;
                if (me != run) yield break;
            }
            asking = null;
            plan.Layers = architect.Layers;
            tower = new TowerState(plan);
            foreach (var b in physics.Blocks) b.State = tower.Blocks[b.State.Id];
            PlanShelf.Remember(plan);
            waiting = -1;
            busy = false;
            Play();
        }

        PlanArchitect asking;

        void GoHome(string message)
        {
            if (asking != null) { asking.Cancel(); asking = null; }
            screen = Screen.Home;
            Raise(PlanShelf.ReadyMade()[0]);
            note = message;
            ShowMain();
            ShowSide();
        }

        void Play()
        {
            screen = Screen.Playing;
            note = "";
            ShowMain();
            ShowSide();
        }

        /* ---------- What it looks like ---------- */

        /// <summary>Blank blocks circle the table until they get their words.</summary>
        void Circle()
        {
            if (waiting < 0) return;
            for (int i = waiting; i < physics.Blocks.Count; i++)
            {
                float angle = i * 36 + (i / 10) * 12 + Time.time * 14;
                var turn = Quaternion.Euler(0, angle, 0);
                var at = TowerPhysics.Foot + turn * Vector3.forward * .4f + Vector3.up * (.12f + i / 10 * .16f + Mathf.Sin(Time.time * 1.3f + i) * .012f);
                physics.Blocks[i].transform.SetPositionAndRotation(at, turn);
            }
        }

        void Dress()
        {
            bool shake = shaking >= 0 && Time.time < shakingUntil;
            int pulled = tower == null ? 0 : tower.Pulled.Count;
            float idle = screen == Screen.Playing && pulled > 3 ? (pulled - 3) * .00035f : 0; // it sways more as it gets taller
            foreach (var b in physics.Blocks)
            {
                var off = Vector3.zero;
                if (b.Mode == BodyMode.Resting || b.Mode == BodyMode.Held)
                {
                    float h = Mathf.Pow(Mathf.Clamp((b.transform.position.y - TowerPhysics.TableHeight) / .64f, 0, 1.8f), 1.6f);
                    off = new Vector3(Mathf.Sin(Time.time * 1.9f), 0, Mathf.Sin(Time.time * 1.4f + 1)) * (idle * h);
                    if (shake && b.State.Layer >= shaking) off += new Vector3(Mathf.Sin(Time.time * 71 + b.State.Layer), 0, Mathf.Sin(Time.time * 83 + b.State.Slot)) * .0021f;
                    if (b.Mode == BodyMode.Held && b.Tight) off += Random.insideUnitSphere * .0008f;
                }
                if (b.Nudge > 0)
                {
                    off += b.transform.right * (Mathf.Sin(b.Nudge * Mathf.PI * 2) * .008f * b.Nudge);
                    b.Nudge = Mathf.Max(0, b.Nudge - Time.deltaTime * 3.4f);
                }
                b.Look.position = b.transform.position + off;

                var data = b.State.Data;
                var color = screen == Screen.Results && !busy && data != null ? Color.Lerp(BlockFactory.Weak, BlockFactory.Strong, (data.Strength - 1) / 4f) : b.Tint;
                if (b.Hovered || b == open) color *= 1.3f;
                b.Wood.material.color = Color.Lerp(b.Wood.material.color, color, 1 - Mathf.Exp(-Time.deltaTime * 9));
            }
        }

        void Teach(int step)
        {
            if (hint >= step) return;
            hint = step;
            ShowSide();
        }

        /* ---------- Panels ---------- */

        void ShowMain()
        {
            bool nothing = screen == Screen.Playing && !open;
            main.gameObject.SetActive(!nothing);
            if (nothing) return;
            main.Clear();
            if (screen == Screen.Home) HomePage();
            else if (screen == Screen.Building) WaitPage();
            else if (open) BlockPage();
            else ResultPage();
        }

        void HomePage()
        {
            main.Say("Will your plan stand?", 44, Panel.Ink, true, 6);
            main.Say(note == "" ? "Type a plan. Claude builds it as a tower, and you find out what it can do without." : note, 23, note == "" ? Panel.Soft : Panel.Lime);
            typer.Show(main);
            main.Button("Build my tower", BuildTyped, true);
            main.Space(8);
            main.Say("Or try a ready-made one", 22, Panel.Soft, true, 6);
            var plans = PlanShelf.ReadyMade();
            var last = PlanShelf.Last();
            if (last != null) plans.Add(last);
            foreach (var p in plans)
            {
                var chosen = p;
                string words = p == last ? "Your last tower: " + p.Plan : p.Plan;
                main.Button(words.Length > 44 ? words.Substring(0, 42) + "…" : words, () => { Raise(chosen); Play(); }, false, 48);
            }
        }

        void WaitPage()
        {
            main.Say(plan.Plan, 32, Panel.Ink, true, 18);
            main.Say(note, 26, Panel.Soft, false, 24);
            main.Button("Stop", () => GoHome(""));
        }

        void BlockPage()
        {
            var block = open;
            var d = block.State.Data;
            string rate = TowerRules.Describe(d.Strength);
            main.Say(d.Label, 40, Panel.Ink, true, 6);
            main.Say(char.ToUpper(rate[0]) + rate.Substring(1) + ", " + d.Strength + " of 5", 23, Panel.Soft);
            main.Bars(d.Strength);
            main.Say(d.Claim, 28, Panel.Ink);
            main.Say(d.Why, 24, Panel.Soft, false, 18);
            main.Say("Holds up", 20, Panel.Lime, true, 2);
            main.Say(block.State.Need, 25, Panel.Ink, false, 14);
            main.Say("If it's wrong", 20, Panel.Lime, true, 2);
            main.Say(d.IfWrong, 25, Panel.Ink, false, 14);
            main.Say("How to check", 20, Panel.Lime, true, 2);
            main.Say(d.Test, 25, Panel.Ink, false, 18);
            string feel = Narrator.Feel(tower, block.State);
            if (feel != "") main.Say(feel, 24, Panel.Soft);
            if (CanPull(block)) main.Row(56, true, ("Pull it out", 1, () => { Close(); StartCoroutine(PullOut(block)); }));
            main.Button("Close", Close);
        }

        void Close() { open = null; ShowMain(); }

        void ResultPage()
        {
            var v = Verdict.Of(plan);
            main.Say(tower.HasFallen ? Narrator.FallTitle(tower.Pulled.Count) : "Weak and strong points", 38, Panel.Ink, true, 8);
            if (tower.HasFallen) main.Say(tower.Cause, 25, Panel.Soft, false, 18);
            main.Say("Weakest point", 20, BlockFactory.Weak, true, 2);
            main.Say(plan.Layers[v.WeakLayer].Need, 29, Panel.Ink, true, 4);
            main.Say(Narrator.Explain(v.WeakBlock), 24, Panel.Soft, false, 16);
            main.Say("Strongest point", 20, BlockFactory.Strong, true, 2);
            main.Say(plan.Layers[v.StrongLayer].Need, 29, Panel.Ink, true, 4);
            main.Say(Narrator.Explain(v.StrongBlock), 24, Panel.Soft, false, 16);
            main.Say("Check this first", 20, Panel.Lime, true, 2);
            main.Say(v.WeakBlock.Test, 27, Panel.Ink, false, 16);
            main.Say("Red blocks are weak and green blocks are strong. " + Narrator.Opinion, 20, Panel.Soft, false, 14);
            if (tower.HasFallen) main.Row(56, true, ("Rebuild", 1, Rebuild), ("New plan", 1, () => GoHome("")));
            else main.Button("Back to the tower", Play, true);
        }

        void ShowSide()
        {
            side.gameObject.SetActive(screen == Screen.Playing || screen == Screen.Results);
            if (!side.gameObject.activeSelf) return;
            side.Clear();
            side.Say(plan.Plan, 24, Panel.Ink, true);
            side.Say("Blocks out: " + tower.Pulled.Count, 32, Panel.Lime, true, 12);
            string line = news != "" ? news : screen == Screen.Playing ? Hints[hint] : "";
            if (line != "") side.Say(line, 23, Panel.Soft, false, 14);
            if (screen == Screen.Playing)
            {
                side.Button("Weak and strong points", () => { if (busy) return; open = null; screen = Screen.Results; ShowMain(); ShowSide(); }, false, 50);
                side.Row(50, false, ("Rebuild", 1, () => { if (!busy && tower.Pulled.Count > 0) Rebuild(); }), ("New plan", 1, () => GoHome("")));
            }
            side.Row(50, false, ("< Turn", 1, () => { Turn(-45); Teach(3); }), ("Turn >", 1, () => { Turn(45); Teach(3); }));
            if (rig.InHeadset) side.Button("Centre me", rig.Recentre, false, 50);
        }
    }
}
