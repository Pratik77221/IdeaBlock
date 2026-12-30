using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;

namespace IdeaBlock.Game
{
    /// <summary>Something that points and presses: a controller, a pinching hand, or the mouse.</summary>
    public sealed class Pointer
    {
        public Ray Ray;
        public bool Active, Pressed, Down, Up;
        public bool IsMouse;

        internal InputAction Position, Rotation, Press;
        internal LineRenderer Line;
        internal Transform Dot;

        internal void SetPressed(bool now)
        {
            Down = now && !Pressed;
            Up = !now && Pressed;
            Pressed = now;
        }
    }

    /// <summary>
    /// The player's head and hands. In a headset or the PICO emulator it reads the head, both controllers and pinching
    /// hands. Without one, for example in the Unity editor, the mouse points and the right button turns the view.
    /// </summary>
    public sealed class PointerRig : MonoBehaviour
    {
        public static readonly Vector3 Eye = new Vector3(0, 1.3f, -.95f);

        public Camera Head { get; private set; }
        public readonly List<Pointer> Pointers = new List<Pointer>();
        /// <summary>-1 or 1 on the frame a thumbstick is pushed sideways.</summary>
        public int TurnPushed { get; private set; }
        public bool InHeadset => XRSettings.isDeviceActive;

        Transform space;
        InputAction stick;
        bool stickHeld, centred;
        float waited;

        void Awake()
        {
            space = new GameObject("Tracking Space").transform;
            space.SetParent(transform, false);

            var head = new GameObject("Head") { tag = "MainCamera" };
            head.transform.SetParent(space, false);
            Head = head.AddComponent<Camera>();
            Head.nearClipPlane = .05f;
            Head.farClipPlane = 60;
            Head.fieldOfView = 60;
            Head.clearFlags = CameraClearFlags.SolidColor;
            Head.backgroundColor = new Color(.05f, .16f, .18f);
            head.AddComponent<AudioListener>();
            var driver = head.AddComponent<TrackedPoseDriver>();
            driver.positionInput = new InputActionProperty(Read("Head Position", "<XRHMD>/centerEyePosition"));
            driver.rotationInput = new InputActionProperty(Read("Head Rotation", "<XRHMD>/centerEyeRotation"));
            driver.ignoreTrackingState = true;
            driver.enabled = false; // only once a headset is there, or the mouse view would be pulled to the floor

            foreach (string hand in new[] { "RightHand", "LeftHand" })
            {
                string at = "<XRController>{" + hand + "}/";
                var p = new Pointer
                {
                    Position = Read(hand + " Position", at + "pointerPosition"),
                    Rotation = Read(hand + " Rotation", at + "pointerRotation"),
                    // The emulator reports the trigger as an amount, not as a click. A pinch comes in the same way.
                    Press = Read(hand + " Press", at + "{Trigger}", at + "{PinchValue}"),
                };
                AddRay(p, hand);
                Pointers.Add(p);
            }
            Pointers.Add(new Pointer { IsMouse = true });
            stick = Read("Turn", "<XRController>/{Primary2DAxis}");

            space.position = Eye;
            space.rotation = Quaternion.LookRotation(new Vector3(0, 1.06f, 0) - Eye);
        }

        // PassThrough, so that whichever of controller and hand moved last is the one in use.
        static InputAction Read(string name, params string[] paths)
        {
            var action = new InputAction(name, InputActionType.PassThrough);
            foreach (string path in paths) action.AddBinding(path);
            action.Enable();
            return action;
        }

        void AddRay(Pointer p, string name)
        {
            var go = new GameObject(name + " Ray");
            go.transform.SetParent(transform, false);
            p.Line = go.AddComponent<LineRenderer>();
            p.Line.sharedMaterial = Resources.Load<Material>("Materials/Ray");
            p.Line.startWidth = .004f;
            p.Line.endWidth = .0015f;
            p.Line.positionCount = 2;
            p.Line.enabled = false;
            var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(dot.GetComponent<Collider>());
            dot.GetComponent<Renderer>().sharedMaterial = p.Line.sharedMaterial;
            p.Dot = dot.transform;
            p.Dot.SetParent(go.transform, false);
            p.Dot.localScale = Vector3.one * .012f;
            dot.SetActive(false);
        }

        /// <summary>Called by the game before it looks at any pointer, so everyone sees the same frame.</summary>
        public void Refresh()
        {
            if (InHeadset) Centre();
            foreach (var p in Pointers)
            {
                if (p.IsMouse) ReadMouse(p);
                else ReadHand(p);
            }
            ReadStick();
        }

        /// <summary>Once the headset knows where it is, puts the player in front of the tower at a good height.</summary>
        void Centre()
        {
            if (!Head.GetComponent<TrackedPoseDriver>().enabled)
            {
                Head.GetComponent<TrackedPoseDriver>().enabled = true;
                Head.ResetProjectionMatrix();
            }
            if (centred) return;
            waited += Time.unscaledDeltaTime;
            bool tracked = Head.transform.localPosition != Vector3.zero;
            if (waited < .5f || (!tracked && waited < 3)) return;
            Recentre();
            centred = true;
        }

        public void Recentre()
        {
            if (!InHeadset) return;
            float yaw = Head.transform.localEulerAngles.y;
            space.localRotation = Quaternion.Euler(0, -yaw, 0);
            space.localPosition = Eye - space.localRotation * Head.transform.localPosition;
        }

        void ReadHand(Pointer p)
        {
            var turn = p.Rotation.ReadValue<Quaternion>();
            p.Active = InHeadset && turn.x * turn.x + turn.y * turn.y + turn.z * turn.z + turn.w * turn.w > .5f;
            float press = p.Active ? p.Press.ReadValue<float>() : 0;
            p.SetPressed(press > (p.Pressed ? .35f : .6f)); // lets go later than it grabs, so a shaky pinch holds
            if (p.Active) p.Ray = new Ray(space.TransformPoint(p.Position.ReadValue<Vector3>()), space.rotation * turn * Vector3.forward);
            p.Line.enabled = p.Active;
            if (!p.Active) p.Dot.gameObject.SetActive(false);
        }

        void ReadMouse(Pointer p)
        {
            var mouse = Mouse.current;
            p.Active = mouse != null && !InHeadset;
            p.SetPressed(p.Active && mouse.leftButton.isPressed);
            if (p.Active) p.Ray = Head.ScreenPointToRay(mouse.position.ReadValue());
        }

        void ReadStick()
        {
            float x = stick.ReadValue<Vector2>().x;
            TurnPushed = 0;
            if (!stickHeld && Mathf.Abs(x) > .7f) { stickHeld = true; TurnPushed = x > 0 ? 1 : -1; }
            else if (Mathf.Abs(x) < .3f) stickHeld = false;
        }

        /// <summary>How far the mouse has dragged the view this frame, in degrees.</summary>
        public float MouseTurn => !InHeadset && Mouse.current != null && Mouse.current.rightButton.isPressed ? Mouse.current.delta.ReadValue().x * .25f : 0;

        public void ShowHit(Pointer p, float distance, bool hit)
        {
            if (p.Line == null || !p.Active) return;
            p.Line.SetPosition(0, p.Ray.origin);
            p.Line.SetPosition(1, p.Ray.GetPoint(distance));
            p.Dot.gameObject.SetActive(hit);
            p.Dot.position = p.Ray.GetPoint(distance);
        }
    }
}
