using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using IdeaBlock.Core;

namespace IdeaBlock.Game
{
    /// <summary>
    /// Thirty loose blocks, three to a layer, each layer crossing the one below. Nothing is glued: the tower
    /// stands, leans and falls through Unity's physics. The rules decide which layer gives way, and this decides
    /// how it looks when it does.
    /// </summary>
    public sealed class TowerPhysics : MonoBehaviour
    {
        // Metres. The spacing is a touch wider than a block, so neighbours never jam.
        public const float Length = .30f, Width = .098f, Height = .064f, Spacing = .1f;
        public const float TableHeight = .72f, TableRadius = .45f;
        /// <summary>Past this, half the block is over the edge and it would tip out by itself.</summary>
        public const float OutDistance = .15f;
        const float Pace = 2.1f; // turns the pushes below into real-world speeds

        public readonly List<BlockBody> Blocks = new List<BlockBody>();
        readonly List<GameObject> bits = new List<GameObject>();
        PhysicsMaterial wood, slippery, sticky, tumbling;
        float tumblingFor;

        public static readonly Vector3 Foot = new Vector3(0, TableHeight, 0);

        void Awake()
        {
            Time.fixedDeltaTime = 1f / 120;
            Physics.defaultSolverIterations = 16;
            Physics.defaultSolverVelocityIterations = 4;
            Physics.defaultContactOffset = .001f;
            wood = Friction(.55f, PhysicsMaterialCombine.Average);
            slippery = Friction(.04f, PhysicsMaterialCombine.Minimum);
            sticky = Friction(.32f, PhysicsMaterialCombine.Minimum);
            tumbling = Friction(.1f, PhysicsMaterialCombine.Minimum);
        }

        static PhysicsMaterial Friction(float f, PhysicsMaterialCombine how) =>
            new PhysicsMaterial { dynamicFriction = f, staticFriction = f, bounciness = .02f, frictionCombine = how };

        public BlockBody Of(TowerBlock b) => Blocks[b.Id];

        public void Clear()
        {
            Sweep();
            foreach (var b in Blocks) Destroy(b.gameObject);
            Blocks.Clear();
        }

        public void Adopt(BlockBody b, TowerBlock state)
        {
            b.State = state;
            b.Body.mass = .12f;
            b.Body.linearDamping = .05f;
            b.Body.angularDamping = .15f;
            b.Body.maxDepenetrationVelocity = 1;
            bool across = state.HomeLayer % 2 == 1;
            float side = (state.HomeSlot - 1) * Spacing;
            // No two blocks sit quite the same.
            float Tiny() => Random.Range(-.0014f, .0014f);
            b.HomePosition = Foot + new Vector3((across ? side : 0) + Tiny(), Height / 2 + state.HomeLayer * Height, (across ? 0 : side) + Tiny());
            b.HomeRotation = Quaternion.Euler(0, (across ? 90 : 0) + Random.Range(-.45f, .45f), 0);
            Blocks.Add(b);
            Away(b);
        }

        /* Moving blocks between hands and tower */

        public void Away(BlockBody b)
        {
            b.Mode = BodyMode.Away;
            b.Shape.enabled = false;
            b.Body.isKinematic = true;
        }

        public void SetDown(BlockBody b, Vector3 position, Quaternion rotation)
        {
            b.transform.SetPositionAndRotation(position, rotation);
            b.Body.position = position;
            b.Body.rotation = rotation;
            Loosen(b);
            b.Body.linearVelocity = b.Body.angularVelocity = Vector3.zero;
            b.Mode = BodyMode.Resting;
            b.Rest = position;
        }

        void Loosen(BlockBody b)
        {
            b.Shape.enabled = true;
            b.Shape.size = new Vector3(Length, Height, Width);
            b.Shape.sharedMaterial = wood;
            b.Body.isKinematic = false;
            b.Body.useGravity = true;
            b.Body.constraints = RigidbodyConstraints.None;
            b.Body.WakeUp();
        }

        /// <summary>Where a block goes when it is set down in this place, resting on whatever is really there.</summary>
        public (Vector3 position, Quaternion rotation) Spot(Place place)
        {
            var under = Blocks.Where(b => b.Mode == BodyMode.Resting && b.State.Layer == place.Layer - 1).ToList();
            var middle = under.Aggregate(Vector3.zero, (sum, b) => sum + b.Body.position) / under.Count;
            var rotation = Quaternion.Euler(0, under[0].Body.rotation.eulerAngles.y + 90, 0);
            var position = middle + rotation * Vector3.back * ((place.Slot - 1) * Spacing);
            position.y = under.Max(b => b.Body.position.y) + Height + .0012f;
            return (position, rotation);
        }

        /* Pulling. A loose block slides out freely. A tight one grips its neighbours and drags them along. */

        public void Grab(BlockBody b, bool tight)
        {
            b.Mode = BodyMode.Held;
            b.Tight = tight;
            b.Axis = Vector3.ProjectOnPlane(b.Body.rotation * Vector3.right, Vector3.up).normalized;
            b.GrabbedAt = b.Body.position;
            b.Want = b.Out = 0;
            b.OutBefore = Vector3.Dot(b.GrabbedAt - b.Rest, b.Axis);
            b.Body.constraints = RigidbodyConstraints.FreezeRotation;
            b.Body.useGravity = false;
            b.Shape.sharedMaterial = tight ? sticky : slippery;
            if (!tight) b.Shape.size = new Vector3(Length, Height - .0014f, Width - .0014f);
        }

        public void Release(BlockBody b)
        {
            Loosen(b);
            b.Body.linearVelocity = Vector3.zero;
            b.Mode = BodyMode.Resting;
        }

        void FixedUpdate()
        {
            foreach (var b in Blocks)
            {
                if (b.Mode != BodyMode.Held) continue;
                var moved = b.Body.position - b.GrabbedAt;
                moved.y = 0;
                b.Out = Vector3.Dot(moved, b.Axis);
                var sideways = moved - b.Axis * b.Out;
                float most = b.Tight ? .4f : 1.1f;
                float speed = Mathf.Clamp((b.Want - b.Out) * (b.Tight ? 9 : 18), -most, most);
                b.Body.linearVelocity = b.Axis * speed - sideways * 12;
            }
            if (tumblingFor > 0 && (tumblingFor -= Time.fixedDeltaTime) <= 0)
                foreach (var b in Blocks) if (b.Mode == BodyMode.Loose) b.Shape.sharedMaterial = wood;
        }

        /* Falling */

        public static bool HasFallen(BlockBody b) =>
            b.Mode == BodyMode.Resting && (b.Rest.y - b.Body.position.y > Height * .3f || (b.Body.rotation * Vector3.up).y < .97f);

        public void LetFall(BlockBody b)
        {
            if (b.Mode == BodyMode.Gone) return;
            Loosen(b);
            b.Mode = BodyMode.Loose;
        }

        /// <summary>A block gives way: loose pieces that hold nothing up take its place.</summary>
        public void Crumble(BlockBody b)
        {
            b.Mode = BodyMode.Gone;
            b.Shape.enabled = false;
            b.Body.isKinematic = true;
            b.Look.gameObject.SetActive(false);
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 2; j++)
                {
                    var at = new Vector3((i - 1.5f) * Length / 4, 0, (j - .5f) * Width / 2);
                    var bit = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    bit.name = "Splinter";
                    bit.transform.SetParent(transform);
                    bit.transform.SetPositionAndRotation(b.transform.TransformPoint(at), b.transform.rotation);
                    bit.transform.localScale = new Vector3(Length / 4 * .9f, Height * .6f, Width / 2 * .9f);
                    bit.GetComponent<Renderer>().sharedMaterial = b.Wood.sharedMaterial;
                    // Pieces only ever hit the table and the floor, so they can't prop the tower up.
                    foreach (var other in Blocks) Physics.IgnoreCollision(bit.GetComponent<Collider>(), other.Shape);
                    foreach (var other in bits) if (other) Physics.IgnoreCollision(bit.GetComponent<Collider>(), other.GetComponent<Collider>());
                    var body = bit.AddComponent<Rigidbody>();
                    body.mass = .015f;
                    body.linearVelocity = b.transform.rotation * at * 7 + Vector3.up * .2f + Random.insideUnitSphere * .1f;
                    body.angularVelocity = Random.insideUnitSphere * 10;
                    bits.Add(bit);
                }
        }

        /// <summary>Sets everything above a layer leaning over.</summary>
        public void Tip(int layer, Vector3 direction, float push)
        {
            float from = TableHeight + (layer + 1) * Height;
            foreach (var b in Blocks)
                if (b.Mode == BodyMode.Resting && b.State.Layer > layer)
                    b.Body.linearVelocity += direction * (Mathf.Max(.03f, b.Body.position.y - from) * push * Pace);
        }

        /// <summary>A falling tower comes apart: every block gets a push of its own, stronger the higher it is.</summary>
        public void Scatter()
        {
            var loose = Blocks.Where(b => b.Mode == BodyMode.Loose).ToList();
            var lean = loose.Aggregate(Vector3.zero, (sum, b) => sum + b.Body.position - b.Rest);
            lean.y = 0;
            lean = lean.normalized * .3f;
            float Any() => Random.Range(-.5f, .5f);
            foreach (var b in loose)
            {
                float h = Mathf.Max(0, b.Body.position.y - TableHeight) * Pace;
                b.Shape.sharedMaterial = tumbling;
                b.Body.linearVelocity += new Vector3(lean.x + Any(), Random.value * .12f, lean.z + Any()) * h;
                b.Body.angularVelocity += new Vector3(Any(), Any(), Any()) * (h * 16);
            }
            tumblingFor = .6f; // they slip off each other at first, then grip again and come to rest
        }

        public void Sweep()
        {
            foreach (var bit in bits) Destroy(bit);
            bits.Clear();
        }
    }
}
