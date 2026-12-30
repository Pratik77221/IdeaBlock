using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace IdeaBlock.Game
{
    /// <summary>Types a plan, on keys in the room or on a real keyboard.</summary>
    public sealed class PlanTyper : MonoBehaviour
    {
        public const int Longest = 200;
        public string Plan { get; private set; } = "";
        public Action Entered;

        Text field;
        Keyboard keyboard;

        public void Show(Panel panel)
        {
            field = panel.Field(96, 28);
            foreach (string row in new[] { "1234567890", "qwertyuiop", "asdfghjkl'", "zxcvbnm,.?" })
            {
                var keys = new (string, float, Action)[row.Length];
                for (int i = 0; i < row.Length; i++) { char c = row[i]; keys[i] = (c.ToString(), 1, () => Add(c)); }
                panel.Row(46, false, keys);
            }
            panel.Row(46, false, ("Clear", 2, () => Set("")), ("Space", 5, () => Add(' ')), ("Delete", 2, () => Set(Plan.Length > 0 ? Plan.Substring(0, Plan.Length - 1) : "")));
            Refresh();
        }

        void Add(char c)
        {
            if (Plan.Length < Longest) Set(Plan + (Plan.Length == 0 ? char.ToUpper(c) : c));
        }

        public void Set(string plan) { Plan = plan; Refresh(); }

        void Refresh()
        {
            if (!field) return;
            field.text = Plan == "" ? "e.g. Open a tea stall outside the library" : Plan + "|";
            field.color = Plan == "" ? new Color(.35f, .47f, .49f) : Panel.Dark;
        }

        void OnTyped(char c)
        {
            if (!field || !field.isActiveAndEnabled) return;
            if (c == '\n' || c == '\r') Entered?.Invoke();
            else if (c == '\b') Set(Plan.Length > 0 ? Plan.Substring(0, Plan.Length - 1) : "");
            else if (!char.IsControl(c)) Add(c);
        }

        void Update()
        {
            if (keyboard == Keyboard.current) return;
            Unhook();
            keyboard = Keyboard.current;
            if (keyboard != null) keyboard.onTextInput += OnTyped;
        }

        void Unhook() { if (keyboard != null) keyboard.onTextInput -= OnTyped; keyboard = null; }
        void OnDisable() { Unhook(); field = null; }
    }
}
