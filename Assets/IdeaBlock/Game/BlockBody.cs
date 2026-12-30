using System.Collections.Generic;
using UnityEngine;
using IdeaBlock.Core;

namespace IdeaBlock.Game
{
    public enum BodyMode
    {
        /// <summary>Moved by the game. Touches nothing.</summary>
        Away,
        /// <summary>Part of the tower, held up only by friction and gravity.</summary>
        Resting,
        /// <summary>Being pulled by the player.</summary>
        Held,
        /// <summary>Fell with the tower.</summary>
        Loose,
        /// <summary>Broke into pieces.</summary>
        Gone,
    }

    /// <summary>One wooden block: its physics, its look and the words on its sides.</summary>
    public sealed class BlockBody : MonoBehaviour
    {
        public TowerBlock State;
        public BodyMode Mode;
        public Rigidbody Body;
        public BoxCollider Shape;
        /// <summary>Everything visible. It can sway or shake without disturbing the physics.</summary>
        public Transform Look;
        public Renderer Wood;
        public readonly List<TextMesh> Labels = new List<TextMesh>();

        public Vector3 HomePosition;
        public Quaternion HomeRotation;
        /// <summary>Where it was set down, to notice when it has fallen.</summary>
        public Vector3 Rest;

        // While held: it slides along its own length only.
        public Vector3 Axis, GrabbedAt;
        public bool Tight;
        public float Want, Out, OutBefore;
        public float HowFar => OutBefore + Out;

        public float SlippedFor, Nudge;
        public bool Hovered;
        public Color Tint = Color.white;

        /// <summary>Called when it lands on something, with how hard.</summary>
        public System.Action<BlockBody, float> Landed;

        void OnCollisionEnter(Collision c)
        {
            float hit = c.relativeVelocity.magnitude;
            if (hit > .5f) Landed?.Invoke(this, hit);
        }

        public void Write(Assumption data)
        {
            foreach (var label in Labels) label.text = data == null ? "" : data.Label;
        }
    }
}
